using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.Effects;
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
  /// <param name="realizer">Name of the selected realizer.</param>
  /// <param name="renderingEffects">Effects checked in the rendering effects dropdown.</param>
  /// <param name="sceneLighting">Current scene lighting.</param>
  /// <returns>Settings section.</returns>
  /// <exception cref="ArgumentNullException">
  /// <paramref name="debugOverlayParts"/>, <paramref name="realizer"/> or <paramref name="renderingEffects"/> is null.
  /// </exception>
  public static DatUiSettings Capture(EnOverlay openOverlay, bool debugOverlayVisible, DebugOverlayParts debugOverlayParts,
                                      string realizer, RenderingEffects renderingEffects, EnSceneLighting sceneLighting)
  {
    ArgumentNullException.ThrowIfNull(debugOverlayParts);
    ArgumentNullException.ThrowIfNull(realizer);
    ArgumentNullException.ThrowIfNull(renderingEffects);
    return new DatUiSettings
    {
      OpenOverlay = openOverlay.ToString(),
      DebugOverlayVisible = debugOverlayVisible,
      DebugOverlayChunkBorders = debugOverlayParts.ChunkBorders,
      DebugOverlayAreas = debugOverlayParts.Areas,
      DebugOverlayReservations = debugOverlayParts.Reservations,
      DebugOverlayPois = debugOverlayParts.Pois,
      Realizer = realizer,
      ScreenSpaceAmbientOcclusion = renderingEffects.ScreenSpaceAmbientOcclusion,
      SceneLighting = sceneLighting.ToString(),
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
  /// <returns>The saved parts (a part missing from the file is shown).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public static DebugOverlayParts RestoreDebugOverlayParts(DatUiSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    return new DebugOverlayParts
    {
      ChunkBorders = settings.DebugOverlayChunkBorders,
      Areas = settings.DebugOverlayAreas,
      Reservations = settings.DebugOverlayReservations,
      Pois = settings.DebugOverlayPois,
    };
  }

  /// <summary>
  /// Reads the realizer to use from saved settings.
  /// </summary>
  /// <param name="settings">Settings section.</param>
  /// <param name="realizerNames">Names of the realizers to choose from; the first one is the default.</param>
  /// <returns>The name of the saved realizer; the default when the saved name is missing or not in the list.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="realizerNames"/> is empty.</exception>
  public static string RestoreRealizer(DatUiSettings settings, IReadOnlyList<string> realizerNames)
  {
    ArgumentNullException.ThrowIfNull(settings);
    ArgumentNullException.ThrowIfNull(realizerNames);
    if (realizerNames.Count == 0) throw new ArgumentException("At least one realizer is needed.", nameof(realizerNames));

    string? saved = settings.Realizer?.Trim();
    foreach (string name in realizerNames)
    {
      if (string.Equals(name, saved, StringComparison.OrdinalIgnoreCase)) return name;
    }
    return realizerNames[0];
  }

  /// <summary>
  /// Reads the rendering effects from saved settings.
  /// </summary>
  /// <param name="settings">Settings section.</param>
  /// <returns>The saved effects (an effect missing from the file is on).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public static RenderingEffects RestoreRenderingEffects(DatUiSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    return new RenderingEffects { ScreenSpaceAmbientOcclusion = settings.ScreenSpaceAmbientOcclusion };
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
