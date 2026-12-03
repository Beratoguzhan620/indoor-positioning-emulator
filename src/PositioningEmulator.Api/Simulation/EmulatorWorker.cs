using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PositioningEmulator.Api.Streaming;

namespace PositioningEmulator.Api.Simulation;

/// <summary>Pause / resume switch shared by the worker and the REST endpoints.</summary>
public sealed class EmulatorState
{
    private volatile bool _paused;
    public bool IsPaused => _paused;
    public void Pause() => _paused = true;
    public void Resume() => _paused = false;
}

/// <summary>
/// Ticks at the configured rate, computes every tag's position and broadcasts it.
/// </summary>
public sealed class EmulatorWorker(
    IOptions<EmulatorOptions> options,
    WebSocketHub hub,
    EmulatorState state,
    TimeProvider clock,
    ILogger<EmulatorWorker> logger) : BackgroundService
{
    private readonly EmulatorOptions _options = options.Value;
    private readonly Random _random = new();
    private long _sequence;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var trajectories = _options.Tags.Select(t => t.ToTrajectory()).ToList();
        var period = TimeSpan.FromSeconds(1.0 / Math.Clamp(_options.UpdateRateHz, 1, 100));
        logger.LogInformation("Emulating {TagCount} tags at {Rate} Hz", trajectories.Count, _options.UpdateRateHz);

        // Simulated time only moves forward while the emulator is running.
        var simulated = TimeSpan.Zero;
        var stopwatch = Stopwatch.StartNew();
        using var timer = new PeriodicTimer(period);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var delta = stopwatch.Elapsed;
            stopwatch.Restart();
            if (state.IsPaused) continue;

            simulated += delta;
            var now = clock.GetUtcNow().ToUnixTimeMilliseconds();

            foreach (var trajectory in trajectories)
            {
                var p = trajectory.PositionAt(simulated);
                var packet = new PositionPacket(
                    "position",
                    Interlocked.Increment(ref _sequence),
                    now,
                    trajectory.TagId,
                    Math.Round(p.X + Noise(), 3),
                    Math.Round(p.Y + Noise(), 3),
                    Math.Round(p.Z + Noise(), 3));

                hub.Broadcast(JsonSerializer.SerializeToUtf8Bytes(packet));
            }
        }
    }

    // Gaussian noise (Box-Muller) to mimic real measurement jitter.
    private double Noise()
    {
        if (_options.NoiseStdDevMeters <= 0) return 0;
        var u1 = 1.0 - _random.NextDouble();
        var u2 = _random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2) * _options.NoiseStdDevMeters;
    }
}
