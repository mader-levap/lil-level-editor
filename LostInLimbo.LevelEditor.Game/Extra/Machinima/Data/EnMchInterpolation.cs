namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// How a track interpolates position and rotation between its waypoints.
/// </summary>
public enum EnMchInterpolation
{
  /// <summary>Straight lines between positions (lerp) and slerp between rotations. Visible corners at waypoints.</summary>
  Linear = 0,

  /// <summary>
  /// Smooth curve through all positions (cubic Hermite with Catmull-Rom tangents, time used as knots) and
  /// squad between rotations. Speed and turning stay continuous across waypoints.
  /// </summary>
  Smooth,
}
