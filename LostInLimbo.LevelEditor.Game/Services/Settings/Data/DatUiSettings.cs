namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Basic UI state kept between editor sessions: the open overlay and the view toolbar toggles.
/// </summary>
/// <remarks>
/// Add a field per new view toggle; a field missing from the file keeps its default.
/// </remarks>
public sealed record DatUiSettings
{
  /// <summary>Name of the "no overlay" value.</summary>
  public const string NoOverlay = "None";

  #region Defaults

  /// <summary>Default instance: no overlay open, debug overlay off with every part of it checked, advanced realizer on.</summary>
  public static DatUiSettings Default { get; } = new();

  #endregion

  #region Fields

  /// <summary>
  /// Overlay open on exit, by member name of the UI's overlay enumeration (kept as text so this
  /// data does not depend on UI types). An unknown or missing name restores as no overlay.
  /// </summary>
  public string? OpenOverlay { get; init; } = NoOverlay;

  /// <summary>Whether the view toolbar's debug overlay toggle was on.</summary>
  public bool DebugOverlayVisible { get; init; }

  /// <summary>Whether the debug overlay's chunk borders were checked in the overlay parts dropdown.</summary>
  public bool DebugOverlayChunkBorders { get; init; } = true;

  /// <summary>Whether the debug overlay's areas (wireframes and labels) were checked in the overlay parts dropdown.</summary>
  public bool DebugOverlayAreas { get; init; } = true;

  /// <summary>Whether the debug overlay's reservation boxes were checked in the overlay parts dropdown.</summary>
  public bool DebugOverlayReservations { get; init; } = true;

  /// <summary>Whether the view toolbar's realizer toggle was on (advanced placeholder; off is the old one).</summary>
  public bool AdvancedRealizer { get; init; } = true;

  #endregion
}
