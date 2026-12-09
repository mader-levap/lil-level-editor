using System;
using System.Globalization;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Playback;

/// <summary>
/// Turns a pose into a ready-to-paste C# waypoint line (see <c>Data.MchWaypoint.FromYawPitchRoll</c>), for authoring
/// animations by flying the editor camera and logging its pose.
/// </summary>
public static class MchWaypointCodeFormatter
{
  /// <summary>
  /// Formats a pose as a C# <c>MchWaypoint.FromYawPitchRoll</c> call with time 0 (fix the time when pasting).
  /// </summary>
  /// <param name="position">World position.</param>
  /// <param name="rotation">World rotation.</param>
  /// <returns>One line of C# ending with a comma, culture-independent.</returns>
  public static string Format(Vector3 position, Quaternion rotation)
  {
    // Stride's YawPitchRoll gives X = yaw, Y = pitch, Z = roll in radians, matching RotationYawPitchRoll.
    Vector3 angles = Quaternion.Normalize(rotation).YawPitchRoll;
    return string.Create(
      CultureInfo.InvariantCulture,
      $"MchWaypoint.FromYawPitchRoll(0f, new Vector3({F(position.X)}, {F(position.Y)}, {F(position.Z)}), "
      + $"{F(MathUtil.RadiansToDegrees(angles.X))}, {F(MathUtil.RadiansToDegrees(angles.Y))}, {F(MathUtil.RadiansToDegrees(angles.Z))}),");
  }

  /// <summary>Formats a float as a C# float literal with two decimals.</summary>
  /// <param name="value">Value.</param>
  /// <returns>For example <c>12.35f</c>.</returns>
  private static string F(float value)
  {
    // Avoid "-0.00f" for tiny negative values.
    float rounded = MathF.Round(value, 2);
    if (rounded == 0f) rounded = 0f;
    return rounded.ToString("0.00", CultureInfo.InvariantCulture) + "f";
  }
}
