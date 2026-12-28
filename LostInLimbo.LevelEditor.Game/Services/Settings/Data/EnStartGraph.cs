namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Whether the level graph decides about the map, as picked in the "Map" part of the Configuration form.
/// </summary>
public enum EnStartGraph
{
  /// <summary>Left to the library: it does, except for a single room.</summary>
  Automatic,

  /// <summary>It does.</summary>
  Yes,

  /// <summary>It doesn't: the map ignores it.</summary>
  No,
}
