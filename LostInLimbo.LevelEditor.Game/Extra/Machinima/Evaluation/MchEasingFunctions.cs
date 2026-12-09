using System;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;

/// <summary>
/// Easing curves for track segments (see <see cref="EnMchEasing"/>).
/// </summary>
public static class MchEasingFunctions
{
  /// <summary>
  /// Remaps local segment time.
  /// </summary>
  /// <param name="easing">Easing curve.</param>
  /// <param name="t">Local segment time; clamped to [0, 1].</param>
  /// <returns>Eased time in [0, 1]; 0 maps to 0 and 1 maps to 1 for every curve.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The easing is unknown.</exception>
  public static float Apply(EnMchEasing easing, float t)
  {
    t = Math.Clamp(t, 0f, 1f);
    return easing switch
    {
      EnMchEasing.Linear => t,
      EnMchEasing.EaseIn => t * t * t,
      EnMchEasing.EaseOut => 1f - Cube(1f - t),
      // Two cubic halves meeting at (0.5, 0.5).
      EnMchEasing.EaseInOut => t < 0.5f ? 4f * t * t * t : 1f - Cube(2f - 2f * t) / 2f,
      _ => throw new ArgumentOutOfRangeException(nameof(easing), easing, "Unknown easing."),
    };
  }

  /// <summary>Raises a value to the third power.</summary>
  /// <param name="value">Value.</param>
  /// <returns>value³.</returns>
  private static float Cube(float value) => value * value * value;
}
