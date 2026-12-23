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

  /// <summary>
  /// Smooth interpolation keeps a hold still: between two equal waypoints the pose does not drift, although the
  /// neighbours move. Regression: the hold's waypoints got a Catmull-Rom velocity from their neighbours, so the camera
  /// moved away and back during the hold.
  /// </summary>
  [Fact]
  public void Sample_Smooth_HoldStaysStill()
  {
    // Arrange: Move, hold 2 s (position and rotation equal), move again.
    MchTrack track = new("t", MchTarget.MainCamera,
    [
      MchWaypoint.FromYawPitchRoll(0f, new Vector3(-4f, 0f, 0f), -60f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(1f, new Vector3(0f, 0f, 0f), 0f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(3f, new Vector3(0f, 0f, 0f), 0f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(4f, new Vector3(4f, 0f, 2f), 90f, 0f, 0f),
    ], EnMchInterpolation.Smooth);

    foreach (float time in new[] { 1.25f, 2f, 2.75f })
    {
      // Act: Sample inside the hold.
      MchPose pose = MchTrackSampler.Sample(track, time);

      // Assert: The held pose.
      MchTestHelpers.AssertNear(Vector3.Zero, pose.Position);
      MchTestHelpers.AssertSameRotation(Quaternion.Identity, pose.Rotation);
    }
  }

  /// <summary>
  /// A held rotation stays still whatever it is. Regression: the hold was found by a dot product of exactly 1, but
  /// rounding gives many unit quaternions a dot product with themselves of slightly less, so those holds drifted.
  /// </summary>
  [Fact]
  public void Sample_Smooth_RotationHoldStaysStill_ForAnyRotation()
  {
    for (int yaw = 0; yaw < 360; yaw++)
    {
      // Arrange: Turn, hold 2 s, turn again.
      MchTrack track = new("t", MchTarget.MainCamera,
      [
        MchWaypoint.FromYawPitchRoll(0f, Vector3.Zero, yaw - 60f, 0f, 0f),
        MchWaypoint.FromYawPitchRoll(1f, Vector3.Zero, yaw, 20f, 5f),
        MchWaypoint.FromYawPitchRoll(3f, Vector3.Zero, yaw, 20f, 5f),
        MchWaypoint.FromYawPitchRoll(4f, Vector3.Zero, yaw + 90f, 0f, 0f),
      ], EnMchInterpolation.Smooth);

      // Act: Sample inside the hold, away from its middle, where a drift could cancel out.
      MchPose pose = MchTrackSampler.Sample(track, 1.5f);

      // Assert: The held rotation.
      MchTestHelpers.AssertSameRotation(track.Waypoints[1].Rotation, pose.Rotation);
    }
  }

  /// <summary>
  /// Smooth interpolation eases into and out of a hold: the speed falls to zero at the hold's first waypoint and
  /// rises from zero at its last one, with no jump.
  /// </summary>
  [Fact]
  public void Sample_Smooth_EasesIntoAndOutOfHold()
  {
    // Arrange: Move, hold, move.
    MchTrack track = new("t", MchTarget.MainCamera,
    [
      MchWaypoint.FromYawPitchRoll(0f, new Vector3(-4f, 0f, 0f), 0f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(1f, new Vector3(0f, 0f, 0f), 0f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(2f, new Vector3(0f, 0f, 0f), 0f, 0f, 0f),
      MchWaypoint.FromYawPitchRoll(3f, new Vector3(4f, 0f, 0f), 0f, 0f, 0f),
    ], EnMchInterpolation.Smooth);
    const float step = 0.001f;

    // Act: Speed just before the hold starts and just after it ends.
    float speedIn = Vector3.Distance(MchTrackSampler.Sample(track, 1f - step).Position, MchTrackSampler.Sample(track, 1f).Position) / step;
    float speedOut = Vector3.Distance(MchTrackSampler.Sample(track, 2f).Position, MchTrackSampler.Sample(track, 2f + step).Position) / step;

    // Assert: Near zero on both sides (a full-speed approach would be several m/s).
    Assert.True(speedIn < 0.05f, $"Speed into the hold {speedIn} m/s.");
    Assert.True(speedOut < 0.05f, $"Speed out of the hold {speedOut} m/s.");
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

  /// <summary>
  /// Smooth rotation through a large turn between two waypoints (140° yaw) turns steadily the right way. Regression:
  /// squad's inner control points then span more than 180°, and a shortest-path slerp went the other way around,
  /// swinging the camera about 180° off in the middle of the segment.
  /// </summary>
  [Fact]
  public void Sample_SmoothLargeTurn_TurnsTheRightWay()
  {
    // Arrange: Yaw 0° to 140° in 2 s.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromYawPitchRoll(0f, Vector3.Zero, 0f, 0f, 0f),
        MchWaypoint.FromYawPitchRoll(2f, Vector3.Zero, 140f, 0f, 0f),
      ],
      EnMchInterpolation.Smooth);

    // Act: Sample the middle and a sequence of times.
    MchPose middle = MchTrackSampler.Sample(track, 1f);
    float previousYaw = -1f;
    var yaws = new List<float>();
    for (int step = 0; step <= 20; step++)
    {
      float yaw = MathUtil.RadiansToDegrees(MchTrackSampler.Sample(track, step * 0.1f).Rotation.YawPitchRoll.X);
      yaws.Add(yaw);
    }

    // Assert: 70° in the middle (symmetric segment); yaw rises steadily from 0° to 140°.
    MchTestHelpers.AssertSameRotation(Quaternion.RotationYawPitchRoll(MathUtil.DegreesToRadians(70f), 0f, 0f), middle.Rotation);
    foreach (float yaw in yaws)
    {
      Assert.True(yaw >= previousYaw - 1e-3f, $"Yaw goes back: {string.Join(", ", yaws.Select(value => value.ToString("0.0")))}.");
      previousYaw = yaw;
    }
  }

  /// <summary>
  /// A look-at track keeps aiming at its look-at point between waypoints, not only at them. Regression: a fast
  /// two-waypoint pass past a point (the route of the room sneak-peek) swung about 15° off the point mid-segment,
  /// because the two key rotations were interpolated instead of re-aimed every frame.
  /// </summary>
  [Theory]
  [InlineData(EnMchInterpolation.Linear)]
  [InlineData(EnMchInterpolation.Smooth)]
  public void Sample_LookAtTrack_AimsAtPointBetweenWaypoints(EnMchInterpolation interpolation)
  {
    // Arrange: Straight pass that comes about 11 units from the look-at point.
    var lookAt = new Vector3(14f, 1f, 14f);
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, new Vector3(-17.00f, 1.33f, 26.65f), lookAt),
        MchWaypoint.FromLookAt(2f, new Vector3(28.96f, 1.33f, -13.98f), lookAt),
      ],
      interpolation);

    // Act: Sample along the pass and keep the worst aim error.
    float worstDegrees = 0f;
    float worstTime = 0f;
    for (int step = 0; step <= 40; step++)
    {
      float time = step * 0.05f;
      MchPose pose = MchTrackSampler.Sample(track, time);
      Vector3 expected = Vector3.Normalize(lookAt - pose.Position);
      float cosine = Math.Clamp(Vector3.Dot(expected, MchTestHelpers.Forward(pose.Rotation)), -1f, 1f);
      float errorDegrees = MathUtil.RadiansToDegrees(MathF.Acos(cosine));
      if (errorDegrees > worstDegrees)
      {
        worstDegrees = errorDegrees;
        worstTime = time;
      }
    }

    // Assert: Forward points at the look-at point all along.
    Assert.True(worstDegrees < 0.5f, $"At {worstTime:0.00} s the camera aims {worstDegrees:0.0}° off the look-at point.");
  }

  /// <summary>A moving look-at point is interpolated: half way through, the object aims at the middle point.</summary>
  [Fact]
  public void Sample_LookAtTrack_MovingPoint_IsInterpolated()
  {
    // Arrange: Camera stays put; the look-at point slides from (−5, 0, −10) to (5, 0, −10).
    var position = new Vector3(0f, 0f, 0f);
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, position, new Vector3(-5f, 0f, -10f)),
        MchWaypoint.FromLookAt(2f, position, new Vector3(5f, 0f, -10f)),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample half way.
    MchPose pose = MchTrackSampler.Sample(track, 1f);

    // Assert: Aims at (0, 0, −10), straight along −Z.
    MchTestHelpers.AssertNear(-Vector3.UnitZ, MchTestHelpers.Forward(pose.Rotation));
  }

  /// <summary>
  /// When the aim is undefined mid-segment (the path runs through the look-at point), sampling does not throw and
  /// falls back to the interpolated key rotation.
  /// </summary>
  [Fact]
  public void Sample_LookAtTrack_PathThroughPoint_FallsBack()
  {
    // Arrange: Straight line along X through the look-at point at the origin; the camera reaches it at 1 s.
    Vector3 lookAt = Vector3.Zero;
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, new Vector3(-4f, 0f, 0f), lookAt),
        MchWaypoint.FromLookAt(2f, new Vector3(4f, 0f, 0f), lookAt),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample exactly at the point.
    MchPose pose = MchTrackSampler.Sample(track, 1f);

    // Assert: A valid unit rotation (the key-rotation fallback), at the point.
    Assert.Equal(1f, pose.Rotation.Length(), MchTestHelpers.Tolerance);
    MchTestHelpers.AssertNear(lookAt, pose.Position);
  }

  #region Mixed look-at and plain waypoints

  /// <summary>
  /// Look-at then plain: the track starts aimed at the point and ends on the plain rotation, in both interpolations.
  /// </summary>
  [Theory]
  [InlineData(EnMchInterpolation.Linear)]
  [InlineData(EnMchInterpolation.Smooth)]
  public void Sample_MixedLookAtThenPlain_HitsBothEnds(EnMchInterpolation interpolation)
  {
    // Arrange: Camera at the origin; aims along −Z at 0 s, then yaw 90° at 2 s.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, Vector3.Zero, new Vector3(0f, 0f, -10f)),
        MchWaypoint.FromYawPitchRoll(2f, Vector3.Zero, 90f, 0f, 0f),
      ],
      interpolation);

    // Act: Sample at both waypoints.
    MchPose start = MchTrackSampler.Sample(track, 0f);
    MchPose end = MchTrackSampler.Sample(track, 2f);

    // Assert: Aimed at the start, plain rotation at the end.
    MchTestHelpers.AssertSameRotation(Quaternion.Identity, start.Rotation);
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(90f), end.Rotation);
  }

  /// <summary>
  /// Look-at then plain, half way: aim weight 0.5 blends the aimed rotation (yaw 0°) and the key rotation (yaw 45°),
  /// giving yaw 22.5°.
  /// </summary>
  [Fact]
  public void Sample_MixedLookAtThenPlain_MiddleBlendsAimAndKey()
  {
    // Arrange: Camera at the origin; aims along −Z at 0 s, then yaw 90° at 2 s.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, Vector3.Zero, new Vector3(0f, 0f, -10f)),
        MchWaypoint.FromYawPitchRoll(2f, Vector3.Zero, 90f, 0f, 0f),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample half way.
    MchPose pose = MchTrackSampler.Sample(track, 1f);

    // Assert: Half way between aim (0°) and key (45°).
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(22.5f), pose.Rotation);
  }

  /// <summary>
  /// The aim fades out with zero slope: just before the plain waypoint the rotation is within 0.1° of the key
  /// rotation, although aim and key differ by about 90° there. A linear fade would still be about 0.9° off.
  /// </summary>
  [Fact]
  public void Sample_MixedLookAtThenPlain_FadesOutSmoothly()
  {
    // Arrange: Camera at the origin; aims along −Z at 0 s, then yaw 90° at 2 s.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, Vector3.Zero, new Vector3(0f, 0f, -10f)),
        MchWaypoint.FromYawPitchRoll(2f, Vector3.Zero, 90f, 0f, 0f),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample 0.02 s before the plain waypoint.
    MchPose pose = MchTrackSampler.Sample(track, 1.98f);

    // Assert: Close to the key rotation there (slerp at 0.99 → yaw 89.1°).
    float offDegrees = MchTestHelpers.AngleDegrees(MchTestHelpers.Yaw(89.1f), pose.Rotation);
    Assert.True(offDegrees < 0.1f, $"The rotation is {offDegrees:0.000}° off the key rotation just before the plain waypoint.");
  }

  /// <summary>
  /// Plain then look-at: before the only look-at waypoint its point is held, so half way the aimed part already points
  /// at it: aim (yaw −90°) and key (yaw −45°) blend to yaw −67.5°.
  /// </summary>
  [Fact]
  public void Sample_MixedPlainThenLookAt_HoldsLookAtPoint()
  {
    // Arrange: Camera at the origin; plain identity at 0 s, aims at +X at 2 s.
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        new MchWaypoint(0f, Vector3.Zero, Quaternion.Identity),
        MchWaypoint.FromLookAt(2f, Vector3.Zero, new Vector3(10f, 0f, 0f)),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample half way.
    MchPose pose = MchTrackSampler.Sample(track, 1f);

    // Assert: Yaw −67.5°.
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(-67.5f), pose.Rotation);
  }

  /// <summary>
  /// Look-at, plain, look-at: the look-at point glides over the look-at waypoints only, skipping the plain one; at the
  /// plain waypoint the plain rotation is used.
  /// </summary>
  [Fact]
  public void Sample_MixedLookAtPlainLookAt_PointSkipsPlainWaypoint()
  {
    // Arrange: Camera at the origin. Look-at point moves from (0, 0, −10) at 0 s to (10, 0, 0) at 2 s; at 1 s it is
    // (5, 0, −5). The plain waypoint at 1 s aims there too (yaw −45°).
    var track = new MchTrack(
      "t",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, Vector3.Zero, new Vector3(0f, 0f, -10f)),
        new MchWaypoint(1f, Vector3.Zero, MchTestHelpers.Yaw(-45f)),
        MchWaypoint.FromLookAt(2f, Vector3.Zero, new Vector3(10f, 0f, 0f)),
      ],
      EnMchInterpolation.Linear);

    // Act: Sample at the plain waypoint and half way to it.
    MchPose atPlain = MchTrackSampler.Sample(track, 1f);
    MchPose halfWay = MchTrackSampler.Sample(track, 0.5f);

    // Assert: Plain rotation at 1 s. At 0.5 s: key yaw −22.5°; the point is (2.5, 0, −7.5), aim yaw −18.43°;
    // weight 0.5 blends them to −20.47°. (Holding the first point would give −11.25°.)
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(-45f), atPlain.Rotation);
    float aimDegrees = MathUtil.RadiansToDegrees(MathF.Atan(2.5f / 7.5f));
    MchTestHelpers.AssertSameRotation(MchTestHelpers.Yaw(-(22.5f + aimDegrees) / 2f), halfWay.Rotation);
  }

  #endregion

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
