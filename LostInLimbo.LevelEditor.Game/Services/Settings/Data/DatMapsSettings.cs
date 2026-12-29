namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// State of the Maps panel kept between editor sessions.
/// </summary>
public sealed record DatMapsSettings
{
  /// <summary>Default instance: first tab, default maps directory.</summary>
  public static DatMapsSettings Default { get; } = new();

  /// <summary>
  /// Selected tab, by member name of the UI's tab enumeration (kept as text so this data does not depend on UI types).
  /// An unknown or missing name restores as the first tab.
  /// </summary>
  public string? Tab { get; init; }

  /// <summary>Directory shown last; null for the default one. It may no longer exist.</summary>
  public string? Directory { get; init; }

  /// <summary>
  /// Full path of the map imported last, in the panel or by a tool, loaded when the editor starts; null when there was none or when it
  /// could not be loaded. It may no longer exist.
  /// </summary>
  public string? LastImportedFile { get; init; }
}
