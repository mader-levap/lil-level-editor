using LostInLimbo.LevelEditor.Extra.Machinima.Animations;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchAnimationCatalog"/> and <see cref="MchWaypointCodeFormatter"/>.
/// </summary>
public sealed class MchAnimationCatalogTests
{
  /// <summary>Every hardcoded animation builds without throwing (its data passes validation).</summary>
  [Fact]
  public void Build_AllAnimations_AreValid()
  {
    foreach (EnMchAnimationId id in Enum.GetValues<EnMchAnimationId>())
    {
      // Act: Build.
      MchAnimation animation = MchAnimationCatalog.Build(id);

      // Assert: Has motion.
      Assert.NotEmpty(animation.Tracks);
      Assert.True(animation.DurationSeconds > 0f);
    }
  }

  /// <summary>The selected animation builds.</summary>
  [Fact]
  public void BuildSelected_Builds()
  {
    // Act: Build the selected one.
    MchAnimation animation = MchAnimationCatalog.BuildSelected();

    // Assert: Built.
    Assert.NotNull(animation);
  }

  /// <summary>The room circle loop is the animation F12 plays.</summary>
  [Fact]
  public void Selected_IsRoomCircleLoop()
  {
    // Assert: Default selection.
    Assert.Equal(EnMchAnimationId.RoomCircleLoop, MchAnimationCatalog.Selected);
  }

  /// <summary>
  /// The room circle loop loops, ends on its starting pose, and keeps every waypoint on the circle: 20 m from the Y
  /// axis, 1.5 m up, looking at (0, 1, 0).
  /// </summary>
  [Fact]
  public void RoomCircleLoop_IsClosedCircle()
  {
    // Act: Build.
    MchAnimation animation = MchAnimationCatalog.Build(EnMchAnimationId.RoomCircleLoop);
    MchTrack camera = Assert.Single(animation.Tracks);

    // Assert: Loops; last pose equals the first.
    Assert.True(animation.Loop);
    Assert.Equal(camera.Waypoints[0].Position, camera.Waypoints[^1].Position);
    MchTestHelpers.AssertSameRotation(camera.Waypoints[0].Rotation, camera.Waypoints[^1].Rotation);

    foreach (MchWaypoint waypoint in camera.Waypoints)
    {
      // Assert: On the circle, looking at the focus.
      Assert.Equal(20f, new Vector2(waypoint.Position.X, waypoint.Position.Z).Length(), 1e-3f);
      Assert.Equal(1.5f, waypoint.Position.Y, MchTestHelpers.Tolerance);
      Assert.Equal(new Vector3(0f, 1f, 0f), waypoint.LookAtPoint);
    }
  }

  /// <summary>
  /// The room circle loop waits on its first pose for the default pre-roll before it moves (a recording starts on a
  /// still frame), and the wait is not repeated after the first lap.
  /// </summary>
  [Fact]
  public void RoomCircleLoop_HoldsFirstPoseDuringPreRoll()
  {
    // Arrange: Playback of the room circle loop.
    MchAnimation animation = MchAnimationCatalog.Build(EnMchAnimationId.RoomCircleLoop);
    Vector3 firstPosition = animation.Tracks[0].Waypoints[0].Position;
    var playback = new MchPlayback();
    playback.Start(animation);

    // Act: Advance to just before the end of pre-roll.
    playback.Advance(MchAnimation.DefaultPreRollSeconds - 0.1f);
    Vector3 duringPreRoll = playback.SampleTrack(0).Position;

    // Assert: Default pre-roll; the camera still holds the first pose.
    Assert.Equal(MchAnimation.DefaultPreRollSeconds, animation.PreRollSeconds);
    MchTestHelpers.AssertNear(firstPosition, duringPreRoll);

    // Act: Finish pre-roll, then go one full lap further.
    playback.Advance(0.1f + animation.MotionSeconds + 1f);

    // Assert: One second into the second lap, not back in pre-roll.
    Assert.Equal(1f, playback.TrackSeconds, 1e-3f);
  }

