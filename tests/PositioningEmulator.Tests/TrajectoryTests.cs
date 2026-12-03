using PositioningEmulator.Api.Simulation;

namespace PositioningEmulator.Tests;

public class TrajectoryTests
{
    private const double Tolerance = 1e-9;

    // A 10 m x 10 m square, perimeter 40 m.
    private static readonly Point3[] Square =
    [
        new(0, 0, 0), new(10, 0, 0), new(10, 10, 0), new(0, 10, 0)
    ];

    private static void AssertPoint(Point3 expected, Point3 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
    }

    [Fact]
    public void Starts_at_first_waypoint()
    {
        var t = new Trajectory("T1", Square, 1, TrajectoryMode.Loop);
        AssertPoint(new Point3(0, 0, 0), t.PositionAt(TimeSpan.Zero));
    }

    [Fact]
    public void Moves_along_segment_at_given_speed()
    {
        var t = new Trajectory("T1", Square, speedMetersPerSecond: 2, TrajectoryMode.Loop);
        AssertPoint(new Point3(5, 0, 0), t.PositionAt(TimeSpan.FromSeconds(2.5)));
    }

    [Fact]
    public void Loop_closes_the_path_and_wraps_around()
    {
        var t = new Trajectory("T1", Square, 1, TrajectoryMode.Loop);
        Assert.Equal(40, t.Length, Tolerance);
        AssertPoint(new Point3(0, 5, 0), t.PositionAt(TimeSpan.FromSeconds(35)));  // on the closing segment
        AssertPoint(new Point3(3, 0, 0), t.PositionAt(TimeSpan.FromSeconds(43)));  // second lap
    }

    [Fact]
    public void PingPong_walks_back_after_the_last_waypoint()
    {
        var line = new[] { new Point3(0, 0, 0), new Point3(10, 0, 0) };
        var t = new Trajectory("T1", line, 1, TrajectoryMode.PingPong);
        AssertPoint(new Point3(10, 0, 0), t.PositionAt(TimeSpan.FromSeconds(10)));
        AssertPoint(new Point3(7, 0, 0), t.PositionAt(TimeSpan.FromSeconds(13)));
        AssertPoint(new Point3(0, 0, 0), t.PositionAt(TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public void Once_stops_at_the_last_waypoint()
    {
        var t = new Trajectory("T1", Square, 1, TrajectoryMode.Once);
        AssertPoint(new Point3(0, 10, 0), t.PositionAt(TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Interpolates_z_between_waypoints()
    {
        var ramp = new[] { new Point3(0, 0, 0), new Point3(0, 0, 4) };
        var t = new Trajectory("LIFT", ramp, 1, TrajectoryMode.Once);
        AssertPoint(new Point3(0, 0, 1), t.PositionAt(TimeSpan.FromSeconds(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_non_positive_speed(double speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Trajectory("T1", Square, speed, TrajectoryMode.Loop));
    }

    [Fact]
    public void Rejects_single_waypoint()
    {
        Assert.Throws<ArgumentException>(() => new Trajectory("T1", [new Point3(1, 1, 1)], 1, TrajectoryMode.Loop));
    }

    [Fact]
    public void TagOptions_maps_2d_waypoints_to_z_zero()
    {
        var options = new TagOptions { Id = "T1", Speed = 1, Waypoints = [[0, 0], [4, 0]] };
        var t = options.ToTrajectory();
        AssertPoint(new Point3(2, 0, 0), t.PositionAt(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void TagOptions_rejects_malformed_waypoint()
    {
        var options = new TagOptions { Id = "T1", Waypoints = [[0, 0], [1]] };
        Assert.Throws<InvalidOperationException>(() => options.ToTrajectory());
    }
}
