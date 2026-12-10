using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Extra.Machinima.Storage;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchWaypointJsonFormatter"/> (Ctrl+F12 waypoint line).
/// </summary>
public sealed class MchWaypointJsonFormatterTests
{
  /// <summary>The line holds position and yaw/pitch/roll with at most two decimals, culture-independent.</summary>
  [Fact]
  public void Format_PositionAndAngles()
  {
    // Arrange: A rotation with all three angles.
    Quaternion rotation = Quaternion.RotationYawPitchRoll(
      MathUtil.DegreesToRadians(35f), MathUtil.DegreesToRadians(-20f), MathUtil.DegreesToRadians(8f));

    // Act: Format.
    string line = MchWaypointJsonFormatter.Format(new Vector3(1.5f, -2f, 10.256f), rotation);

    // Assert: Exact JSON line.
    Assert.Equal("{\"time\":0,\"position\":[1.5,-2,10.26],\"yawPitchRoll\":[35,-20,8]},", line);
  }

  /// <summary>Tiny negative values that round to zero print as "0", not "-0".</summary>
  [Fact]
  public void Format_TinyNegative_NoNegativeZero()
  {
    // Arrange: A tiny negative position component and a tiny negative yaw.
    Quaternion rotation = Quaternion.RotationYawPitchRoll(MathUtil.DegreesToRadians(-0.001f), 0f, 0f);

    // Act: Format.
    string line = MchWaypointJsonFormatter.Format(new Vector3(-0.001f, 0f, -0.004f), rotation);

    // Assert: No negative zero anywhere.
    Assert.Equal("{\"time\":0,\"position\":[0,0,0],\"yawPitchRoll\":[0,0,0]},", line);
  }

  /// <summary>The line, without its trailing comma, is a waypoint the file reader accepts.</summary>
  [Fact]
  public void Format_LineIsReadableWaypoint()
  {
    // Arrange: A logged line put into a file.
    string line = MchWaypointJsonFormatter.Format(new Vector3(1f, 2f, 3f), Quaternion.Identity).TrimEnd(',');
    string json = $$"""{ "name": "Logged", "tracks": [ { "waypoints": [ {{line}} ] } ] }""";

    // Act: Read.
    var waypoint = MchAnimationSerializer.Deserialize(json).Tracks[0].Waypoints[0];

    // Assert: Same pose.
    MchTestHelpers.AssertNear(new Vector3(1f, 2f, 3f), waypoint.Position);
    MchTestHelpers.AssertSameRotation(Quaternion.Identity, waypoint.Rotation);
  }
}
