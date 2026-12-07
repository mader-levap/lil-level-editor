using System;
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
  /// <returns>Settings section.</returns>
  public static DatUiSettings Capture(EnOverlay openOverlay, bool debugOverlayVisible) => new()
  {
    OpenOverlay = openOverlay.ToString(),
    DebugOverlayVisible = debugOverlayVisible,
  };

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
}
