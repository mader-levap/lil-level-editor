using LostInLimbo.LevelEditor.Services.Lighting;
using Stride.Core.Diagnostics;
using Stride.Engine;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting;

/// <summary>
/// Headless tests for <see cref="SceneLightingService"/>, with a hand-made scene and a compositor's renderers that never draw.
/// </summary>
public sealed class SceneLightingServiceTests
{
  /// <summary>File that marks the repository's root folder.</summary>
  private const string SolutionFile = "LostInLimbo.LevelEditor.slnx";

  #region Helpers

  /// <summary>A scene like the app's: sky, sun, dark and bloody backgrounds, and a level with a lamp.</summary>
  private sealed class TestView
  {
    /// <summary>Background of the sky.</summary>
    public BackgroundComponent Sky { get; } = new();

    /// <summary>Light of the sky.</summary>
    public LightComponent SkyLight { get; } = new() { Type = new LightSkybox() };

    /// <summary>The sun.</summary>
    public LightComponent Sun { get; } = new() { Type = new LightDirectional() };

    /// <summary>Background of the dark void, off as in the scene asset.</summary>
    public BackgroundComponent Dark { get; } = new() { Enabled = false };

    /// <summary>Background of the bloody red sky, off as in the scene asset.</summary>
    public BackgroundComponent Blood { get; } = new() { Enabled = false };

    /// <summary>Light of the bloody red sky, off as in the scene asset.</summary>
    public LightComponent BloodLight { get; } = new() { Type = new LightSkybox(), Enabled = false };

    /// <summary>A lamp of the level.</summary>
    public LightComponent Lamp { get; } = new() { Type = new LightPoint() };

    /// <summary>The compositor's own tone mapping, with no value at its default.</summary>
    public ToneMap ToneMap { get; } = new()
    {
      Operator = new ToneMapReinhardOperator(), AutoKeyValue = false, KeyValue = 0.3f, Exposure = 0.7f, TemporalAdaptation = false,
      AdaptationRate = 2.0f, UseLocalLuminance = true, LuminanceLocalFactor = 0.4f, Contrast = 0.1f, Brightness = 0.2f,
    };

    /// <summary>The post effects; the tone mapping is the second of three transforms.</summary>
    public PostProcessingEffects PostEffects { get; } = new();

    /// <summary>The scene.</summary>
    public Scene Scene { get; } = new();

    /// <summary>Whether there are renderers.</summary>
    public bool HasRenderer { get; set; } = true;

    /// <summary>How often the scene was asked for.</summary>
    public int SceneCalls { get; private set; }

    /// <summary>The service under test.</summary>
    public SceneLightingService Service { get; }

    /// <summary>Creates the scene, the post effects and the service.</summary>
    public TestView()
    {
      Scene.Entities.Add(new Entity(SceneLightingService.SkyEntityName) { Sky, SkyLight });
      Scene.Entities.Add(new Entity(SceneLightingService.SunEntityName) { Sun });
      Scene.Entities.Add(new Entity(SceneLightingService.DarkEntityName) { Dark });
      Scene.Entities.Add(new Entity(SceneLightingService.BloodEntityName) { Blood, BloodLight });
      var level = new Entity("Level");
      level.AddChild(new Entity("Light") { Lamp });
      Scene.Entities.Add(level);

      ColorTransformCollection transforms = PostEffects.ColorTransforms.Transforms;
      transforms.Clear();
      transforms.Add(new FilmGrain());
      transforms.Add(ToneMap);
      transforms.Add(new Vignetting());

      Service = new SceneLightingService(() => { SceneCalls++; return Scene; },
                                         () => HasRenderer ? new ForwardRenderer { PostEffects = PostEffects } : null);
    }

    /// <summary>The tone mapping in use, which must still be the second transform.</summary>
    public ToneMap Current => Assert.IsType<ToneMap>(PostEffects.ColorTransforms.Transforms[1]);

    /// <summary>What is switched on: sky, sky light, sun, dark background, bloody background, lamp.</summary>
    public (bool, bool, bool, bool, bool, bool) Enabled =>
      (Sky.Enabled, SkyLight.Enabled, Sun.Enabled, Dark.Enabled, Blood.Enabled, Lamp.Enabled);

