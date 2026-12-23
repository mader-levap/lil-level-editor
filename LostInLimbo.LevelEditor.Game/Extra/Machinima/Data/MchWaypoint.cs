using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// One key pose of a track: where the object is, how it is rotated, and when.
/// </summary>
/// <remarks>
/// <para>
/// Use the factories <see cref="FromLookAt"/> and <see cref="FromYawPitchRoll"/> when authoring by hand;
/// the constructor takes a raw quaternion.
/// </para>
/// <para>
/// A waypoint with a <see cref="LookAtPoint"/> makes the object aim at a point: the sampler interpolates the point and
/// re-aims every frame, so the object keeps facing it between look-at waypoints too (interpolating two key rotations
/// would not). Look-at and plain waypoints can be mixed in one track; the aim fades in and out smoothly between them
/// (see <c>Docs/Extra/MACHINIMA.md</c>).
/// </para>
/// </remarks>
public sealed record MchWaypoint
{
  /// <summary>
  /// Smallest allowed squared distance between a look-at point and the position, and smallest squared length of the
  /// cross product of view direction and up; below that, the view rotation is undefined. Also the smallest squared length
  /// of a rotation given as a quaternion.
  /// </summary>
  private const float MinimumSquaredLength = 1e-8f;

  /// <summary>
  /// Initializes a new instance of the <see cref="MchWaypoint"/> class.
  /// </summary>
  /// <param name="timeSeconds">Time of the waypoint in seconds from the start of the track (after pre-roll).</param>
  /// <param name="position">World position.</param>
  /// <param name="rotation">World rotation; normalized here.</param>
  /// <param name="easing">Easing of the segment that leaves this waypoint.</param>
  /// <param name="lookAtPoint">World point the object aims at, or null for a plain rotation key (see <see cref="LookAtPoint"/>).</param>
  /// <exception cref="ArgumentOutOfRangeException">
  /// The time, position or look-at point is not finite, the rotation is zero or not finite, or the easing is unknown.
  /// </exception>
  public MchWaypoint(
    float timeSeconds, Vector3 position, Quaternion rotation, EnMchEasing easing = EnMchEasing.Linear, Vector3? lookAtPoint = null)
  {
    if (!float.IsFinite(timeSeconds)) throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Time must be finite.");
    if (!IsFinite(position)) throw new ArgumentOutOfRangeException(nameof(position), position, "Position must be finite.");
    if (!IsFinite(rotation) || rotation.LengthSquared() < MinimumSquaredLength)
      throw new ArgumentOutOfRangeException(nameof(rotation), rotation, "Rotation must be finite and non-zero.");
    if (!Enum.IsDefined(easing)) throw new ArgumentOutOfRangeException(nameof(easing), easing, "Unknown easing.");
    if (lookAtPoint is { } point && !IsFinite(point))
      throw new ArgumentOutOfRangeException(nameof(lookAtPoint), point, "Look-at point must be finite.");

    TimeSeconds = timeSeconds;
    Position = position;
    Rotation = Quaternion.Normalize(rotation);
    Easing = easing;
    LookAtPoint = lookAtPoint;
  }

  /// <summary>
  /// Gets the optional name of the waypoint, or null. Only a label for people (to refer to the waypoint when talking
  /// about the animation); it has no effect on playback. Set it with <c>with { Name = ... }</c>.
  /// </summary>
  public string? Name { get; init; }

  /// <summary>Gets the time of the waypoint in seconds from the start of the track (after pre-roll).</summary>
  public float TimeSeconds { get; }

  /// <summary>Gets the world position.</summary>
  public Vector3 Position { get; }

  /// <summary>Gets the world rotation (normalized).</summary>
  public Quaternion Rotation { get; }

  /// <summary>Gets the easing of the segment that leaves this waypoint (unused on the last waypoint).</summary>
  public EnMchEasing Easing { get; }

  /// <summary>
  /// Gets the world point the object aims at, or null for a plain rotation key. Around look-at waypoints the rotation is
  /// derived each frame from the interpolated point. <see cref="Rotation"/> should then be the aim at this waypoint
  /// (<see cref="FromLookAt"/> ensures it): it is the key rotation blended against toward plain waypoints, and the
  /// fallback when the aim is undefined.
  /// </summary>
  public Vector3? LookAtPoint { get; }

