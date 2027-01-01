using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Settings.Data;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Editor;

/// <summary>
/// Converts the basic UI state (open overlay, view toggles) to and from its settings section. Engine-free.
/// </summary>
public static class UiStateSettings
{
  /// <summary>
  /// Captures the UI state for saving.
  /// </summary>
  /// <param name="openOverlay">Overlay currently open.</param>
  /// <param name="debugOverlayVisible">Whether the debug overlay toggle is on.</param>
  /// <param name="debugOverlayParts">Parts of the debug overlay checked in the overlay parts dropdown.</param>
  /// <param name="realizers">Names of the picked realizers, by the id of their theme catalog.</param>
  /// <param name="renderingEffects">Effects checked in the rendering effects dropdown.</param>
  /// <param name="sceneLighting">Current scene lighting.</param>
  /// <param name="heightLimit">Height above which the level is hidden; null for none.</param>
  /// <param name="wear">How damaged the level is shown.</param>
  /// <returns>Settings section.</returns>
  /// <exception cref="ArgumentNullException">
  /// <paramref name="debugOverlayParts"/>, <paramref name="realizers"/>, <paramref name="renderingEffects"/> or <paramref name="wear"/> is null.
  /// </exception>
  public static DatUiSettings Capture(EnOverlay openOverlay, bool debugOverlayVisible, DebugOverlayParts debugOverlayParts,
                                      IReadOnlyDictionary<string, string> realizers, RenderingEffects renderingEffects, EnSceneLighting sceneLighting,
                                      int? heightLimit, LevelWear wear)
  {
    ArgumentNullException.ThrowIfNull(debugOverlayParts);
    ArgumentNullException.ThrowIfNull(realizers);
    ArgumentNullException.ThrowIfNull(renderingEffects);
    ArgumentNullException.ThrowIfNull(wear);
    return new DatUiSettings
    {
      OpenOverlay = openOverlay.ToString(),
      DebugOverlayVisible = debugOverlayVisible,
      DebugOverlayChunkBorders = debugOverlayParts.ChunkBorders,
      DebugOverlayAreas = debugOverlayParts.Areas,
      DebugOverlayReservations = debugOverlayParts.Reservations,
      DebugOverlayCollisions = debugOverlayParts.Collisions,
      DebugOverlayPois = debugOverlayParts.Pois,
      Realizers = realizers,
      ScreenSpaceAmbientOcclusion = renderingEffects.ScreenSpaceAmbientOcclusion,
      LensFlare = renderingEffects.LensFlare,
      SkyLightProbe = renderingEffects.SkyLightProbe,
      SceneLighting = sceneLighting.ToString(),
      HeightLimit = heightLimit,
      Wear = new DatWearSettings
      {
        FromLevel = wear.IsFromLevel,
        Wear = wear.Wear,
        Corruption = wear.Corruption,
        CorruptionSet = wear.CorruptionSet,
        DebugUv = wear.DebugUv.ToString(),
        Unevenness = wear.Unevenness,
        WallPatternScale = wear.WallPatternScale,
        ModelPatternScale = wear.ModelPatternScale,
      },
    };
  }

  /// <summary>
  /// Reads the overlay to open from saved settings.
  /// </summary>
  /// <param name="settings">Settings section.</param>
  /// <returns>The saved overlay; <see cref="EnOverlay.None"/> when the name is missing or not a known overlay.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public static EnOverlay RestoreOverlay(DatUiSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    return ParseName(settings.OpenOverlay, EnOverlay.None);
  }

  /// <summary>
  /// Reads the debug overlay parts from saved settings.
  /// </summary>
  /// <param name="settings">Settings section.</param>
  /// <returns>The saved parts (a part missing from the file is as in <see cref="DebugOverlayParts.Default"/>).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public static DebugOverlayParts RestoreDebugOverlayParts(DatUiSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    return new DebugOverlayParts
    {
      ChunkBorders = settings.DebugOverlayChunkBorders,
      Areas = settings.DebugOverlayAreas,
      Reservations = settings.DebugOverlayReservations,
      Collisions = settings.DebugOverlayCollisions,
      Pois = settings.DebugOverlayPois,
    };
  }

  /// <summary>
  /// Reads the rendering effects from saved settings.
  /// </summary>
  /// <param name="settings">Settings section.</param>
  /// <returns>The saved effects (an effect missing from the file is on). Shadows of near lamps first isn't saved, so it is always on.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public static RenderingEffects RestoreRenderingEffects(DatUiSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    return new RenderingEffects
    {
      ScreenSpaceAmbientOcclusion = settings.ScreenSpaceAmbientOcclusion,
      LensFlare = settings.LensFlare,
      SkyLightProbe = settings.SkyLightProbe,
    };
  }

  /// <summary>
  /// Reads the scene lighting from saved settings.
  /// </summary>
  /// <param name="settings">Settings section.</param>
  /// <returns>The saved scene lighting; daylight when the name is missing or not a known one.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public static EnSceneLighting RestoreSceneLighting(DatUiSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    return ParseName(settings.SceneLighting, EnSceneLighting.Daylight);
  }

  /// <summary>
  /// Reads from saved settings how damaged the level is to be shown.
  /// </summary>
  /// <param name="settings">Settings section.</param>
  /// <returns>
  /// The saved values, always usable: a number out of its range is brought into it, and an unknown look of corruption is replaced by the
  /// default one, and an unknown test picture by none. <see cref="LevelWear.Default"/> when nothing is saved.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public static LevelWear RestoreWear(DatUiSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    DatWearSettings saved = settings.Wear ?? DatWearSettings.Default;
    string set = WearSets.FindCorruption(saved.CorruptionSet?.Trim())?.Name ?? LevelWear.Default.CorruptionSet;
    return new LevelWear(Share(saved.Wear), Share(saved.Corruption), set)
    {
      IsFromLevel = saved.FromLevel,
      DebugUv = ParseName(saved.DebugUv, EnDebugUv.None),
      Unevenness = Share(saved.Unevenness),
      WallPatternScale = Scale(saved.WallPatternScale),
      ModelPatternScale = Scale(saved.ModelPatternScale),
    };

    static float Share(float value) => Math.Clamp(value, 0.0f, 1.0f);
    static float Scale(float value) => Math.Clamp(value, LevelWear.MinPatternScale, LevelWear.MaxPatternScale);
  }

  /// <summary>
  /// Finds the member of an enumeration with a saved name, ignoring case and surrounding spaces.
  /// </summary>
  /// <typeparam name="T">Enumeration.</typeparam>
  /// <param name="name">Saved name.</param>
  /// <param name="fallback">Value for a missing or unknown name.</param>
  /// <returns>The member, or <paramref name="fallback"/>.</returns>
  private static T ParseName<T>(string? name, T fallback) where T : struct, Enum
  {
    // Match member names only (Enum.TryParse would also accept numbers and comma lists).
    foreach (T value in Enum.GetValues<T>())
    {
      if (string.Equals(value.ToString(), name?.Trim(), StringComparison.OrdinalIgnoreCase)) return value;
    }
    return fallback;
  }
}
