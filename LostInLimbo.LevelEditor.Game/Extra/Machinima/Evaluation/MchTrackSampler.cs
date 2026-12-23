using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;

/// <summary>
/// Computes the pose of a track at a given time by interpolating between its waypoints.
/// </summary>
/// <remarks>
/// <para>Before the first waypoint the track holds the first pose; after the last waypoint it holds the last pose.</para>
/// <para>
/// Between waypoints the local segment time is eased with the leaving waypoint's <see cref="MchWaypoint.Easing"/>, then:
/// <see cref="EnMchInterpolation.Linear"/> uses lerp and slerp; <see cref="EnMchInterpolation.Smooth"/> uses a cubic
/// Hermite curve with Catmull-Rom tangents in units per second (time is used as the knots, so speed stays continuous
/// across segments of different lengths; end tangents are one-sided) and squad for rotation. A waypoint equal to a
/// neighbor (a hold: same position, look-at point or rotation) gets zero velocity in that channel, so the curve eases
/// into and out of the hold and stays still during it instead of overshooting.
/// </para>
/// <para>Quaternions are sign-aligned to their neighbor before interpolation, so rotation takes the short way.</para>
/// <para>
/// Look-at waypoints (<see cref="MchWaypoint.LookAtPoint"/>) add aiming, and can be mixed with plain ones. Three
/// channels are sampled and blended:
/// the <b>key rotation</b> (interpolated <see cref="MchWaypoint.Rotation"/> of all waypoints, as above);
/// the <b>look-at point</b>, interpolated over the look-at waypoints only (<see cref="MchTrack.LookAtWaypoints"/>) and
/// held before the first and after the last of them;
/// and the <b>aim weight</b>, 1 at look-at waypoints and 0 at plain ones, blended with smoothstep inside a segment so
/// the handover starts and ends without a jump in turning speed.
/// The result is the key rotation slerped toward the rotation aimed at the point by the aim weight. Re-aiming every
/// sample keeps the point in view during fast passes, which interpolated key rotations do not. When the aim is
/// undefined (point on the object, or straight above or below it), the key rotation is used.
/// Tracks of only look-at or only plain waypoints have a constant weight (1 or 0).
/// </para>
/// </remarks>
public static class MchTrackSampler
{
  /// <summary>Largest distance at which two channel values count as the same (a hold), in meters.</summary>
  private const float HoldDistance = 1e-4f;

  /// <summary>
  /// Largest length of the difference of two unit quaternions at which they count as the same rotation (a hold): about
  /// 0.01° apart. Not a limit on their dot product: so close to 1, a float can't express it.
  /// </summary>
  private const float HoldRotationDistance = 1e-4f;

  /// <summary>
  /// Computes the pose of a track at a time.
  /// </summary>
  /// <param name="track">Track to sample.</param>
  /// <param name="timeSeconds">Track time in seconds (waypoint time base); any finite value.</param>
  /// <returns>Pose at that time.</returns>
  /// <exception cref="ArgumentNullException">The track is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The time is not finite.</exception>
  public static MchPose Sample(MchTrack track, float timeSeconds)
  {
    ArgumentNullException.ThrowIfNull(track);
    if (!float.IsFinite(timeSeconds)) throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Time must be finite.");

    IReadOnlyList<MchWaypoint> waypoints = track.Waypoints;
    MchWaypoint first = waypoints[0];
    MchWaypoint last = waypoints[^1];
    if (timeSeconds <= first.TimeSeconds) return new MchPose(first.Position, first.Rotation);
    if (timeSeconds >= last.TimeSeconds) return new MchPose(last.Position, last.Rotation);

    int segment = FindSegment(waypoints, timeSeconds);
    MchWaypoint start = waypoints[segment];
    MchWaypoint end = waypoints[segment + 1];
    float segmentSeconds = end.TimeSeconds - start.TimeSeconds;
    float eased = MchEasingFunctions.Apply(start.Easing, (timeSeconds - start.TimeSeconds) / segmentSeconds);

    Vector3 position = InterpolateVector(waypoints, track.Interpolation, segment, eased, PositionOf);
    float aimWeight = track.UsesLookAt ? AimWeight(start, end, eased) : 0f;

    // Aiming at least partly. When fully aiming, the key rotation is only needed if the aim is undefined.
    if (aimWeight > 0f)
    {
      Vector3 lookAtPoint = SampleLookAtPoint(track, timeSeconds);
      if (MchWaypoint.TryLookRotation(lookAtPoint - position, out Quaternion aimed))
      {
        if (aimWeight >= 1f) return new MchPose(position, aimed);

        // Handover between aiming and key rotations: the short way between two arbitrary rotations is wanted here,
        // so Stride's shortest-path slerp is the right one.
        Quaternion key = InterpolateRotation(track, segment, eased);
        return new MchPose(position, Quaternion.Normalize(Quaternion.Slerp(key, aimed, aimWeight)));
      }
    }
    return new MchPose(position, InterpolateRotation(track, segment, eased));
  }

