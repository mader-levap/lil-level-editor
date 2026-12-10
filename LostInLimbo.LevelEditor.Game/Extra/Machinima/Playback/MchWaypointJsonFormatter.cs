using System;
using System.Globalization;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Playback;

/// <summary>
/// Turns a pose into a ready-to-paste JSON waypoint line for a machinima file (see
/// <c>Storage.MchAnimationSerializer</c>), for authoring animations by flying the editor camera and logging its pose.
/// </summary>
public static class MchWaypointJsonFormatter
{
  /// <summary>Format of the numbers: at most two decimals.</summary>
  private const string NumberFormat = "0.##";

  /// <summary>
  /// Formats a pose as a JSON waypoint with time 0 (fix the time when pasting), rotation as yaw, pitch and roll.
  /// </summary>
  /// <param name="position">World position.</param>
  /// <param name="rotation">World rotation.</param>
  /// <returns>One line of JSON ending with a comma, culture-independent.</returns>
  public static string Format(Vector3 position, Quaternion rotation)
  {
    // Stride's YawPitchRoll gives X = yaw, Y = pitch, Z = roll in radians, matching RotationYawPitchRoll.
    Vector3 angles = Quaternion.Normalize(rotation).YawPitchRoll;
    return string.Create(
      CultureInfo.InvariantCulture,
      $"{{\"time\":0,\"position\":[{F(position.X)},{F(position.Y)},{F(position.Z)}],"
      + $"\"yawPitchRoll\":[{F(MathUtil.RadiansToDegrees(angles.X))},{F(MathUtil.RadiansToDegrees(angles.Y))},{F(MathUtil.RadiansToDegrees(angles.Z))}]}},");
  }

  /// <summary>Formats a number with at most two decimals.</summary>
  /// <param name="value">Value.</param>
  /// <returns>For example <c>12.35</c> or <c>45</c>.</returns>
  private static string F(float value)
  {
    // Avoid "-0" for tiny negative values.
    float rounded = MathF.Round(value, 2);
    if (rounded == 0f) rounded = 0f;
    return rounded.ToString(NumberFormat, CultureInfo.InvariantCulture);
  }
}
