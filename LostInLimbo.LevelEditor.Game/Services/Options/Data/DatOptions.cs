using System;

namespace LostInLimbo.LevelEditor.Services.Options.Data;

/// <summary>
/// All user options, one section per Options panel tab.
/// </summary>
/// <param name="Controls">Controls options.</param>
/// <param name="Graphics">Graphics options.</param>
public sealed record DatOptions(DatControlsOptions Controls, DatGraphicsOptions Graphics)
{
  /// <summary>Default options.</summary>
  public static DatOptions Default { get; } = new(DatControlsOptions.Default, DatGraphicsOptions.Default);

  /// <summary>
  /// Returns a copy with every section sanitized (values in range); a missing (null) section,
  /// as a later deserialization could produce, is replaced with its default.
  /// </summary>
  /// <returns>Valid options.</returns>
  public DatOptions Sanitized() => new(
    (Controls ?? DatControlsOptions.Default).Sanitized(),
    (Graphics ?? DatGraphicsOptions.Default).Sanitized());
}