    /// <summary>Removes an entity from the scene.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The entity.</returns>
    public Entity Remove(string name)
    {
      Entity entity = Scene.Entities.Single(candidate => candidate.Name == name);
      Scene.Entities.Remove(entity);
      return entity;
    }
  }

  /// <summary>Runs something and counts the warnings of the service.</summary>
  /// <param name="action">What to run.</param>
  /// <returns>Number of warnings.</returns>
  private static int CountWarnings(Action action)
  {
    int warnings = 0;
    void OnLogged(ILogMessage message)
    {
      if (message.Module == nameof(SceneLightingService) && message.Type == LogMessageType.Warning) warnings++;
    }
    GlobalLogger.GlobalMessageLogged += OnLogged;
    try
    {
      action();
    }
    finally
    {
      GlobalLogger.GlobalMessageLogged -= OnLogged;
    }
    return warnings;
  }

  #endregion

  /// <summary>
  /// A new service says daylight, but doesn't touch the scene yet, which may not be loaded.
  /// </summary>
  [Fact]
  public void NewService_Daylight_TouchesNothing()
  {
    // Arrange + Act
    var view = new TestView();

    // Assert: Daylight, and the scene was not asked for.
    Assert.Equal(EnSceneLighting.Daylight, view.Service.Lighting);
    Assert.Equal(0, view.SceneCalls);
  }

  /// <summary>
  /// In the dark void sky, sky light and sun are off and the dark background is on. The level's own light stays on.
  /// </summary>
  [Fact]
  public void Dark_SwitchesSceneLights_NotLevelLights()
  {
    // Arrange
    var view = new TestView();

    // Act
    view.Service.Lighting = EnSceneLighting.Darkbox;

    // Assert: Only the dark background and the lamp are on.
    Assert.Equal(EnSceneLighting.Darkbox, view.Service.Lighting);
    Assert.Equal((false, false, false, true, false, true), view.Enabled);
  }

  /// <summary>
  /// The first value is applied even if it is the default: a scene saved with something switched off gets daylight as well.
  /// </summary>
  [Fact]
  public void Daylight_SetFirst_IsApplied()
  {
    // Arrange: The sky light is off and the dark background on.
    var view = new TestView();
    view.SkyLight.Enabled = false;
    view.Dark.Enabled = true;

    // Act
    view.Service.Lighting = EnSceneLighting.Daylight;

    // Assert: Everything of the day is on, with the compositor's own tone mapping.
    Assert.Equal((true, true, true, false, false, true), view.Enabled);
    Assert.Same(view.ToneMap, view.Current);
  }

  /// <summary>
  /// The dark void has a fixed exposure in place of the adapting one; everything else of the tone mapping is copied. The
  /// compositor's own tone mapping isn't changed.
  /// </summary>
  [Fact]
  public void Dark_FixesExposure_CopiesTheRest()
  {
    // Arrange
    var view = new TestView();

    // Act
    view.Service.Lighting = EnSceneLighting.Darkbox;

    // Assert: A new object, or Stride wouldn't use the new values.
    ToneMap dark = view.Current, day = view.ToneMap;
    Assert.NotSame(day, dark);
    Assert.False(dark.AutoExposure, "The exposure must not adapt in the dark.");
    Assert.Equal(-1.5f, dark.Exposure);
    Assert.Same(day.Operator, dark.Operator);
    Assert.Equal((day.Enabled, day.AutoKeyValue, day.KeyValue, day.TemporalAdaptation, day.AdaptationRate),
                 (dark.Enabled, dark.AutoKeyValue, dark.KeyValue, dark.TemporalAdaptation, dark.AdaptationRate));
    Assert.Equal((day.UseLocalLuminance, day.LuminanceLocalFactor, day.Contrast, day.Brightness),
                 (dark.UseLocalLuminance, dark.LuminanceLocalFactor, dark.Contrast, dark.Brightness));
    Assert.True(day.AutoExposure, "The compositor's own tone mapping must stay as it is.");
    Assert.Equal(0.7f, day.Exposure);
    Assert.Equal(3, view.PostEffects.ColorTransforms.Transforms.Count);
  }

