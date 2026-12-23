using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Editor;

/// <summary>
/// Headless tests for <see cref="UiStateSettings"/>.
/// </summary>
public sealed class UiStateSettingsTests
{
  /// <summary>
  /// Every overlay and both states of the toggles survive capture and restore.
  /// </summary>
  /// <param name="overlay">Open overlay.</param>
  /// <param name="debugOverlayVisible">Debug overlay toggle.</param>
  /// <param name="advancedRealizer">Realizer toggle.</param>
  [Theory]
  [InlineData(EnOverlay.None, false, true)]
  [InlineData(EnOverlay.LevelGen, true, false)]
  [InlineData(EnOverlay.LevelInfo, false, false)]
  [InlineData(EnOverlay.Machinima, true, true)]
  public void CaptureThenRestore_KeepsState(EnOverlay overlay, bool debugOverlayVisible, bool advancedRealizer)
  {
    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(overlay, debugOverlayVisible, DebugOverlayParts.All, advancedRealizer);
    EnOverlay restored = UiStateSettings.RestoreOverlay(settings);

    // Assert: Same overlay; the toggles kept; the overlay stored by name.
    Assert.Equal(overlay, restored);
    Assert.Equal(debugOverlayVisible, settings.DebugOverlayVisible);
    Assert.Equal(advancedRealizer, settings.AdvancedRealizer);
    Assert.Equal(overlay.ToString(), settings.OpenOverlay);
  }

  /// <summary>
  /// Every combination of debug overlay parts survives capture and restore.
  /// </summary>
  /// <param name="chunkBorders">Chunk borders part.</param>
  /// <param name="areas">Areas part.</param>
  /// <param name="reservations">Reservations part.</param>
  [Theory]
  [InlineData(true, true, true)]
  [InlineData(false, true, true)]
  [InlineData(true, false, true)]
  [InlineData(true, true, false)]
  [InlineData(false, false, false)]
  public void CaptureThenRestore_KeepsDebugOverlayParts(bool chunkBorders, bool areas, bool reservations)
  {
    // Arrange: Parts to save.
    var parts = new DebugOverlayParts { ChunkBorders = chunkBorders, Areas = areas, Reservations = reservations };

    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, parts, advancedRealizer: true);
    DebugOverlayParts restored = UiStateSettings.RestoreDebugOverlayParts(settings);

    // Assert: Same parts.
    Assert.Equal(parts, restored);
  }

  /// <summary>
  /// Default settings (no parts saved) restore every part as shown.
  /// </summary>
  [Fact]
  public void RestoreDebugOverlayParts_Default_AllShown()
  {
    // Act: Restore from the default section.
    DebugOverlayParts restored = UiStateSettings.RestoreDebugOverlayParts(DatUiSettings.Default);

    // Assert: Every part shown.
    Assert.Equal(DebugOverlayParts.All, restored);
  }

  /// <summary>
  /// Names are matched ignoring case and surrounding spaces (hand-edited files).
  /// </summary>
  [Fact]
  public void RestoreOverlay_OtherCase_Matches()
  {
    // Act + Assert: Lower case with spaces.
    Assert.Equal(EnOverlay.LevelInfo, UiStateSettings.RestoreOverlay(new DatUiSettings { OpenOverlay = " levelinfo " }));
  }

  /// <summary>
  /// Anything that is not an overlay name restores as no overlay.
  /// </summary>
  /// <param name="name">Saved name.</param>
  [Theory]
  [InlineData("Gone")]
  [InlineData("")]
  [InlineData(null)]
  [InlineData("7")]
  [InlineData("1")]
  [InlineData("LevelGen,LevelInfo")]
  public void RestoreOverlay_NotAName_None(string? name)
  {
    // Act + Assert: No overlay.
    Assert.Equal(EnOverlay.None, UiStateSettings.RestoreOverlay(new DatUiSettings { OpenOverlay = name }));
  }
}