  /// <summary>
  /// Computes the aim weight inside a segment: 1 at look-at waypoints, 0 at plain ones, blended with smoothstep.
  /// </summary>
  /// <param name="start">Segment start waypoint.</param>
  /// <param name="end">Segment end waypoint.</param>
  /// <param name="t">Eased local time in [0, 1].</param>
  /// <returns>Weight in [0, 1].</returns>
  private static float AimWeight(MchWaypoint start, MchWaypoint end, float t)
  {
    float startWeight = start.LookAtPoint.HasValue ? 1f : 0f;
    float endWeight = end.LookAtPoint.HasValue ? 1f : 0f;
    return startWeight + (endWeight - startWeight) * Smoothstep(t);
  }

  /// <summary>Smoothstep 3t² − 2t³: from 0 to 1 with zero slope at both ends.</summary>
  /// <param name="t">Value in [0, 1].</param>
  /// <returns>Smoothed value in [0, 1].</returns>
  private static float Smoothstep(float t) => t * t * (3f - 2f * t);

  /// <summary>
  /// Samples the look-at point over the track's look-at waypoints only, with the track's interpolation and the easing
  /// of the look-at sub-segment's start waypoint. Held before the first and after the last look-at waypoint.
  /// </summary>
  /// <param name="track">Track with at least one look-at waypoint.</param>
  /// <param name="timeSeconds">Track time in seconds.</param>
  /// <returns>Look-at point.</returns>
  private static Vector3 SampleLookAtPoint(MchTrack track, float timeSeconds)
  {
    IReadOnlyList<MchWaypoint> lookAtWaypoints = track.LookAtWaypoints;
    MchWaypoint first = lookAtWaypoints[0];
    MchWaypoint last = lookAtWaypoints[^1];
    if (timeSeconds <= first.TimeSeconds) return LookAtPointOf(first);
    if (timeSeconds >= last.TimeSeconds) return LookAtPointOf(last);

    int segment = FindSegment(lookAtWaypoints, timeSeconds);
    MchWaypoint start = lookAtWaypoints[segment];
    MchWaypoint end = lookAtWaypoints[segment + 1];
    float eased = MchEasingFunctions.Apply(start.Easing, (timeSeconds - start.TimeSeconds) / (end.TimeSeconds - start.TimeSeconds));
    return InterpolateVector(lookAtWaypoints, track.Interpolation, segment, eased, LookAtPointOf);
  }

  /// <summary>Selects a waypoint's position.</summary>
  /// <param name="waypoint">Waypoint.</param>
  /// <returns>Position.</returns>
  private static Vector3 PositionOf(MchWaypoint waypoint) => waypoint.Position;

  /// <summary>Selects a waypoint's look-at point; only called on <see cref="MchTrack.LookAtWaypoints"/>, which all have one.</summary>
  /// <param name="waypoint">Waypoint.</param>
  /// <returns>Look-at point.</returns>
  private static Vector3 LookAtPointOf(MchWaypoint waypoint) => waypoint.LookAtPoint.GetValueOrDefault();

  /// <summary>
  /// Interpolates a vector channel (position or look-at point) inside a segment of a waypoint sequence.
  /// </summary>
  /// <param name="waypoints">Waypoint sequence in time order: the whole track, or its look-at waypoints.</param>
  /// <param name="interpolation">Interpolation to use.</param>
  /// <param name="segment">Index of the segment's start waypoint in <paramref name="waypoints"/>.</param>
  /// <param name="t">Eased local time in [0, 1].</param>
  /// <param name="select">Selects the channel from a waypoint.</param>
  /// <returns>Interpolated value.</returns>
  private static Vector3 InterpolateVector(
    IReadOnlyList<MchWaypoint> waypoints, EnMchInterpolation interpolation, int segment, float t, Func<MchWaypoint, Vector3> select)
  {
    return interpolation switch
    {
      EnMchInterpolation.Linear => Vector3.Lerp(select(waypoints[segment]), select(waypoints[segment + 1]), t),
      EnMchInterpolation.Smooth => SmoothVector(waypoints, segment, t, select),
      _ => throw new InvalidOperationException($"Unknown interpolation {interpolation}."),
    };
  }

