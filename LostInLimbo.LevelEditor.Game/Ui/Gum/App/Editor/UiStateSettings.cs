using System;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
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
  /// <param name="advancedRealizer">Whether the realizer toggle is on.</param>
  /// <returns>Settings section.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="debugOverlayParts"/> is null.</exception>
  public static DatUiSettings Capture(EnOverlay openOverlay, bool debugOverlayVisible, DebugOverlayParts debugOverlayParts,
                                      bool advancedRealizer)
  {
    ArgumentNullException.ThrowIfNull(debugOverlayParts);
    return new DatUiSettings
    {
      OpenOverlay = openOverlay.ToString(),
      DebugOverlayVisible = debugOverlayVisible,
      DebugOverlayChunkBorders = debugOverlayParts.ChunkBorders,
      DebugOverlayAreas = debugOverlayParts.Areas,
      DebugOverlayReservations = debugOverlayParts.Reservations,
      AdvancedRealizer = advancedRealizer,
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
    string? name = settings.OpenOverlay?.Trim();

    // Match member names only (Enum.TryParse would also accept numbers and comma lists).
    foreach (EnOverlay overlay in Enum.GetValues<EnOverlay>())
    {
      if (string.Equals(overlay.ToString(), name, StringComparison.OrdinalIgnoreCase)) return overlay;
    }
    return EnOverlay.None;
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
    };
  }
}
