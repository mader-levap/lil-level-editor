namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Maps;

/// <summary>
/// Tab of the Maps panel. Values are the tab order; names are saved in the settings.
/// </summary>
public enum EnMapsTab
{
  /// <summary>Reads a map file in place of the current map.</summary>
  Import = 0,

  /// <summary>Writes the current map to a file.</summary>
  Export = 1,
}
