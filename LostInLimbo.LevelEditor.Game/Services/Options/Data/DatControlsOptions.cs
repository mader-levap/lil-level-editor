using System;

namespace LostInLimbo.LevelEditor.Services.Options.Data;

/// <summary>
/// Controls options (Options panel, Controls tab).
/// </summary>
/// <remarks>
/// Init properties with defaults (not a positional record), so a member missing from the settings file keeps its
/// default; a positional record would receive 0 for it.
/// </remarks>
public sealed record DatControlsOptions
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
  public static DatControlsOptions Default { get; } = new();

  /// <summary>Multiplier of the camera's horizontal mouse-look speed; 1 is the base speed.</summary>
  public float MouseSensitivityX { get; init; } = DefaultMouseSensitivity;

  /// <summary>Multiplier of the camera's vertical mouse-look speed; 1 is the base speed.</summary>
  public float MouseSensitivityY { get; init; } = DefaultMouseSensitivity;

  /// <summary>
  /// Returns a copy with every value in its allowed range. Non-finite values (NaN, infinity) are
  /// replaced with the default, others are clamped.
  /// </summary>
  /// <returns>Valid options.</returns>
  public DatControlsOptions Sanitized() => this with
  {
    MouseSensitivityX = SanitizeMouseSensitivity(MouseSensitivityX),
    MouseSensitivityY = SanitizeMouseSensitivity(MouseSensitivityY),
  };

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
