using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Basic UI state kept between editor sessions: the open overlay and the view toolbar choices.
/// </summary>
/// <remarks>
/// Add a field per new view toggle; a field missing from the file keeps its default.
/// </remarks>
public sealed record DatUiSettings
{
  /// <summary>Name of the "no overlay" value.</summary>
  public const string NoOverlay = "None";

  #region Defaults

  /// <summary>
  /// Default instance: no overlay open, debug overlay off with every part of it checked but the collision boxes, default realizers, rendering
  /// effects on, daylight, nothing hidden above a height, every level as damaged as it is.
  /// </summary>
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

  /// <summary>Whether the debug overlay's collision boxes were checked in the overlay parts dropdown.</summary>
  public bool DebugOverlayCollisions { get; init; }

  /// <summary>Whether the debug overlay's points of interest were checked in the overlay parts dropdown.</summary>
  public bool DebugOverlayPois { get; init; } = true;

  /// <summary>
  /// Names of the realizers picked in the view toolbar, by the id of the theme catalog whose levels they draw. A catalog that isn't
  /// there, or whose realizer can't draw it (any more), has its default realizer. Null for none.
  /// </summary>
  public IReadOnlyDictionary<string, string>? Realizers { get; init; }

  /// <summary>Whether screen-space ambient occlusion was checked in the rendering effects dropdown.</summary>
  public bool ScreenSpaceAmbientOcclusion { get; init; } = true;

  /// <summary>Whether the lens flare was checked in the rendering effects dropdown.</summary>
  public bool LensFlare { get; init; } = true;

  /// <summary>Whether the sky's light comes into rooms through windows and doors only.</summary>
  public bool SkyLightProbe { get; init; } = true;

  /// <summary>
  /// Name of the scene lighting selected in the view toolbar, kept as text like <see cref="OpenOverlay"/>. Null, or a name that no
  /// scene lighting has (any more), restores as daylight.
  /// </summary>
  public string? SceneLighting { get; init; }

  /// <summary>
  /// Height above which the level is hidden, a Z cell coordinate. Null, or missing, hides nothing. Any number is fine: one that a level
  /// doesn't have is fitted to it.
  /// </summary>
  public int? HeightLimit { get; init; }

  /// <summary>How damaged the level was shown. Null, or missing, restores as the default.</summary>
  public DatWearSettings? Wear { get; init; } = DatWearSettings.Default;

  #endregion
}
