using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Editor;

/// <summary>
/// Headless tests for <see cref="UiStateSettings"/>.
/// </summary>
public sealed class UiStateSettingsTests
{
  /// <summary>Name of the first realizer, so the default.</summary>
  private const string FirstRealizer = "First realizer";

  /// <summary>Name of the second realizer.</summary>
  private const string SecondRealizer = "Second realizer";

  /// <summary>
  /// Every overlay and both states of the debug overlay toggle survive capture and restore.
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
    DatUiSettings settings = UiStateSettings.Capture(overlay, debugOverlayVisible, DebugOverlayParts.All, FirstRealizer,
                                                     RenderingEffects.Default, EnSceneLighting.Daylight);
    EnOverlay restored = UiStateSettings.RestoreOverlay(settings);

    // Assert: Same overlay; the toggle kept; the overlay stored by name.
    Assert.Equal(overlay, restored);
    Assert.Equal(debugOverlayVisible, settings.DebugOverlayVisible);
    Assert.Equal(overlay.ToString(), settings.OpenOverlay);
  }

  /// <summary>
  /// Every combination of debug overlay parts survives capture and restore.
  /// </summary>
  /// <param name="chunkBorders">Chunk borders part.</param>
  /// <param name="areas">Areas part.</param>
  /// <param name="reservations">Reservations part.</param>
  /// <param name="pois">Points of interest part.</param>
  [Theory]
  [InlineData(true, true, true, true)]
  [InlineData(false, true, true, true)]
  [InlineData(true, false, true, true)]
  [InlineData(true, true, false, true)]
  [InlineData(true, true, true, false)]
  [InlineData(false, false, false, false)]
  public void CaptureThenRestore_KeepsDebugOverlayParts(bool chunkBorders, bool areas, bool reservations, bool pois)
  {
    // Arrange: Parts to save.
    var parts = new DebugOverlayParts { ChunkBorders = chunkBorders, Areas = areas, Reservations = reservations, Pois = pois };

    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, parts, FirstRealizer,
                                                     RenderingEffects.Default, EnSceneLighting.Daylight);
    DebugOverlayParts restored = UiStateSettings.RestoreDebugOverlayParts(settings);

    // Assert: Same parts.
    Assert.Equal(parts, restored);
  }

  /// <summary>
  /// The selected realizer survives capture and restore, whether it is the default or not.
  /// </summary>
  /// <param name="realizer">Name of the realizer.</param>
  [Theory]
  [InlineData(FirstRealizer)]
  [InlineData(SecondRealizer)]
  public void CaptureThenRestore_KeepsRealizer(string realizer)
  {
    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.All, realizer,
                                                     RenderingEffects.Default, EnSceneLighting.Daylight);
    string restored = UiStateSettings.RestoreRealizer(settings, [FirstRealizer, SecondRealizer]);

    // Assert: Same realizer.
    Assert.Equal(realizer, restored);
  }

  /// <summary>
  /// Realizer names are matched ignoring case and surrounding spaces (hand-edited files); the name as the realizer has it is
  /// returned.
  /// </summary>
  [Fact]
  public void RestoreRealizer_OtherCase_Matches()
  {
    // Arrange
    var settings = new DatUiSettings { Realizer = " second REALIZER " };

    // Act + Assert: The realizer's own spelling.
    Assert.Equal(SecondRealizer, UiStateSettings.RestoreRealizer(settings, [FirstRealizer, SecondRealizer]));
  }

  /// <summary>
  /// A missing name, or one that no realizer has, restores as the default realizer.
  /// </summary>
  /// <param name="name">Saved name.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("Gone")]
  public void RestoreRealizer_UnknownName_First(string? name)
  {
    // Arrange
    var settings = new DatUiSettings { Realizer = name };

    // Act + Assert: The first realizer.
    Assert.Equal(FirstRealizer, UiStateSettings.RestoreRealizer(settings, [FirstRealizer, SecondRealizer]));
  }

  /// <summary>
  /// Without any realizer there is nothing to restore.
  /// </summary>
  [Fact]
  public void RestoreRealizer_NoRealizers_Throws()
  {
    // Act + Assert: Refused.
    Assert.Throws<ArgumentException>(() => UiStateSettings.RestoreRealizer(DatUiSettings.Default, []));
  }

  /// <summary>
  /// Rendering effects survive capture and restore, on and off.
  /// </summary>
  /// <param name="occlusion">Screen-space ambient occlusion.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void CaptureThenRestore_KeepsRenderingEffects(bool occlusion)
  {
    // Arrange: Effects to save.
    var effects = new RenderingEffects { ScreenSpaceAmbientOcclusion = occlusion };

    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.All,
                                                     FirstRealizer, effects, EnSceneLighting.Daylight);
    RenderingEffects restored = UiStateSettings.RestoreRenderingEffects(settings);

    // Assert: Same effects.
    Assert.Equal(effects, restored);
  }

  /// <summary>
  /// Every scene lighting survives capture and restore, and is stored by name.
  /// </summary>
  /// <param name="lighting">Scene lighting.</param>
  [Theory]
  [InlineData(EnSceneLighting.Daylight)]
  [InlineData(EnSceneLighting.Darkbox)]
  [InlineData(EnSceneLighting.Bloodbox)]
  public void CaptureThenRestore_KeepsSceneLighting(EnSceneLighting lighting)
  {
    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.All,
                                                     FirstRealizer, RenderingEffects.Default, lighting);

    // Assert: The same one.
    Assert.Equal(lighting.ToString(), settings.SceneLighting);
    Assert.Equal(lighting, UiStateSettings.RestoreSceneLighting(settings));
  }

  /// <summary>
  /// Names of scene lightings are matched ignoring case and spaces; anything else gives daylight.
  /// </summary>
  /// <param name="name">Saved name.</param>
  /// <param name="expected">Expected scene lighting.</param>
  [Theory]
  [InlineData(" bloodbox ", EnSceneLighting.Bloodbox)]
  [InlineData("Gone", EnSceneLighting.Daylight)]
  [InlineData("2", EnSceneLighting.Daylight)]
  [InlineData(null, EnSceneLighting.Daylight)]
  public void RestoreSceneLighting_MatchesNamesOnly(string? name, EnSceneLighting expected)
  {
    // Act + Assert: As expected.
    Assert.Equal(expected, UiStateSettings.RestoreSceneLighting(new DatUiSettings { SceneLighting = name }));
  }

  /// <summary>
  /// Default settings restore every rendering effect as on.
  /// </summary>
  [Fact]
  public void RestoreRenderingEffects_Default_AllOn()
  {
    // Act + Assert: The effects' defaults, which are all on.
    Assert.Equal(RenderingEffects.Default, UiStateSettings.RestoreRenderingEffects(DatUiSettings.Default));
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
