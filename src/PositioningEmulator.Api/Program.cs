using Microsoft.Extensions.Options;
using PositioningEmulator.Api.Simulation;
using PositioningEmulator.Api.Streaming;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddOptions<EmulatorOptions>()
    .Bind(builder.Configuration.GetSection(EmulatorOptions.SectionName))
    .Validate(o => o.Tags.Count > 0, "Configure at least one tag under Emulator:Tags.")
    .Validate(o => o.UpdateRateHz is >= 1 and <= 100, "UpdateRateHz must be between 1 and 100.")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<WebSocketHub>();
builder.Services.AddSingleton<EmulatorState>();
builder.Services.AddHostedService<EmulatorWorker>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });

// Live coordinate stream: ws://host/ws/positions
app.Map("/ws/positions", async (HttpContext context, WebSocketHub hub, IHostApplicationLifetime lifetime) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("Expected a WebSocket request.");
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await hub.HandleClientAsync(socket, lifetime.ApplicationStopping);
});

// Scene description for viewers: area size, anchor positions and tag paths.
app.MapGet("/api/scene", (IOptions<EmulatorOptions> options) =>
{
    var o = options.Value;
    return Results.Ok(new
    {
        area = new { o.Area.Width, o.Area.Height },
        anchors = o.Anchors.Select(a => new { a.Id, a.X, a.Y, a.Z }),
        tags = o.Tags.Select(t => new { t.Id, t.Speed, mode = t.Mode.ToString(), t.Waypoints }),
        o.UpdateRateHz
    });
});

app.MapGet("/api/status", (EmulatorState state, WebSocketHub hub) =>
    Results.Ok(new { paused = state.IsPaused, clients = hub.ClientCount }));

app.MapPost("/api/emulator/pause", (EmulatorState state) => { state.Pause(); return Results.NoContent(); });
app.MapPost("/api/emulator/resume", (EmulatorState state) => { state.Resume(); return Results.NoContent(); });

app.MapGet("/health", () => Results.Ok("healthy"));

app.Run();

public partial class Program;
