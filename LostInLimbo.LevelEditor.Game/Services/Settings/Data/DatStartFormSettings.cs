namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// State of the "Map" part of the Configuration form: what the map starts with. An empty text leaves the choice to the library.
/// </summary>
/// <remarks>
/// Texts are kept as typed, also when they can't be used. <see cref="LevelGen.StartForm"/> reads them.
/// </remarks>
public sealed record DatStartFormSettings
{
  #region Defaults

  /// <summary>Default instance (everything left to the library).</summary>
  public static DatStartFormSettings Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>Name of the map builder; empty for the first one of the theme catalog.</summary>
  public string Builder { get; init; } = string.Empty;

  /// <summary>Size in cells as typed, for example <c>4 x 7 x 3</c>.</summary>
  public string Size { get; init; } = string.Empty;

  /// <summary>Key of the theme.</summary>
  public string Theme { get; init; } = string.Empty;

  /// <summary>Key of the subtheme.</summary>
  public string Subtheme { get; init; } = string.Empty;

  /// <summary>Key of the zone.</summary>
  public string Zone { get; init; } = string.Empty;

  /// <summary>Tags as typed, separated by commas, for example <c>m.washing, m.grand</c>.</summary>
  public string Tags { get; init; } = string.Empty;

  /// <summary>Whether the level graph decides about the map.</summary>
  public EnStartGraph Graph { get; init; } = EnStartGraph.Automatic;

  #endregion
}
