using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchTrackSampler"/>: interpolation between waypoints.
/// </summary>
public sealed class MchTrackSamplerTests
{
  /// <summary>Builds a four-waypoint track with uneven timing and turning rotations.</summary>
  /// <param name="interpolation">Interpolation to use.</param>
  /// <returns>Track.</returns>
  private static MchTrack FourPointTrack(EnMchInterpolation interpolation) => new(
    "t",
    MchTarget.MainCamera,
    [
      MchWaypoint.FromYawPitchRoll(0f, new Vector3(0f, 0f, 0f), 0f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(1f, new Vector3(4f, 1f, 0f), 45f, -10f, 0f),
      MchWaypoint.FromYawPitchRoll(3f, new Vector3(6f, 2f, 5f), 120f, 0f, 10f),
      MchWaypoint.FromYawPitchRoll(3.5f, new Vector3(2f, 0f, 8f), 200f, 5f, 0f),
    ],
    interpolation);

  /// <summary>Both interpolations pass exactly through every waypoint at its time.</summary>
  [Theory]
  [InlineData(EnMchInterpolation.Linear)]
  [InlineData(EnMchInterpolation.Smooth)]
  public void Sample_AtWaypointTimes_HitsWaypoints(EnMchInterpolation interpolation)
  {
    // Arrange: Four-point track.
    MchTrack track = FourPointTrack(interpolation);

    foreach (MchWaypoint waypoint in track.Waypoints)
    {
      // Act: Sample at the waypoint's time.
      MchPose pose = MchTrackSampler.Sample(track, waypoint.TimeSeconds);

      // Assert: Pose equals the waypoint.
      MchTestHelpers.AssertNear(waypoint.Position, pose.Position);
      MchTestHelpers.AssertSameRotation(waypoint.Rotation, pose.Rotation);
    }
  }

  /// <summary>Before the first and after the last waypoint the track holds the end poses.</summary>
  [Fact]
  public void Sample_OutsideTrack_Clamps()
  {
    // Arrange: Four-point track.
    MchTrack track = FourPointTrack(EnMchInterpolation.Smooth);

    // Act: Sample before and after.
    MchPose before = MchTrackSampler.Sample(track, -2f);
    MchPose after = MchTrackSampler.Sample(track, 10f);

    // Assert: First and last poses.
    MchTestHelpers.AssertNear(track.Waypoints[0].Position, before.Position);
    MchTestHelpers.AssertNear(track.Waypoints[^1].Position, after.Position);
    MchTestHelpers.AssertSameRotation(track.Waypoints[^1].Rotation, after.Rotation);
  }

  /// <summary>Linear interpolation at the middle of a segment gives the midpoint and the half-way rotation.</summary>
  [Fact]
  public void Sample_LinearMidpoint_IsHalfWay()
  {
    // Arrange: Two waypoints, yaw 0° to 90°.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromYawPitchRoll(0f, new Vector3(0f, 0f, 0f), 0f, 0f, 0f),
        MchWaypoint.FromYawPitchRoll(2f, new Vector3(4f, 2f, -6f), 90f, 0f, 0f),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample at 1 s.
    MchPose pose = MchTrackSampler.Sample(track, 1f);

    // Assert: Midpoint and 45° yaw.
    MchTestHelpers.AssertNear(new Vector3(2f, 1f, -3f), pose.Position);
    MchTestHelpers.AssertSameRotation(Quaternion.RotationYawPitchRoll(MathUtil.PiOverFour, 0f, 0f), pose.Rotation);
  }

  /// <summary>Easing on the leaving waypoint remaps the segment: EaseIn is behind linear at the midpoint.</summary>
  [Fact]
  public void Sample_EaseIn_LagsBehindLinear()
  {
    // Arrange: Straight line 0 → 8 on X, eased in.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        new MchWaypoint(0f, Vector3.Zero, Quaternion.Identity, EnMchEasing.EaseIn),
        new MchWaypoint(1f, new Vector3(8f, 0f, 0f), Quaternion.Identity),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample at 0.5 s.
    MchPose pose = MchTrackSampler.Sample(track, 0.5f);

    // Assert: 0.5³ × 8 = 1.
    MchTestHelpers.AssertNear(new Vector3(1f, 0f, 0f), pose.Position);
  }

  /// <summary>
  /// Smooth interpolation keeps speed continuous across a waypoint: the velocity just before and just after it match,
  /// even with segments of different lengths.
  /// </summary>
  [Fact]
  public void Sample_Smooth_VelocityContinuousAtWaypoint()
  {
    // Arrange: Four-point track; waypoint 2 at 3 s joins a 2 s and a 0.5 s segment.
    MchTrack track = FourPointTrack(EnMchInterpolation.Smooth);
    const float step = 1e-3f;

    // Act: Finite-difference velocity on both sides of 3 s.
    Vector3 before = (MchTrackSampler.Sample(track, 3f).Position - MchTrackSampler.Sample(track, 3f - step).Position) / step;
    Vector3 after = (MchTrackSampler.Sample(track, 3f + step).Position - MchTrackSampler.Sample(track, 3f).Position) / step;

    // Assert: Same velocity (loose tolerance for finite differences in floats).
    Assert.True(Vector3.Distance(before, after) < 0.1f, $"Velocity jumps from {before} to {after}.");
  }

  /// <summary>Opposite-sign quaternions (the same rotation) do not cause a full turn: the track stays still.</summary>
  [Theory]
  [InlineData(EnMchInterpolation.Linear)]
  [InlineData(EnMchInterpolation.Smooth)]
  public void Sample_OppositeSignQuaternions_TakeShortWay(EnMchInterpolation interpolation)
  {
    // Arrange: Same rotation stored as q and −q.
    Quaternion rotation = Quaternion.RotationYawPitchRoll(0.7f, 0.2f, 0f);
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [new MchWaypoint(0f, Vector3.Zero, rotation), new MchWaypoint(1f, Vector3.Zero, -rotation)],
      interpolation);

    // Act: Sample the middle.
    MchPose pose = MchTrackSampler.Sample(track, 0.5f);

    // Assert: Still the same rotation.
    MchTestHelpers.AssertSameRotation(rotation, pose.Rotation);
  }

