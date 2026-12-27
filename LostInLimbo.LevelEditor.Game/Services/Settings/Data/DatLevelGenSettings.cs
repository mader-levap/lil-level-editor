using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Saved state of the level generation overlay's forms.
/// </summary>
public sealed record DatLevelGenSettings
{
  #region Defaults

  /// <summary>Default instance (forms at their defaults).</summary>
  public static DatLevelGenSettings Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Id of the theme catalog picked in the Properties form (<see cref="LevelGen.Data.ThemeCatalogSource.Id"/>). Empty, or one that the
  /// editor doesn't have (any more), stands for the first catalog.
  /// </summary>
  public string Catalog { get; init; } = string.Empty;

  /// <summary>State of the Properties form (it edits exactly the library's properties).</summary>
  public PropMain Properties { get; init; } = PropMain.Default;

  /// <summary>State of the Configuration form.</summary>
  public DatConfigFormSettings Configuration { get; init; } = DatConfigFormSettings.Default;

  /// <summary>State of the Start form.</summary>
  public DatStartFormSettings Start { get; init; } = DatStartFormSettings.Default;

  #endregion
}