  /// <summary>
  /// Interpolates the key rotations inside a segment with the track's interpolation.
  /// </summary>
  /// <param name="track">Track.</param>
  /// <param name="segment">Index of the segment's start waypoint.</param>
  /// <param name="t">Eased local time in [0, 1].</param>
  /// <returns>Normalized rotation.</returns>
  private static Quaternion InterpolateRotation(MchTrack track, int segment, float t)
  {
    IReadOnlyList<MchWaypoint> waypoints = track.Waypoints;
    Quaternion start = waypoints[segment].Rotation;
    return track.Interpolation switch
    {
      EnMchInterpolation.Linear => Quaternion.Normalize(Quaternion.Slerp(start, AlignTo(waypoints[segment + 1].Rotation, start), t)),
      EnMchInterpolation.Smooth => SmoothRotation(waypoints, segment, t),
      _ => throw new InvalidOperationException($"Unknown interpolation {track.Interpolation}."),
    };
  }

  /// <summary>
  /// Finds the segment containing a time: the largest index whose waypoint time is at or before it.
  /// </summary>
  /// <param name="waypoints">Waypoints in time order, at least two.</param>
  /// <param name="timeSeconds">Time strictly inside the track.</param>
  /// <returns>Index of the segment's start waypoint, from 0 to count − 2.</returns>
  private static int FindSegment(IReadOnlyList<MchWaypoint> waypoints, float timeSeconds)
  {
    // Binary search; tracks are short, but this keeps sampling cheap for long ones too.
    int low = 0;
    int high = waypoints.Count - 2;
    while (low < high)
    {
      int middle = (low + high + 1) / 2;
      if (waypoints[middle].TimeSeconds <= timeSeconds) low = middle;
      else high = middle - 1;
    }
    return low;
  }

  /// <summary>
  /// Evaluates the cubic Hermite curve of a vector channel inside a segment.
  /// </summary>
  /// <param name="waypoints">Waypoints in time order.</param>
  /// <param name="segment">Index of the segment's start waypoint.</param>
  /// <param name="t">Eased local time in [0, 1].</param>
  /// <param name="select">Selects the channel from a waypoint.</param>
  /// <returns>Value on the curve.</returns>
  private static Vector3 SmoothVector(IReadOnlyList<MchWaypoint> waypoints, int segment, float t, Func<MchWaypoint, Vector3> select)
  {
    MchWaypoint start = waypoints[segment];
    MchWaypoint end = waypoints[segment + 1];
    float segmentSeconds = end.TimeSeconds - start.TimeSeconds;

    // Velocities (units per second) scaled to the segment's length, as the Hermite basis expects.
    Vector3 startTangent = Velocity(waypoints, segment, select) * segmentSeconds;
    Vector3 endTangent = Velocity(waypoints, segment + 1, select) * segmentSeconds;

    float t2 = t * t;
    float t3 = t2 * t;
    float h00 = 2f * t3 - 3f * t2 + 1f;
    float h10 = t3 - 2f * t2 + t;
    float h01 = -2f * t3 + 3f * t2;
    float h11 = t3 - t2;
    return h00 * select(start) + h10 * startTangent + h01 * select(end) + h11 * endTangent;
  }

