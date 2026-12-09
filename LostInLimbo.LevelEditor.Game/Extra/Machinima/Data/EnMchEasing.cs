namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// Easing of one track segment: how local segment time is remapped before interpolation.
/// Set on the waypoint the segment leaves (see <see cref="MchWaypoint.Easing"/>).
/// </summary>
/// <remarks>
/// Anything but <see cref="Linear"/> changes the speed inside the segment, so speed is no longer continuous across
/// the segment's waypoints; for example <see cref="EaseInOut"/> comes to a stop at both ends.
/// </remarks>
public enum EnMchEasing
{
  /// <summary>Constant pace through the segment.</summary>
  Linear = 0,

  /// <summary>Starts slow, speeds up (cubic).</summary>
  EaseIn,

  /// <summary>Starts fast, slows down (cubic).</summary>
  EaseOut,

  /// <summary>Starts slow, speeds up, slows down again (cubic).</summary>
  EaseInOut,
}
