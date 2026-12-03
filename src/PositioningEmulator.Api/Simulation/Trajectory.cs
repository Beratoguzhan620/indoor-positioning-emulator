namespace PositioningEmulator.Api.Simulation;

public readonly record struct Point3(double X, double Y, double Z)
{
    public static Point3 Lerp(Point3 a, Point3 b, double t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

    public double DistanceTo(Point3 other)
    {
        var dx = other.X - X;
        var dy = other.Y - Y;
        var dz = other.Z - Z;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}

public enum TrajectoryMode
{
    Loop,     // after the last waypoint, go back to the first one
    PingPong, // walk the path forward, then backward
    Once      // stop at the last waypoint
}

/// <summary>
/// A tag moving along a polyline of waypoints at a constant speed (m/s).
/// Position is a pure function of elapsed time, which keeps it easy to test.
/// </summary>
public sealed class Trajectory
{
    private readonly Point3[] _points;
    private readonly double[] _cumulative; // distance from the start to each waypoint

    public string TagId { get; }
    public double SpeedMetersPerSecond { get; }
    public TrajectoryMode Mode { get; }
    public double Length { get; }
    public IReadOnlyList<Point3> Waypoints => _points;

    public Trajectory(string tagId, IReadOnlyList<Point3> waypoints, double speedMetersPerSecond, TrajectoryMode mode)
    {
        if (string.IsNullOrWhiteSpace(tagId)) throw new ArgumentException("Tag id is required.", nameof(tagId));
        if (waypoints is null || waypoints.Count < 2) throw new ArgumentException("At least two waypoints are required.", nameof(waypoints));
        if (speedMetersPerSecond <= 0) throw new ArgumentOutOfRangeException(nameof(speedMetersPerSecond), "Speed must be positive.");

        TagId = tagId;
        SpeedMetersPerSecond = speedMetersPerSecond;
        Mode = mode;

        _points = mode == TrajectoryMode.Loop && waypoints[0] != waypoints[^1]
            ? [.. waypoints, waypoints[0]] // close the loop
            : [.. waypoints];

        _cumulative = new double[_points.Length];
        for (var i = 1; i < _points.Length; i++)
            _cumulative[i] = _cumulative[i - 1] + _points[i - 1].DistanceTo(_points[i]);

        Length = _cumulative[^1];
        if (Length <= 0) throw new ArgumentException("Waypoints must not all be the same point.", nameof(waypoints));
    }

    public Point3 PositionAt(TimeSpan elapsed)
    {
        var travelled = Math.Max(0, elapsed.TotalSeconds) * SpeedMetersPerSecond;
        return PositionAtDistance(Normalize(travelled));
    }

    private double Normalize(double travelled) => Mode switch
    {
        TrajectoryMode.Loop => travelled % Length,
        TrajectoryMode.Once => Math.Min(travelled, Length),
        TrajectoryMode.PingPong => PingPong(travelled),
        _ => throw new InvalidOperationException($"Unknown mode {Mode}.")
    };

    private double PingPong(double travelled)
    {
        var cycle = travelled % (2 * Length);
        return cycle <= Length ? cycle : 2 * Length - cycle;
    }

    private Point3 PositionAtDistance(double distance)
    {
        // Binary search for the segment that contains this distance.
        var index = Array.BinarySearch(_cumulative, distance);
        if (index >= 0) return _points[index];

        var next = ~index;
        if (next >= _points.Length) return _points[^1];

        var start = next - 1;
        var segmentLength = _cumulative[next] - _cumulative[start];
        var t = segmentLength == 0 ? 0 : (distance - _cumulative[start]) / segmentLength;
        return Point3.Lerp(_points[start], _points[next], t);
    }
}