  /// <summary>
  /// Switching back and forth always gives the same two states, with the compositor's own tone mapping in daylight.
  /// </summary>
  [Fact]
  public void SwitchedRepeatedly_SameStates()
  {
    // Arrange
    var view = new TestView();
    view.Service.Lighting = EnSceneLighting.Darkbox;
    ToneMap dark = view.Current;

    for (int round = 0; round < 3; round++)
    {
      // Act + Assert: Daylight.
      view.Service.Lighting = EnSceneLighting.Daylight;
      Assert.Equal((true, true, true, false, false, true), view.Enabled);
      Assert.Same(view.ToneMap, view.Current);

      // Act + Assert: Dark.
      view.Service.Lighting = EnSceneLighting.Darkbox;
      Assert.Equal((false, false, false, true, false, true), view.Enabled);
      Assert.Same(dark, view.Current);
    }
  }

  /// <summary>
  /// Every scene lighting has exactly its own background, sky light and sun only in daylight, red light only under the red sky, and its exposure, whichever one was
  /// there before. The lamp stays on.
  /// </summary>
  [Fact]
  public void EverySwitch_GivesTheWantedState()
  {
    // Arrange: What each scene lighting must look like; no exposure means that it adapts.
    var expected = new Dictionary<EnSceneLighting, ((bool, bool, bool, bool, bool, bool) Enabled, float? Exposure)>
    {
      [EnSceneLighting.Daylight] = ((true, true, true, false, false, true), null),
      [EnSceneLighting.Darkbox] = ((false, false, false, true, false, true), SceneLightingService.DarkExposure),
      [EnSceneLighting.Bloodbox] = ((false, false, false, false, true, true), SceneLightingService.BloodExposure),
    };
    EnSceneLighting[] all = Enum.GetValues<EnSceneLighting>();
    Assert.Equal(all.Length, expected.Count);

    foreach (EnSceneLighting from in all)
    {
      foreach (EnSceneLighting to in all)
      {
        // Act
        var view = new TestView();
        view.Service.Lighting = from;
        view.Service.Lighting = to;

        // Assert: Backgrounds, lights and exposure of the second one.
        Assert.Equal(to, view.Service.Lighting);
        Assert.Equal(expected[to].Enabled, view.Enabled);
        Assert.Equal(to == EnSceneLighting.Bloodbox, view.BloodLight.Enabled);
        Assert.Equal(expected[to].Exposure == null, view.Current.AutoExposure);
        if (expected[to].Exposure is { } exposure) Assert.Equal(exposure, view.Current.Exposure);
        else Assert.Same(view.ToneMap, view.Current);
      }
    }
  }

  /// <summary>
  /// A missing background is reported once, and the others are switched all the same.
  /// </summary>
  [Fact]
  public void MissingBackground_WarnsOnce()
  {
    // Arrange
    var view = new TestView();
    view.Remove(SceneLightingService.BloodEntityName);

    // Act
    int warnings = CountWarnings(() =>
    {
      view.Service.Lighting = EnSceneLighting.Bloodbox;
      view.Service.Lighting = EnSceneLighting.Darkbox;
    });

    // Assert: One warning, and the dark void is complete.
    Assert.Equal(1, warnings);
    Assert.Equal((false, false, false, true, false, true), view.Enabled);
  }

  /// <summary>
  /// A value that is no scene lighting is refused, and nothing changes.
  /// </summary>
  [Fact]
  public void UnknownValue_Throws()
  {
    // Arrange
    var view = new TestView();

    // Act + Assert: Refused before the scene was touched.
    Assert.Throws<ArgumentOutOfRangeException>(() => view.Service.Lighting = (EnSceneLighting)99);
    Assert.Equal(EnSceneLighting.Daylight, view.Service.Lighting);
    Assert.Equal(0, view.SceneCalls);
  }

  /// <summary>
  /// Setting the same value again does nothing.
  /// </summary>
  [Fact]
  public void SameValue_IsNotAppliedAgain()
  {
    // Arrange
    var view = new TestView();
    view.Service.Lighting = EnSceneLighting.Darkbox;

    // Act
    view.Service.Lighting = EnSceneLighting.Darkbox;

    // Assert: The scene was asked for once.
    Assert.Equal(1, view.SceneCalls);
  }