  /// <summary>
  /// Creates a waypoint whose object (camera) looks at a point, with no roll: its up stays as close to world up as possible.
  /// The point is kept (<see cref="LookAtPoint"/>), so a track made of such waypoints keeps aiming at it between waypoints.
  /// </summary>
  /// <param name="timeSeconds">Time of the waypoint in seconds from the start of the track.</param>
  /// <param name="position">World position.</param>
  /// <param name="lookAtPoint">World point to look at. The object's forward is its local −Z, as for Stride cameras.</param>
  /// <param name="easing">Easing of the segment that leaves this waypoint.</param>
  /// <returns>The waypoint.</returns>
  /// <exception cref="ArgumentException">
  /// The look-at point equals the position, or lies straight above or below it, a value is not finite, or the easing is
  /// unknown.
  /// </exception>
  public static MchWaypoint FromLookAt(float timeSeconds, Vector3 position, Vector3 lookAtPoint, EnMchEasing easing = EnMchEasing.Linear)
  {
    return new MchWaypoint(timeSeconds, position, LookRotation(lookAtPoint - position), easing, lookAtPoint);
  }

  /// <summary>
  /// Creates a waypoint from yaw, pitch and roll in degrees, as Stride's <see cref="Quaternion.RotationYawPitchRoll(float, float, float)"/>
  /// uses them: yaw turns around world Y, pitch around X, roll around Z. Zero angles look along −Z.
  /// </summary>
  /// <param name="timeSeconds">Time of the waypoint in seconds from the start of the track.</param>
  /// <param name="position">World position.</param>
  /// <param name="yawDegrees">Yaw in degrees; positive turns left (counter-clockwise seen from above).</param>
  /// <param name="pitchDegrees">Pitch in degrees; positive looks up.</param>
  /// <param name="rollDegrees">Roll in degrees; positive tilts counter-clockwise as seen from behind.</param>
  /// <param name="easing">Easing of the segment that leaves this waypoint.</param>
  /// <returns>The waypoint.</returns>
  /// <exception cref="ArgumentOutOfRangeException">A value is not finite, or the easing is unknown.</exception>
  public static MchWaypoint FromYawPitchRoll(
    float timeSeconds, Vector3 position, float yawDegrees, float pitchDegrees, float rollDegrees, EnMchEasing easing = EnMchEasing.Linear)
  {
    Quaternion rotation = Quaternion.RotationYawPitchRoll(
      MathUtil.DegreesToRadians(yawDegrees), MathUtil.DegreesToRadians(pitchDegrees), MathUtil.DegreesToRadians(rollDegrees));
    return new MchWaypoint(timeSeconds, position, rotation, easing);
  }

  /// <summary>
  /// Builds the rotation whose forward (local −Z) points along a direction, with up as close to world up as possible.
  /// </summary>
  /// <param name="direction">View direction; need not be normalized.</param>
  /// <returns>The rotation.</returns>
  /// <exception cref="ArgumentException">The direction is zero, not finite, or parallel to world up.</exception>
  public static Quaternion LookRotation(Vector3 direction)
  {
    if (direction.LengthSquared() < MinimumSquaredLength)
      throw new ArgumentException("The look-at point must differ from the position.", nameof(direction));
    if (!TryLookRotation(direction, out Quaternion rotation))
      throw new ArgumentException("The look-at point must not be straight above or below the position (roll is undefined).", nameof(direction));
    return rotation;
  }

  /// <summary>
  /// Builds the rotation whose forward (local −Z) points along a direction, with up as close to world up as possible,
  /// without throwing.
  /// </summary>
  /// <param name="direction">View direction; need not be normalized.</param>
  /// <param name="rotation">The rotation when the direction is usable; otherwise identity.</param>
  /// <returns>False when the direction is zero, not finite, or parallel to world up.</returns>
  public static bool TryLookRotation(Vector3 direction, out Quaternion rotation)
  {
    rotation = Quaternion.Identity;
    if (!IsFinite(direction) || direction.LengthSquared() < MinimumSquaredLength) return false;

    Vector3 forward = Vector3.Normalize(direction);
    Vector3 right = Vector3.Cross(forward, Vector3.UnitY);
    if (right.LengthSquared() < MinimumSquaredLength) return false;
    right = Vector3.Normalize(right);
    Vector3 up = Vector3.Cross(right, forward);

    // Rotation matrix rows are the local axes in world space; Stride objects look along local −Z (Backward = −forward).
    Matrix basis = Matrix.Identity;
    basis.Right = right;
    basis.Up = up;
    basis.Backward = -forward;
    rotation = Quaternion.Normalize(Quaternion.RotationMatrix(basis));
    return true;
  }

  /// <summary>Checks that all components of a vector are finite.</summary>
  /// <param name="value">Vector.</param>
  /// <returns>True when finite.</returns>
  private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

  /// <summary>Checks that all components of a quaternion are finite.</summary>
  /// <param name="value">Quaternion.</param>
  /// <returns>True when finite.</returns>
  private static bool IsFinite(Quaternion value) =>
    float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
}
