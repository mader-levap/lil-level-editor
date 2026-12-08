namespace LostInLimbo.LevelEditor.Services.Options.Data;

/// <summary>
/// All user options, one section per Options panel tab. Saved as a section of the editor settings file.
/// </summary>
/// <remarks>
/// Init properties with defaults (not a positional record), so a section missing from the settings file keeps its
/// default.
/// </remarks>
public sealed record DatOptions
{
  /// <summary>Default options.</summary>
  public static DatOptions Default { get; } = new();

  /// <summary>Controls options.</summary>
  public DatControlsOptions Controls { get; init; } = DatControlsOptions.Default;

  /// <summary>Graphics options.</summary>
  public DatGraphicsOptions Graphics { get; init; } = DatGraphicsOptions.Default;

  /// <summary>
  /// Returns a copy with every section sanitized (values in range); a missing (null) section,
  /// as a later deserialization could produce, is replaced with its default.
  /// </summary>
  /// <returns>Valid options.</returns>
  public DatOptions Sanitized() => this with
  {
    Controls = (Controls ?? DatControlsOptions.Default).Sanitized(),
    Graphics = (Graphics ?? DatGraphicsOptions.Default).Sanitized(),
  };
}
