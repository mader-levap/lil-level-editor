using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Settings;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Editor;

/// <summary>
/// Headless tests for <see cref="UiStateSettings"/>.
/// </summary>
public sealed class UiStateSettingsTests
{
  /// <summary>Picked realizers by catalog id.</summary>
  private static readonly IReadOnlyDictionary<string, string> Realizers = new Dictionary<string, string> { ["placeholder"] = "Some realizer" };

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
    DatUiSettings settings = UiStateSettings.Capture(overlay, debugOverlayVisible, DebugOverlayParts.Default, Realizers,
                                                     RenderingEffects.Default, EnSceneLighting.Daylight, heightLimit: null, LevelWear.Default);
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
  /// <param name="collisions">Collision boxes part.</param>
  /// <param name="pois">Points of interest part.</param>
  [Theory]
  [InlineData(true, true, true, true, true)]
  [InlineData(false, true, true, true, true)]
  [InlineData(true, false, true, true, true)]
  [InlineData(true, true, false, true, true)]
  [InlineData(true, true, true, false, true)]
  [InlineData(true, true, true, true, false)]
  [InlineData(false, false, false, false, false)]
  public void CaptureThenRestore_KeepsDebugOverlayParts(bool chunkBorders, bool areas, bool reservations, bool collisions, bool pois)
  {
    // Arrange: Parts to save.
    var parts = new DebugOverlayParts
    {
      ChunkBorders = chunkBorders, Areas = areas, Reservations = reservations, Collisions = collisions, Pois = pois,
    };

    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, parts, Realizers,
                                                     RenderingEffects.Default, EnSceneLighting.Daylight, heightLimit: null, LevelWear.Default);
    DebugOverlayParts restored = UiStateSettings.RestoreDebugOverlayParts(settings);

    // Assert: Same parts.
    Assert.Equal(parts, restored);
  }

  /// <summary>
  /// The picked realizers are saved as they are.
  /// </summary>
  [Fact]
  public void Capture_KeepsRealizers() =>
    Assert.Same(Realizers, UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.Default, Realizers,
                                                   RenderingEffects.Default, EnSceneLighting.Daylight, heightLimit: null, LevelWear.Default).Realizers);

  /// <summary>
  /// The height limit is saved as it is; by default there is none.
  /// </summary>
  /// <param name="limit">Limit.</param>
  [Theory]
  [InlineData(-3)]
  [InlineData(null)]
  public void Capture_KeepsHeightLimit(int? limit)
  {
    // Act + Assert
    Assert.Equal(limit, UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.Default, Realizers,
                                                RenderingEffects.Default, EnSceneLighting.Daylight, limit, LevelWear.Default).HeightLimit);
    Assert.Null(DatUiSettings.Default.HeightLimit);
  }

  /// <summary>
  /// Rendering effects survive capture and restore, on and off. Shadows of near lamps first and light profiles aren't saved, so they are on again.
  /// </summary>
  /// <param name="occlusion">Screen-space ambient occlusion.</param>
  /// <param name="lensFlare">Lens flare.</param>
  /// <param name="skyLight">Light of the sky through windows only.</param>
  [Theory]
  [InlineData(true, false, false)]
  [InlineData(false, true, false)]
  [InlineData(false, false, true)]
  public void CaptureThenRestore_KeepsRenderingEffects(bool occlusion, bool lensFlare, bool skyLight)
  {
    // Arrange: Effects to save.
    var effects = new RenderingEffects
    {
      ScreenSpaceAmbientOcclusion = occlusion, LensFlare = lensFlare, NearLampShadowsFirst = false, LightProfiles = false, SkyLightProbe = skyLight,
    };

    // Act: Capture, then restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.Default,
                                                     Realizers, effects, EnSceneLighting.Daylight, heightLimit: null, LevelWear.Default);
    RenderingEffects restored = UiStateSettings.RestoreRenderingEffects(settings);

    // Assert: Same effects, except those that aren't saved.
    Assert.Equal(effects with { NearLampShadowsFirst = true, LightProfiles = true }, restored);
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
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.Default,
                                                     Realizers, RenderingEffects.Default, lighting, heightLimit: null, LevelWear.Default);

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
  /// Every value of the "Wear and corruption" panel survives a save to the file and a load, also whether it follows the level.
  /// </summary>
  /// <param name="isFromLevel">Whether it follows the level.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Wear_SavedAndRestored(bool isFromLevel)
  {
    // Arrange: No value is the default one.
    var wear = new LevelWear(0.35f, 0.72f, WearSets.Corruptions[^1].Name)
    {
      IsFromLevel = isFromLevel, DebugUv = EnDebugUv.Wear, Unevenness = 0.2f, WallPatternScale = 3.25f, ModelPatternScale = 0.75f,
    };
    Assert.NotEqual(LevelWear.Default.CorruptionSet, wear.CorruptionSet);

    // Act: Capture, write, read, restore.
    DatUiSettings settings = UiStateSettings.Capture(EnOverlay.None, debugOverlayVisible: true, DebugOverlayParts.Default, Realizers,
                                                     RenderingEffects.Default, EnSceneLighting.Daylight, heightLimit: null, wear);
    string json = EditorSettingsSerializer.Serialize(DatEditorSettings.Default with { Ui = settings });
    LevelWear restored = UiStateSettings.RestoreWear(EditorSettingsSerializer.Deserialize(json).Ui);

    // Assert: The same values.
    Assert.Equal(wear, restored);
  }

  /// <summary>
  /// Without saved values, as in older files, every level is shown as damaged as it is. A value that is missing has its default.
  /// </summary>
  /// <param name="ui">UI section of the file.</param>
  [Theory]
  [InlineData("{}")]
  [InlineData("""{ "wear": null }""")]
  [InlineData("""{ "wear": {} }""")]
  public void RestoreWear_NothingSaved_Default(string ui)
  {
    // Act
    DatEditorSettings settings = EditorSettingsSerializer.Deserialize($$"""{ "settingsVersion": 1, "ui": {{ui}} }""", out IReadOnlyList<string> problems);

    // Assert
    Assert.Empty(problems);
    Assert.Equal(LevelWear.Default, UiStateSettings.RestoreWear(settings.Ui));
  }

  /// <summary>
  /// Wrong values in the file, such as those edited by hand, are corrected, and the others are kept: the service refuses wrong ones.
  /// </summary>
  [Fact]
  public void RestoreWear_WrongValues_Corrected()
  {
    // Arrange
    var saved = new DatWearSettings
    {
      FromLevel = false, Wear = -1.0f, Corruption = 7.0f, CorruptionSet = WearSets.Debug.Name, DebugUv = "gone", Unevenness = 0.4f, WallPatternScale = 100.0f, ModelPatternScale = 0.0f,
    };

    // Act
    LevelWear restored = UiStateSettings.RestoreWear(new DatUiSettings { Wear = saved });

    // Assert
    Assert.Null(restored.Problem());
    Assert.Equal(new LevelWear(0.0f, 1.0f, LevelWear.Default.CorruptionSet)
    {
      Unevenness = 0.4f, WallPatternScale = LevelWear.MaxPatternScale, ModelPatternScale = LevelWear.MinPatternScale,
    }, restored);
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
    Assert.Equal(DebugOverlayParts.Default, restored);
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