  /// <summary>
  /// Smooth rotation at a steady rate around one axis stays steady between waypoints (squad control points are right):
  /// yaw 0°, 30°, 60°, 90° at 0, 1, 2, 3 s gives 45° at 1.5 s.
  /// </summary>
  [Fact]
  public void Sample_SmoothSteadyYaw_StaysSteady()
  {
    // Arrange: Steady yaw, one waypoint per second.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromYawPitchRoll(0f, Vector3.Zero, 0f, 0f, 0f),
        MchWaypoint.FromYawPitchRoll(1f, Vector3.Zero, 30f, 0f, 0f),
        MchWaypoint.FromYawPitchRoll(2f, Vector3.Zero, 60f, 0f, 0f),
        MchWaypoint.FromYawPitchRoll(3f, Vector3.Zero, 90f, 0f, 0f),
      ],
      EnMchInterpolation.Smooth);

    // Act: Sample in the middle segment.
    MchPose pose = MchTrackSampler.Sample(track, 1.5f);

    // Assert: 45° yaw.
    MchTestHelpers.AssertSameRotation(Quaternion.RotationYawPitchRoll(MathUtil.DegreesToRadians(45f), 0f, 0f), pose.Rotation);
  }

  /// <summary>A single-waypoint track is constant.</summary>
  [Fact]
  public void Sample_SingleWaypoint_IsConstant()
  {
    // Arrange: One waypoint at 1 s.
    MchWaypoint only = MchWaypoint.FromYawPitchRoll(1f, new Vector3(1f, 2f, 3f), 10f, 0f, 0f);
    var track = new MchTrack("t", MchTarget.MainCamera, [only]);

    // Act + Assert: Same pose at any time.
    foreach (float time in new[] { 0f, 1f, 5f })
    {
      MchPose pose = MchTrackSampler.Sample(track, time);
      MchTestHelpers.AssertNear(only.Position, pose.Position);
      MchTestHelpers.AssertSameRotation(only.Rotation, pose.Rotation);
    }
  }

  /// <summary>Sampled rotations are unit quaternions, as Stride transforms expect.</summary>
  [Fact]
  public void Sample_Smooth_RotationIsNormalized()
  {
    // Arrange: Four-point track.
    MchTrack track = FourPointTrack(EnMchInterpolation.Smooth);

    for (float time = 0f; time <= 3.5f; time += 0.1f)
    {
      // Act: Sample.
      MchPose pose = MchTrackSampler.Sample(track, time);

      // Assert: Unit length.
      Assert.Equal(1f, pose.Rotation.Length(), MchTestHelpers.Tolerance);
    }
  }
}