  /// <summary>
  /// Computes the Catmull-Rom velocity at a waypoint, with time as the knots: the difference of its neighbors over
  /// their time difference; one-sided at the ends of the track. Zero at a hold: when the waypoint's value equals a
  /// neighbor's, so the curve eases into and out of the hold and stays still during it.
  /// </summary>
  /// <param name="waypoints">Waypoints in time order, at least two.</param>
  /// <param name="index">Waypoint index.</param>
  /// <param name="select">Selects the channel from a waypoint.</param>
  /// <returns>Velocity in units per second.</returns>
  private static Vector3 Velocity(IReadOnlyList<MchWaypoint> waypoints, int index, Func<MchWaypoint, Vector3> select)
  {
    MchWaypoint previous = waypoints[Math.Max(index - 1, 0)];
    MchWaypoint next = waypoints[Math.Min(index + 1, waypoints.Count - 1)];
    Vector3 value = select(waypoints[index]);

    // A neighbor equal to the waypoint (not the waypoint itself, as at the track ends) makes a hold.
    bool holdBefore = index > 0 && IsSameValue(select(previous), value);
    bool holdAfter = index < waypoints.Count - 1 && IsSameValue(select(next), value);
    if (holdBefore || holdAfter) return Vector3.Zero;

    return (select(next) - select(previous)) / (next.TimeSeconds - previous.TimeSeconds);
  }

  /// <summary>
  /// Tells whether two channel values are the same, so the waypoints between them form a hold.
  /// </summary>
  /// <param name="a">First value.</param>
  /// <param name="b">Second value.</param>
  /// <returns>True when they are within <see cref="HoldDistance"/>.</returns>
  private static bool IsSameValue(Vector3 a, Vector3 b) => Vector3.DistanceSquared(a, b) <= HoldDistance * HoldDistance;

  /// <summary>
  /// Tells whether two unit rotations are the same, so the waypoints between them form a hold.
  /// </summary>
  /// <param name="a">First rotation.</param>
  /// <param name="b">Second rotation.</param>
  /// <returns>True when they are within about 0.01° (either sign).</returns>
  private static bool IsSameRotation(Quaternion a, Quaternion b) =>
    (AlignTo(b, a) - a).LengthSquared() <= HoldRotationDistance * HoldRotationDistance;

  /// <summary>
  /// Evaluates squad rotation inside a segment, using the neighboring waypoints (repeated at the track's ends).
  /// At a hold (equal neighboring rotations) the rotation eases to a stop instead of overshooting.
  /// </summary>
  /// <param name="waypoints">Waypoints in time order.</param>
  /// <param name="segment">Index of the segment's start waypoint.</param>
  /// <param name="t">Eased local time in [0, 1].</param>
  /// <returns>Normalized rotation.</returns>
  private static Quaternion SmoothRotation(IReadOnlyList<MchWaypoint> waypoints, int segment, float t)
  {
    // Sign-align in chain order, so every neighboring pair is on the same hemisphere (short way).
    Quaternion start = waypoints[segment].Rotation;
    Quaternion before = AlignTo(waypoints[Math.Max(segment - 1, 0)].Rotation, start);
    Quaternion end = AlignTo(waypoints[segment + 1].Rotation, start);
    Quaternion after = AlignTo(waypoints[Math.Min(segment + 2, waypoints.Count - 1)].Rotation, end);

    // Own control points: Stride's Quaternion.SquadSetup (inherited from SharpDX) uses Exponential(q) where the
    // inverse belongs and gives wrong curves. Squad = slerp(slerp(q1, q2, t), slerp(a1, b2, t), 2t(1 − t)).
    // The slerps must not take the shortest path (Stride's Slerp and Squad do): for a large turn the control points
    // span more than 180°, and a shortest-path slerp would go around the other way.
    // At a hold (a neighbor with the same rotation) the control point is the rotation itself: no angular velocity,
    // so the turn eases into and out of the hold and the rotation stays still during it.
    bool startHolds = (segment > 0 && IsSameRotation(before, start)) || IsSameRotation(start, end);
    bool endHolds = IsSameRotation(start, end) || (segment + 2 < waypoints.Count && IsSameRotation(end, after));
    Quaternion startControl = startHolds ? start : SquadControl(before, start, end);
    Quaternion endControl = endHolds ? end : SquadControl(start, end, after);
    Quaternion outer = SlerpNoFlip(start, end, t);
    Quaternion inner = SlerpNoFlip(startControl, endControl, t);
    return Quaternion.Normalize(SlerpNoFlip(outer, inner, 2f * t * (1f - t)));
  }