  /// <summary>
  /// The entities are also found below others, as when they are put under a common parent in the scene.
  /// </summary>
  [Fact]
  public void NestedEntity_IsFound()
  {
    // Arrange
    var view = new TestView();
    var parent = new Entity("Sky and sun");
    parent.AddChild(view.Remove(SceneLightingService.SunEntityName));
    view.Scene.Entities.Add(parent);

    // Act
    view.Service.Lighting = EnSceneLighting.Darkbox;

    // Assert: Off, although it is below another entity.
    Assert.False(view.Sun.Enabled, "The nested sun must be found.");
  }

  /// <summary>
  /// When an entity is missing, everything else is switched and one warning is logged, however often it changes. Once the entity
  /// is there, setting the same value applies it.
  /// </summary>
  [Fact]
  public void MissingEntity_SwitchesTheRestWarnsOnceAndTriesAgain()
  {
    // Arrange
    var view = new TestView();
    Entity sun = view.Remove(SceneLightingService.SunEntityName);

    // Act
    int warnings = CountWarnings(() =>
    {
      view.Service.Lighting = EnSceneLighting.Darkbox;
      view.Service.Lighting = EnSceneLighting.Daylight;
      view.Service.Lighting = EnSceneLighting.Darkbox;
    });

    // Assert: One warning; all but the removed sun is switched, the exposure too.
    Assert.Equal(1, warnings);
    Assert.Equal((false, false, true, true, false, true), view.Enabled);
    Assert.False(view.Current.AutoExposure);

    // Act + Assert: The same value again, now with the sun.
    view.Scene.Entities.Add(sun);
    view.Service.Lighting = EnSceneLighting.Darkbox;
    Assert.False(view.Sun.Enabled, "What couldn't be applied must be applied when set again.");
  }

  /// <summary>
  /// Without a compositor the lights are switched and one warning is logged; the exposure follows when the value is set again.
  /// </summary>
  [Fact]
  public void MissingPostEffects_SwitchesLightsWarnsOnceAndTriesAgain()
  {
    // Arrange
    var view = new TestView { HasRenderer = false };

    // Act
    int warnings = CountWarnings(() => view.Service.Lighting = EnSceneLighting.Darkbox);

    // Assert: One warning, the lights are switched, the exposure isn't yet.
    Assert.Equal(1, warnings);
    Assert.Equal((false, false, false, true, false, true), view.Enabled);
    Assert.Same(view.ToneMap, view.Current);

    // Act + Assert: The same value again, now with post effects.
    view.HasRenderer = true;
    view.Service.Lighting = EnSceneLighting.Darkbox;
    Assert.False(view.Current.AutoExposure);
  }

  /// <summary>
  /// Without a scene nothing throws and the value is kept.
  /// </summary>
  [Fact]
  public void NoScene_KeepsValue()
  {
    // Arrange
    var service = new SceneLightingService(() => null, () => null);

    // Act
    service.Lighting = EnSceneLighting.Darkbox;

    // Assert: Dark, although there was nothing to switch.
    Assert.Equal(EnSceneLighting.Darkbox, service.Lighting);
  }

  /// <summary>
  /// The functions must not be null.
  /// </summary>
  [Fact]
  public void Null_Throws()
  {
    // Act + Assert: Neither function may be missing.
    Assert.Throws<ArgumentNullException>(() => new SceneLightingService(null!, () => null));
    Assert.Throws<ArgumentNullException>(() => new SceneLightingService(() => null, null!));
  }

  /// <summary>
  /// The app's scene has the entities the service looks for. Renaming one in Game Studio would break the switch.
  /// </summary>
  /// <param name="name">Name of the entity.</param>
  [Theory]
  [InlineData(SceneLightingService.SkyEntityName)]
  [InlineData(SceneLightingService.SunEntityName)]
  [InlineData(SceneLightingService.DarkEntityName)]
  [InlineData(SceneLightingService.BloodEntityName)]
  public void SceneAsset_HasEntity(string name)
  {
    // Arrange: The repository's root lies above the test's output folder.
    DirectoryInfo? root = new(AppContext.BaseDirectory);
    while (root != null && !File.Exists(Path.Combine(root.FullName, SolutionFile))) root = root.Parent;
    Assert.NotNull(root);

    // Act
    string[] lines = File.ReadAllLines(Path.Combine(root.FullName, "LostInLimbo.LevelEditor.Game", "Assets", "Scenes", "MainScene", "MapScene.sdscene"));

    // Assert: Exactly one entity has the name.
    Assert.Single(lines, line => line.Trim() == $"Name: {name}");
  }
}
