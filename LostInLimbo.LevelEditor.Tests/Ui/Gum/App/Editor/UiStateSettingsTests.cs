using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Editor;

/// <summary>
/// Headless tests for <see cref="UiStateSettings"/>.
/// </summary>
public sealed class UiStateSettingsTests
{
  /// <summary>
  /// Every overlay and both toggle states survive capture and restore.
  /// </summary>
  /// <param name="overlay">Open overlay.</param>
  /// <param name="debugOverlayVisible">Debug overlay toggle.</param>
  [Theory]
  [InlineData(EnOverlay.None, false)]
  [InlineData(EnOverlay.LevelGen, true)]
  [InlineData(EnOverlay.LevelInfo, false)]
  [InlineData(EnOverlay.Machinima, true)]
  public void CaptureThenRestore_KeepsState(EnOverlay overlay, bool debugOverlayVisible)
  {
    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(overlay, debugOverlayVisible);
    EnOverlay restored = UiStateSettings.RestoreOverlay(settings);

    // Assert: Same overlay; the toggle kept; the overlay stored by name.
    Assert.Equal(overlay, restored);
    Assert.Equal(debugOverlayVisible, settings.DebugOverlayVisible);
    Assert.Equal(overlay.ToString(), settings.OpenOverlay);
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
