using System;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Animations;

/// <summary>
/// Endless circle around a generated room: the camera orbits the world origin at a fixed distance and height, always
/// looking at the room's centre. Loops until stopped.
/// </summary>
/// <remarks>
/// <para>
/// The waypoints are generated: <see cref="WaypointCount"/> evenly spaced points on the circle, plus a closing waypoint
/// equal to the first one at the end time, so the loop jump (track time back to 0) lands on the same pose.
/// </para>
/// <para>
/// The track uses <see cref="EnMchInterpolation.Linear"/> on purpose. <see cref="EnMchInterpolation.Smooth"/> uses
/// one-sided tangents at the track's ends, which would kink the direction of travel at the loop seam (the jump to 0
/// cannot see the waypoints on the other side). With dense, evenly spaced waypoints every waypoint is the same small
/// bend, the seam included, and the path stays within a centimetre of the true circle. Aiming is re-done every frame
/// (look-at waypoints), so rotation turns smoothly anyway.
/// </para>
/// </remarks>
public static class MchRoomCircleLoop
{
  /// <summary>Direction the camera circles the room in, seen from above. Change it and rebuild to circle the other way.</summary>
  public const EnMchCircleDirection Direction = EnMchCircleDirection.CounterClockwise;

  /// <summary>Distance of the camera from the world Y axis, in meters.</summary>
  private const float Radius = 20f;

  /// <summary>Height of the camera above the world origin, in meters.</summary>
  private const float Height = 1.5f;

  /// <summary>Time of one full revolution, in seconds.</summary>
  private const float RevolutionSeconds = 40f;

  /// <summary>Number of evenly spaced waypoints on the circle (the closing waypoint not counted).</summary>
  private const int WaypointCount = 120;

  /// <summary>Point the camera looks at.</summary>
  private static readonly Vector3 Focus = new(0f, 1f, 0f);

  /// <summary>
  /// Builds the animation, circling in <see cref="Direction"/>.
  /// </summary>
  /// <returns>A new looping animation.</returns>
  public static MchAnimation Build() => Build(Direction);

  /// <summary>
  /// Builds the animation, circling in the given direction. Both directions start at the same point (+X side).
  /// </summary>
  /// <param name="direction">Direction of travel, seen from above.</param>
  /// <returns>A new looping animation.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The direction is unknown.</exception>
  public static MchAnimation Build(EnMchCircleDirection direction)
  {
    // Angle grows from +X towards +Z: clockwise seen from above. Counter-clockwise runs it backwards.
    float sign = direction switch
    {
      EnMchCircleDirection.Clockwise => 1f,
      EnMchCircleDirection.CounterClockwise => -1f,
      _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Unknown circle direction."),
    };

    var waypoints = new MchWaypoint[WaypointCount + 1];
    for (int i = 0; i <= WaypointCount; i++)
    {
      // The closing waypoint reuses the first angle exactly, so the loop seam has no position error.
      float angle = sign * MathUtil.TwoPi * (i % WaypointCount) / WaypointCount;
      var position = new Vector3(Radius * MathF.Cos(angle), Height, Radius * MathF.Sin(angle));
      float time = RevolutionSeconds * i / WaypointCount;
      waypoints[i] = MchWaypoint.FromLookAt(time, position, Focus);
    }

    var camera = new MchTrack("Camera", MchTarget.MainCamera, waypoints, EnMchInterpolation.Linear);
    // Default pre-roll: the first pose is held once before the circling starts, so a recording starts on a still frame.
    // Post-roll is not used by looping animations.
    return new MchAnimation(
      "Room circle loop", [camera], preRollSeconds: MchAnimation.DefaultPreRollSeconds, postRollSeconds: 0f, loop: true);
  }
}
