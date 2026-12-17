using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Root of the editor settings file: one section per editor area.
/// </summary>
/// <remarks>
/// New areas are added as new sections; a section missing from the file keeps its defaults.
/// </remarks>
public sealed record DatEditorSettings
{
  /// <summary>Settings file format version written by this editor.</summary>
  public const int CurrentVersion = 1;

  #region Defaults

  /// <summary>Default instance (used when no file exists or it cannot be read).</summary>
  public static DatEditorSettings Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Format version of the file. Increment when the format changes incompatibly, so older
  /// files can be detected.
  /// </summary>
  public int SettingsVersion { get; init; } = CurrentVersion;

  /// <summary>Level generation overlay settings.</summary>
  public DatLevelGenSettings LevelGen { get; init; } = DatLevelGenSettings.Default;

  /// <summary>Basic UI state (open overlay, view toggles).</summary>
  public DatUiSettings Ui { get; init; } = DatUiSettings.Default;

  /// <summary>
  /// User options (Options panel: mouse sensitivity, ...). Read leniently: missing, null or out-of-range values are
  /// corrected to valid ones instead of rejecting the file (see <see cref="EditorSettingsSerializer"/>).
  /// </summary>
  public DatOptions Options { get; init; } = DatOptions.Default;

  /// <summary>Where the framed editor window was (restored at startup). Read leniently, like <see cref="Options"/>.</summary>
  public DatWindowPlacement Window { get; init; } = DatWindowPlacement.Default;

  /// <summary>Main camera pose at quit (restored at startup). Read leniently, like <see cref="Window"/>.</summary>
  public DatCameraPose Camera { get; init; } = DatCameraPose.Default;

  /// <summary>Machinima state (selected animation). Read leniently, like <see cref="Window"/>.</summary>
  public DatMachinimaSettings Machinima { get; init; } = DatMachinimaSettings.Default;

  /// <summary>Maps panel state (tab, directory). Read leniently, like <see cref="Window"/>.</summary>
  public DatMapsSettings Maps { get; init; } = DatMapsSettings.Default;

  #endregion
}
