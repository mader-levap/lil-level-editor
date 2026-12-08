namespace LostInLimbo.LevelEditor.Services.Options.Data;

/// <summary>
/// Graphics options (Options panel, Graphics tab). No options yet; placeholder for future ones.
/// </summary>
public sealed record DatGraphicsOptions
{
  /// <summary>Default graphics options.</summary>
  public static DatGraphicsOptions Default { get; } = new();

  /// <summary>
  /// Returns a copy with every value in its allowed range.
  /// </summary>
  /// <returns>Valid options.</returns>
  public DatGraphicsOptions Sanitized() => this; // nothing to check yet
}
