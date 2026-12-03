namespace PositioningEmulator.Api.Simulation;

/// <summary>Bound from the "Emulator" section of appsettings.json.</summary>
public sealed class EmulatorOptions
{
    public const string SectionName = "Emulator";

    /// <summary>How many position updates per second each tag sends.</summary>
    public int UpdateRateHz { get; set; } = 10;

    /// <summary>Standard deviation of measurement noise in meters (0 = perfect data).</summary>
    public double NoiseStdDevMeters { get; set; } = 0.05;

    public AreaOptions Area { get; set; } = new();
    public List<AnchorOptions> Anchors { get; set; } = [];
    public List<TagOptions> Tags { get; set; } = [];
}

public sealed class AreaOptions
{
    public double Width { get; set; } = 20;
    public double Height { get; set; } = 12;
}

public sealed class AnchorOptions
{
    public string Id { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
}

public sealed class TagOptions
{
    public string Id { get; set; } = "";
    public double Speed { get; set; } = 1.0;
    public TrajectoryMode Mode { get; set; } = TrajectoryMode.Loop;
    public List<double[]> Waypoints { get; set; } = [];

    public Trajectory ToTrajectory()
    {
        var points = Waypoints.Select((w, i) => w.Length switch
        {
            2 => new Point3(w[0], w[1], 0),
            3 => new Point3(w[0], w[1], w[2]),
            _ => throw new InvalidOperationException($"Tag '{Id}' waypoint #{i} must have 2 or 3 numbers [x, y, z].")
        }).ToList();

        return new Trajectory(Id, points, Speed, Mode);
    }
}
