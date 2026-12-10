namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Machinima state kept between editor sessions: which animation of the library is selected (F12 plays it).
/// </summary>
public sealed record DatMachinimaSettings
{
  #region Defaults

  /// <summary>Default instance: nothing selected.</summary>
  public static DatMachinimaSettings Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// File name of the selected animation in the editor's <c>Machinima</c> folder, or null. A file that no longer
  /// exists restores as no selection.
  /// </summary>
  public string? SelectedAnimation { get; init; }

  #endregion
}
