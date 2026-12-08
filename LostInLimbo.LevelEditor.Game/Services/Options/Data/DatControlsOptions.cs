using System;

namespace LostInLimbo.LevelEditor.Services.Options.Data;

/// <summary>
/// Controls options (Options panel, Controls tab).
/// </summary>
/// <param name="MouseSensitivityX">Multiplier of the camera's horizontal mouse-look speed; 1 is the base speed.</param>
/// <param name="MouseSensitivityY">Multiplier of the camera's vertical mouse-look speed; 1 is the base speed.</param>
public sealed record DatControlsOptions(float MouseSensitivityX, float MouseSensitivityY)
{
  /// <summary>Lowest allowed mouse sensitivity.</summary>
  public const float MinMouseSensitivity = 0.25f;

  /// <summary>Highest allowed mouse sensitivity.</summary>
  public const float MaxMouseSensitivity = 2f;

  /// <summary>Step of the mouse sensitivity sliders.</summary>
  public const float MouseSensitivityStep = 0.05f;

  /// <summary>Default mouse sensitivity: the camera's base speed.</summary>
  public const float DefaultMouseSensitivity = 1f;

  /// <summary>Default controls options.</summary>
  public static DatControlsOptions Default { get; } = new(DefaultMouseSensitivity, DefaultMouseSensitivity);

  /// <summary>
  /// Returns a copy with every value in its allowed range. Non-finite values (NaN, infinity) are
  /// replaced with the default, others are clamped.
  /// </summary>
  /// <returns>Valid options.</returns>
  public DatControlsOptions Sanitized() => new(
    SanitizeMouseSensitivity(MouseSensitivityX),
    SanitizeMouseSensitivity(MouseSensitivityY));

  /// <summary>
  /// Brings one mouse sensitivity value into range.
  /// </summary>
  /// <param name="value">Value to check.</param>
  /// <returns>Clamped value, or the default when <paramref name="value"/> is not finite.</returns>
  private static float SanitizeMouseSensitivity(float value)
  {
    if (!float.IsFinite(value)) return DefaultMouseSensitivity;
    return Math.Clamp(value, MinMouseSensitivity, MaxMouseSensitivity);
  }
}