  /// <summary>
  /// Spherical interpolation along the arc from <paramref name="from"/> to <paramref name="to"/> exactly as given:
  /// unlike Stride's <c>Quaternion.Slerp</c>, it does not negate <paramref name="to"/>
  /// when their dot product is negative, so it can take the long way, as squad requires.
  /// </summary>
  /// <param name="from">Start quaternion (unit).</param>
  /// <param name="to">End quaternion (unit).</param>
  /// <param name="amount">Interpolation amount in [0, 1].</param>
  /// <returns>Interpolated quaternion (unit up to rounding).</returns>
  private static Quaternion SlerpNoFlip(Quaternion from, Quaternion to, float amount)
  {
    float dot = Math.Clamp(Quaternion.Dot(from, to), -1f, 1f);
    float angle = MathF.Acos(dot);
    float sine = MathF.Sin(angle);

    // Nearly equal: linear blend avoids dividing by ~0. (dot ≈ −1, opposite quaternions, is the same rotation
    // shifted by 360° and does not occur here: neighbors are sign-aligned and control points stay within it.)
    if (MathF.Abs(sine) < 1e-5f) return Quaternion.Normalize(Quaternion.Lerp(from, to, amount));

    float fromWeight = MathF.Sin((1f - amount) * angle) / sine;
    float toWeight = MathF.Sin(amount * angle) / sine;
    return new Quaternion(
      fromWeight * from.X + toWeight * to.X,
      fromWeight * from.Y + toWeight * to.Y,
      fromWeight * from.Z + toWeight * to.Z,
      fromWeight * from.W + toWeight * to.W);
  }

  /// <summary>
  /// Computes the squad control point at a rotation from its neighbors:
  /// q ⊗ exp(−(log(q⁻¹ ⊗ next) + log(q⁻¹ ⊗ previous)) / 4). Inputs must be unit and sign-aligned.
  /// </summary>
  /// <param name="previous">Previous rotation (the rotation itself at the start of a track).</param>
  /// <param name="current">Rotation the control point belongs to.</param>
  /// <param name="next">Next rotation (the rotation itself at the end of a track).</param>
  /// <returns>Control point.</returns>
  private static Quaternion SquadControl(Quaternion previous, Quaternion current, Quaternion next)
  {
    Quaternion inverse = Quaternion.Conjugate(current); // unit quaternion: conjugate is the inverse
    Vector3 toNext = Log(Hamilton(inverse, next));
    Vector3 toPrevious = Log(Hamilton(inverse, previous));
    return Quaternion.Normalize(Hamilton(current, Exp(-(toNext + toPrevious) / 4f)));
  }

  /// <summary>
  /// Hamilton product a ⊗ b. Written out because Stride's quaternion multiplication uses the reversed order.
  /// </summary>
  /// <param name="a">Left quaternion.</param>
  /// <param name="b">Right quaternion.</param>
  /// <returns>a ⊗ b.</returns>
  private static Quaternion Hamilton(Quaternion a, Quaternion b) => new(
    a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
    a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
    a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
    a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

  /// <summary>
  /// Logarithm of a unit quaternion: its rotation axis times half its angle (the vector part of the pure quaternion).
  /// </summary>
  /// <param name="q">Unit quaternion.</param>
  /// <returns>Vector part of log(q); zero for the identity.</returns>
  private static Vector3 Log(Quaternion q)
  {
    var axis = new Vector3(q.X, q.Y, q.Z);
    float sine = axis.Length();
    if (sine < 1e-6f) return Vector3.Zero;
    float halfAngle = MathF.Atan2(sine, q.W);
    return axis * (halfAngle / sine);
  }

  /// <summary>
  /// Exponential of a pure quaternion given by its vector part: the inverse of <see cref="Log"/>.
  /// </summary>
  /// <param name="v">Vector part.</param>
  /// <returns>Unit quaternion.</returns>
  private static Quaternion Exp(Vector3 v)
  {
    float halfAngle = v.Length();
    if (halfAngle < 1e-6f) return Quaternion.Identity;
    Vector3 axis = v * (MathF.Sin(halfAngle) / halfAngle);
    return new Quaternion(axis.X, axis.Y, axis.Z, MathF.Cos(halfAngle));
  }

  /// <summary>
  /// Returns the quaternion, or its negation (the same rotation), whichever lies on the reference's hemisphere.
  /// </summary>
  /// <param name="value">Quaternion to align.</param>
  /// <param name="reference">Reference quaternion.</param>
  /// <returns>Aligned quaternion.</returns>
  private static Quaternion AlignTo(Quaternion value, Quaternion reference)
  {
    return Quaternion.Dot(value, reference) < 0f ? -value : value;
  }
}