  /// <summary>
  /// Both directions start at the same point; a quarter lap in, clockwise (seen from above) is on the +Z side and
  /// counter-clockwise on the −Z side. Both are closed loops on the same circle.
  /// </summary>
  /// <param name="direction">Direction of travel.</param>
  /// <param name="expectedQuarterZ">Expected Z a quarter lap in.</param>
  [Theory]
  [InlineData(EnMchCircleDirection.Clockwise, 20f)]
  [InlineData(EnMchCircleDirection.CounterClockwise, -20f)]
  public void RoomCircleLoop_Direction_SetsWayOfTravel(EnMchCircleDirection direction, float expectedQuarterZ)
  {
    // Act: Build in the given direction.
    MchTrack camera = Assert.Single(MchRoomCircleLoop.Build(direction).Tracks);

    // Assert: Same start, closed loop, quarter lap on the expected side.
    MchTestHelpers.AssertNear(new Vector3(20f, 1.5f, 0f), camera.Waypoints[0].Position);
    Assert.Equal(camera.Waypoints[0].Position, camera.Waypoints[^1].Position);
    MchPose quarter = MchTrackSampler.Sample(camera, camera.EndSeconds / 4f);
    Assert.Equal(0f, quarter.Position.X, 1e-3f);
    Assert.Equal(expectedQuarterZ, quarter.Position.Z, 1e-3f);
  }

  /// <summary>The parameterless build uses the <see cref="MchRoomCircleLoop.Direction"/> field.</summary>
  [Fact]
  public void RoomCircleLoop_Build_UsesDirectionField()
  {
    // Act: Build both ways.
    MchTrack byField = Assert.Single(MchRoomCircleLoop.Build().Tracks);
    MchTrack explicitly = Assert.Single(MchRoomCircleLoop.Build(MchRoomCircleLoop.Direction).Tracks);

    // Assert: Same path.
    Assert.Equal(explicitly.Waypoints[1].Position, byField.Waypoints[1].Position);
  }

  /// <summary>
  /// The loop seam is continuous: a moment before the end and a moment after the start are as close as two moments
  /// inside the motion, and the camera keeps looking at the same point.
  /// </summary>
  [Fact]
  public void RoomCircleLoop_SeamIsContinuous()
  {
    // Arrange: The camera track and a short time step.
    MchTrack camera = Assert.Single(MchAnimationCatalog.Build(EnMchAnimationId.RoomCircleLoop).Tracks);
    float end = camera.EndSeconds;
    const float step = 0.05f;

    // Act: Sample across the seam and across an ordinary stretch of the same length.
    MchPose beforeSeam = MchTrackSampler.Sample(camera, end - step);
    MchPose afterSeam = MchTrackSampler.Sample(camera, step);
    MchPose middleA = MchTrackSampler.Sample(camera, end / 2f - step);
    MchPose middleB = MchTrackSampler.Sample(camera, end / 2f + step);

    // Assert: Same distance travelled, same small turn, so the jump back to 0 is not visible.
    float seamDistance = Vector3.Distance(beforeSeam.Position, afterSeam.Position);
    float middleDistance = Vector3.Distance(middleA.Position, middleB.Position);
    Assert.Equal(middleDistance, seamDistance, 1e-3f);
    Assert.Equal(
      MchTestHelpers.AngleDegrees(middleA.Rotation, middleB.Rotation),
      MchTestHelpers.AngleDegrees(beforeSeam.Rotation, afterSeam.Rotation),
      0.05f);
  }

  /// <summary>
  /// The logged waypoint line round-trips: yaw/pitch/roll printed from a rotation rebuild the same rotation through
  /// <see cref="MchWaypoint.FromYawPitchRoll"/>.
  /// </summary>
  [Fact]
  public void Formatter_YawPitchRoll_RoundTrips()
  {
    // Arrange: A rotation with all three angles.
    Quaternion rotation = Quaternion.RotationYawPitchRoll(
      MathUtil.DegreesToRadians(35f), MathUtil.DegreesToRadians(-20f), MathUtil.DegreesToRadians(8f));

    // Act: Format.
    string line = MchWaypointCodeFormatter.Format(new Vector3(1.5f, -2f, 10.25f), rotation);

    // Assert: Position and angles are printed as C# floats.
    Assert.Equal("MchWaypoint.FromYawPitchRoll(0f, new Vector3(1.50f, -2.00f, 10.25f), 35.00f, -20.00f, 8.00f),", line);
  }

  /// <summary>
  /// Tiny negative values that round to zero print as "0.00f", not "-0.00f".
  /// </summary>
  [Fact]
  public void Formatter_TinyNegative_NoNegativeZero()
  {
    // Arrange: A tiny negative position component and a tiny negative yaw.
    Quaternion rotation = Quaternion.RotationYawPitchRoll(MathUtil.DegreesToRadians(-0.001f), 0f, 0f);

    // Act
    string line = MchWaypointCodeFormatter.Format(new Vector3(-0.001f, 0f, -0.004f), rotation);

    // Assert: No negative zero anywhere.
    Assert.DoesNotContain("-0.00f", line);
    Assert.Equal("MchWaypoint.FromYawPitchRoll(0f, new Vector3(0.00f, 0.00f, 0.00f), 0.00f, 0.00f, 0.00f),", line);
  }
}
