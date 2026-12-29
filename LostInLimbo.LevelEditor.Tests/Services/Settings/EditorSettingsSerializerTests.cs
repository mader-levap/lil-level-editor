using System.Text.Json.Nodes;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Settings;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Tests.Services.Settings;

/// <summary>
/// Headless tests for <see cref="EditorSettingsSerializer"/>.
/// </summary>
public sealed class EditorSettingsSerializerTests
{
  /// <summary>Settings with every section different from its default.</summary>
  private static readonly DatEditorSettings Sample = DatEditorSettings.Default with
  {
    LevelGen = new DatLevelGenSettings
    {
      Catalog = "production",
      Properties = PropMain.Default with { TextSeed = "mordor", Difficulty = 10, ManyThemes = true },
      Configuration = new DatConfigFormSettings { Active = true, GraphBuilder = EnGraphBuilder.Linear },
      Start = new DatStartFormSettings
      {
        Builder = "room.toilet", Size = "4 x ", Theme = "home", Subtheme = "block", Zone = "toilet", Tags = "m.grand,", Graph = EnStartGraph.No,
      },
    },
    Ui = new DatUiSettings { OpenOverlay = "LevelInfo", DebugOverlayVisible = true },
    Options = DatOptions.Default with
    {
      Controls = DatControlsOptions.Default with { MouseSensitivityX = 1.5f, MouseSensitivityY = 0.5f },
      Graphics = new DatGraphicsOptions { WindowMode = EnWindowMode.Borderless, WindowedWidth = 1600, WindowedHeight = 900, FpsCap = 144, LimitOnDefocus = false, VSync = false },
    },
    Window = new DatWindowPlacement { X = -1200, Y = 40 },
    Camera = new DatCameraPose
    {
      Position = new DatVector3(12.5f, -3f, 40.25f),
      Rotation = new DatQuaternion(0.1f, 0.2f, 0.3f, 0.9f),
    },
    Machinima = new DatMachinimaSettings { SelectedAnimation = "room-circle-loop.json" },
    Maps = new DatMapsSettings { Tab = "Export", Directory = @"D:\Levels", LastImportedFile = @"D:\Levels\last.lilmap" },
  };

  /// <summary>
  /// Verifies that writing and reading back keeps every value.
  /// </summary>
  [Fact]
  public void RoundTrip_KeepsAllValues()
  {
    // Act: Write and read back.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(Sample));

    // Assert: Same settings.
    Assert.Equal(Sample, result);
  }

  /// <summary>
  /// Verifies the written format: camelCase names and enums as member names.
  /// </summary>
  [Fact]
  public void Serialize_UsesCamelCaseAndEnumNames()
  {
    // Act: Write.
    string json = EditorSettingsSerializer.Serialize(Sample);

    // Assert: Expected names and the builder as text.
    Assert.Contains("\"settingsVersion\": 1", json);
    Assert.Contains("\"levelGen\":", json);
    Assert.Contains("\"textSeed\": \"mordor\"", json);
    Assert.Contains("\"graphBuilder\": \"Linear\"", json);
    Assert.Contains("\"ui\":", json);
    Assert.Contains("\"openOverlay\": \"LevelInfo\"", json);
    Assert.Contains("\"debugOverlayVisible\": true", json);
    Assert.Contains("\"options\":", json);
    Assert.Contains("\"controls\":", json);
    Assert.Contains("\"mouseSensitivityX\": 1.5", json);
    Assert.Contains("\"mouseSensitivityY\": 0.5", json);
  }

  /// <summary>
  /// Verifies that sections and members missing from the file keep their defaults.
  /// </summary>
  [Fact]
  public void Deserialize_MissingMembers_KeepDefaults()
  {
    // Arrange: Only the version and the seed.
    const string json = """{ "settingsVersion": 1, "levelGen": { "properties": { "textSeed": "x" } } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Seed read, everything else at defaults.
    Assert.Equal(PropMain.Default with { TextSeed = "x" }, result.LevelGen.Properties);
    Assert.Equal(DatConfigFormSettings.Default, result.LevelGen.Configuration);
    Assert.Equal(DatStartFormSettings.Default, result.LevelGen.Start);
    Assert.Equal(DatUiSettings.Default, result.Ui);
    Assert.Equal(DatOptions.Default, result.Options);
  }

  /// <summary>
  /// Verifies that an options member missing from the file keeps its default (1), not 0 clamped to the minimum.
  /// </summary>
  [Fact]
  public void Deserialize_MissingOptionsMember_KeepsDefault()
  {
    // Arrange: Only the horizontal sensitivity is saved.
    const string json = """{ "settingsVersion": 1, "options": { "controls": { "mouseSensitivityX": 1.5 } } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: X read, Y at its default.
    Assert.Equal(1.5f, result.Options.Controls.MouseSensitivityX);
    Assert.Equal(DatControlsOptions.DefaultMouseSensitivity, result.Options.Controls.MouseSensitivityY);
  }

  /// <summary>
  /// Verifies that null options sections load as defaults instead of rejecting the file.
  /// </summary>
  [Theory]
  [InlineData("""{ "settingsVersion": 1, "options": null }""")]
  [InlineData("""{ "settingsVersion": 1, "options": { "controls": null, "graphics": null } }""")]
  public void Deserialize_NullOptions_UsesDefaults(string json)
  {
    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Default options.
    Assert.Equal(DatOptions.Default, result.Options);
  }

  /// <summary>
  /// Verifies that the window mode is saved as its name, the placement as plain numbers, and the computed
  /// <see cref="DatWindowPlacement.HasPosition"/> is not saved.
  /// </summary>
  [Fact]
  public void Serialize_GraphicsAndWindow_UseNamesAndSkipComputedMembers()
  {
    // Act: Write the sample.
    string json = EditorSettingsSerializer.Serialize(Sample);

    // Assert: Mode name and placement present, computed member absent.
    Assert.Contains("\"windowMode\": \"Borderless\"", json);
    Assert.Contains("\"x\": -1200", json);
    Assert.DoesNotContain("hasPosition", json, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Verifies that a file without graphics options and window placement (written before they existed) loads them as
  /// defaults.
  /// </summary>
  [Fact]
  public void Deserialize_MissingGraphicsAndWindow_UseDefaults()
  {
    // Arrange: Only controls options.
    const string json = """{ "settingsVersion": 1, "options": { "controls": { "mouseSensitivityX": 1.5 } } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Default graphics options, no saved position.
    Assert.Equal(DatGraphicsOptions.Default, result.Options.Graphics);
    Assert.Equal(DatWindowPlacement.Default, result.Window);
    Assert.False(result.Window.HasPosition);
  }

  /// <summary>
  /// Verifies that a null window placement section loads as the default instead of rejecting the file.
  /// </summary>
  [Fact]
  public void Deserialize_NullWindow_UsesDefault()
  {
    // Arrange: Explicit null section.
    const string json = """{ "settingsVersion": 1, "window": null }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Default placement.
    Assert.Equal(DatWindowPlacement.Default, result.Window);
  }

  /// <summary>
  /// Verifies that the camera pose is saved as nested camelCase objects and the computed
  /// <see cref="DatCameraPose.HasPose"/> is not saved.
  /// </summary>
  [Fact]
  public void Serialize_Camera_UsesNestedObjectsAndSkipsComputedMember()
  {
    // Act: Write the sample.
    string json = EditorSettingsSerializer.Serialize(Sample);

    // Assert: Section, position and rotation present, computed member absent.
    Assert.Contains("\"camera\":", json);
    Assert.Contains("\"position\":", json);
    Assert.Contains("\"rotation\":", json);
    Assert.Contains("\"z\": 40.25", json);
    Assert.Contains("\"w\": 0.9", json);
    Assert.DoesNotContain("hasPose", json, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>
  /// Verifies that a file without a camera section (written before it existed) or with a null one loads the default.
  /// </summary>
  /// <param name="json">Settings JSON.</param>
  [Theory]
  [InlineData("""{ "settingsVersion": 1 }""")]
  [InlineData("""{ "settingsVersion": 1, "camera": null }""")]
  public void Deserialize_MissingOrNullCamera_UsesDefault(string json)
  {
    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: No saved pose.
    Assert.Equal(DatCameraPose.Default, result.Camera);
    Assert.False(result.Camera.HasPose);
  }

  /// <summary>
  /// Verifies that a missing or null machinima section restores as nothing selected.
  /// </summary>
  /// <param name="json">Settings JSON.</param>
  [Theory]
  [InlineData("""{ "settingsVersion": 1 }""")]
  [InlineData("""{ "settingsVersion": 1, "machinima": null }""")]
  public void Deserialize_MissingOrNullMachinima_UsesDefault(string json)
  {
    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Nothing selected.
    Assert.Equal(DatMachinimaSettings.Default, result.Machinima);
    Assert.Null(result.Machinima.SelectedAnimation);
  }

  /// <summary>
  /// Verifies that the selected animation is written as a file name under "machinima" and read back.
  /// </summary>
  [Fact]
  public void Machinima_SelectedAnimation_WrittenAndRead()
  {
    // Act: Write, then read.
    string json = EditorSettingsSerializer.Serialize(Sample);
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Camel-case section with the file name; same value back.
    Assert.Contains("\"machinima\"", json);
    Assert.Contains("\"selectedAnimation\": \"room-circle-loop.json\"", json);
    Assert.Equal("room-circle-loop.json", result.Machinima.SelectedAnimation);
  }

  /// <summary>
  /// Verifies that a hand-written camera section is read, including missing components (zero).
  /// </summary>
  [Fact]
  public void Deserialize_HandWrittenCamera_IsRead()
  {
    // Arrange: Position with a missing component, full rotation.
    const string json = """
      { "settingsVersion": 1, "camera": { "position": { "x": 1, "y": 2 }, "rotation": { "x": 0, "y": 0, "z": 0, "w": 1 } } }
      """;

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Values read, missing component zero.
    Assert.Equal(new DatVector3(1f, 2f, 0f), result.Camera.Position);
    Assert.Equal(new DatQuaternion(0f, 0f, 0f, 1f), result.Camera.Rotation);
  }

  /// <summary>
  /// Verifies that out-of-range windowed sizes are clamped when read.
  /// </summary>
  [Fact]
  public void Deserialize_OutOfRangeWindowSize_Clamped()
  {
    // Arrange: Width too small, height too large.
    const string json = """{ "settingsVersion": 1, "options": { "graphics": { "windowedWidth": 10, "windowedHeight": 99999 } } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Clamped to the limits.
    Assert.Equal(DatGraphicsOptions.MinWindowWidth, result.Options.Graphics.WindowedWidth);
    Assert.Equal(DatGraphicsOptions.MaxWindowSize, result.Options.Graphics.WindowedHeight);
  }

  /// <summary>
  /// Verifies that the UI scale is read under its JSON name and an unoffered value snaps to the nearest offered one.
  /// </summary>
  [Fact]
  public void Deserialize_UiScale_ReadAndSnapped()
  {
    // Arrange: UI scale 140 %, not offered.
    const string json = """{ "settingsVersion": 1, "options": { "graphics": { "uiScalePercent": 140 } } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Nearest offered value, 150 %.
    Assert.Equal(150, result.Options.Graphics.UiScalePercent);
  }

  /// <summary>
  /// Verifies that the frame rate options are read under their JSON names, and that those missing keep their defaults.
  /// </summary>
  [Fact]
  public void Deserialize_FrameRate_ReadAndMissingKeepDefaults()
  {
    // Arrange: No cap and no limit without focus; VSync is missing.
    const string json = """{ "settingsVersion": 1, "options": { "graphics": { "fpsCap": 0, "limitOnDefocus": false } } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Read values, VSync on.
    Assert.Equal(DatGraphicsOptions.NoFpsCap, result.Options.Graphics.FpsCap);
    Assert.False(result.Options.Graphics.LimitOnDefocus, "Limit on defocus was not read.");
    Assert.True(result.Options.Graphics.VSync, "Missing VSync should keep its default.");
  }

  /// <summary>
  /// Verifies that out-of-range option values are clamped and the other sections still load.
  /// </summary>
  [Fact]
  public void Deserialize_OutOfRangeOptions_ClampedAndOtherSectionsKept()
  {
    // Arrange: Both sensitivities outside the range, plus a UI value.
    const string json = """
      { "settingsVersion": 1, "ui": { "debugOverlayVisible": true },
        "options": { "controls": { "mouseSensitivityX": 100, "mouseSensitivityY": -3 } } }
      """;

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Clamped to the limits; UI section read.
    Assert.Equal(DatControlsOptions.MaxMouseSensitivity, result.Options.Controls.MouseSensitivityX);
    Assert.Equal(DatControlsOptions.MinMouseSensitivity, result.Options.Controls.MouseSensitivityY);
    Assert.True(result.Ui.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that an overlay name this editor does not know still reads (it is plain text; the UI restores it as
  /// no overlay).
  /// </summary>
  [Fact]
  public void Deserialize_UnknownOverlayName_IsKept()
  {
    // Arrange: A UI section naming an overlay that no longer exists.
    const string json = """{ "settingsVersion": 1, "ui": { "openOverlay": "Gone", "debugOverlayVisible": true } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Read as written.
    Assert.Equal("Gone", result.Ui.OpenOverlay);
    Assert.True(result.Ui.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that a UI section without debug overlay parts (files from older builds) shows every part but the
  /// collision boxes.
  /// </summary>
  [Fact]
  public void Deserialize_MissingDebugOverlayParts_AllButCollisions()
  {
    // Arrange: A UI section written before the parts existed.
    const string json = """{ "settingsVersion": 1, "ui": { "debugOverlayVisible": true } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Every part on but the collision boxes.
    Assert.True(result.Ui.DebugOverlayChunkBorders);
    Assert.True(result.Ui.DebugOverlayAreas);
    Assert.True(result.Ui.DebugOverlayReservations);
    Assert.False(result.Ui.DebugOverlayCollisions);
    Assert.True(result.Ui.DebugOverlayPois);
  }

  /// <summary>
  /// Verifies that debug overlay parts that aren't at their defaults survive a save and a load.
  /// </summary>
  [Fact]
  public void SerializeThenDeserialize_DebugOverlayPartsChanged_Kept()
  {
    // Arrange: Settings with every part off but the collision boxes.
    DatEditorSettings settings = DatEditorSettings.Default with
    {
      Ui = new DatUiSettings
      {
        DebugOverlayChunkBorders = false, DebugOverlayAreas = false, DebugOverlayReservations = false, DebugOverlayCollisions = true,
        DebugOverlayPois = false,
      },
    };

    // Act: Write, then read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(settings));

    // Assert: Every part as saved.
    Assert.False(result.Ui.DebugOverlayChunkBorders);
    Assert.False(result.Ui.DebugOverlayAreas);
    Assert.False(result.Ui.DebugOverlayReservations);
    Assert.True(result.Ui.DebugOverlayCollisions);
    Assert.False(result.Ui.DebugOverlayPois);
  }

  /// <summary>
  /// Verifies that a UI section from an older build, with one setting for the realizer or with none, reads and names no
  /// realizers.
  /// </summary>
  /// <param name="member">Realizer setting of the older build.</param>
  [Theory]
  [InlineData("")]
  [InlineData(""", "advancedRealizer": false""")]
  [InlineData(""", "realizer": "Placeholder" """)]
  public void Deserialize_OlderRealizerSetting_NoRealizerNamed(string member)
  {
    // Arrange
    string json = $$"""{ "settingsVersion": 1, "ui": { "debugOverlayVisible": true{{member}} } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: No names; the rest of the section read.
    Assert.Null(result.Ui.Realizers);
    Assert.True(result.Ui.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that the names of the realizers survive a save and a load, the catalog ids as they are.
  /// </summary>
  [Fact]
  public void SerializeThenDeserialize_Realizers_Kept()
  {
    // Arrange
    var realizers = new Dictionary<string, string> { ["placeholder"] = "Some realizer", ["Other.one"] = "Another" };
    DatEditorSettings settings = DatEditorSettings.Default with { Ui = new DatUiSettings { Realizers = realizers } };

    // Act: Write, then read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(settings));

    // Assert: Same names.
    Assert.Equal(realizers, result.Ui.Realizers);
  }

  /// <summary>
  /// Verifies that a graph builder left to the library is saved as such, and that files keep the builder they name.
  /// </summary>
  /// <param name="member">Graph builder in the file.</param>
  /// <param name="expected">Graph builder read.</param>
  [Theory]
  [InlineData("", null)]
  [InlineData(""", "graphBuilder": null""", null)]
  [InlineData(""", "graphBuilder": "Simple" """, EnGraphBuilder.Simple)]
  public void Deserialize_GraphBuilder_AutomaticOrAsNamed(string member, EnGraphBuilder? expected)
  {
    // Arrange
    string json = $$"""{ "settingsVersion": 1, "levelGen": { "configuration": { "active": false {{member}} } } }""";

    // Act: Read, and written and read once more.
    DatEditorSettings read = EditorSettingsSerializer.Deserialize(json, out IReadOnlyList<string> problems);
    DatEditorSettings again = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(read), out IReadOnlyList<string> newProblems);

    // Assert
    Assert.Empty(problems);
    Assert.Empty(newProblems);
    Assert.Equal(new DatConfigFormSettings { GraphBuilder = expected }, read.LevelGen.Configuration);
    Assert.Equal(read.LevelGen.Configuration, again.LevelGen.Configuration);
  }

  /// <summary>
  /// Verifies that a file without a theme catalog (from an older build) names none, and that a wrong value is replaced without losing the
  /// rest of the section.
  /// </summary>
  /// <param name="member">Catalog in the file.</param>
  /// <param name="hasProblem">Whether it is reported.</param>
  [Theory]
  [InlineData("", false)]
  [InlineData(""" "catalog": null, """, true)]
  [InlineData(""" "catalog": 5, """, true)]
  public void Deserialize_NoUsableCatalog_Empty(string member, bool hasProblem)
  {
    // Arrange
    string json = $$"""{ "settingsVersion": 1, "levelGen": { {{member}} "configuration": { "active": true } } }""";

    // Act
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json, out IReadOnlyList<string> problems);

    // Assert
    Assert.Equal(string.Empty, result.LevelGen.Catalog);
    Assert.True(result.LevelGen.Configuration.Active);
    Assert.Equal(hasProblem, problems.Count > 0);
  }

  /// <summary>
  /// Verifies that a UI section without rendering effects (files from older builds) has them on.
  /// </summary>
  [Fact]
  public void Deserialize_MissingRenderingEffects_AreOn()
  {
    // Arrange: A UI section written before the effects existed.
    const string json = """{ "settingsVersion": 1, "ui": { "debugOverlayVisible": true } }""";

    // Act + Assert: On.
    DatUiSettings ui = EditorSettingsSerializer.Deserialize(json).Ui;
    Assert.Equal((true, true, true), (ui.ScreenSpaceAmbientOcclusion, ui.NearLampShadowsFirst, ui.SkyLightThroughWindows));
  }

  /// <summary>
  /// Verifies that rendering effects switched off survive a save and a load.
  /// </summary>
  [Fact]
  public void SerializeThenDeserialize_RenderingEffectsOff_Kept()
  {
    // Arrange
    DatEditorSettings settings = DatEditorSettings.Default with
    {
      Ui = new DatUiSettings { ScreenSpaceAmbientOcclusion = false, NearLampShadowsFirst = false, SkyLightThroughWindows = false },
    };

    // Act: Write, then read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(settings));

    // Assert: Still off.
    Assert.Equal((false, false, false), (result.Ui.ScreenSpaceAmbientOcclusion, result.Ui.NearLampShadowsFirst, result.Ui.SkyLightThroughWindows));
  }

  /// <summary>
  /// Verifies that a UI section without the scene lighting, or with the on/off value of older builds, names none, so that daylight
  /// is used.
  /// </summary>
  /// <param name="json">Settings file.</param>
  [Theory]
  [InlineData("""{ "settingsVersion": 1, "ui": { "debugOverlayVisible": true } }""")]
  [InlineData("""{ "settingsVersion": 1, "ui": { "debugOverlayVisible": true, "daylight": false } }""")]
  public void Deserialize_MissingSceneLighting_IsNull(string json)
  {
    // Act
    DatUiSettings ui = EditorSettingsSerializer.Deserialize(json).Ui;

    // Assert: None, and the rest of the section is read.
    Assert.Null(ui.SceneLighting);
    Assert.True(ui.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that the height limit survives a save and a load, and that a file without one, as older ones are, hides nothing.
  /// </summary>
  [Fact]
  public void HeightLimit_KeptOrNone()
  {
    // Arrange
    DatEditorSettings settings = DatEditorSettings.Default with { Ui = new DatUiSettings { HeightLimit = -2 } };

    // Act
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(settings));
    DatUiSettings old = EditorSettingsSerializer.Deserialize("""{ "settingsVersion": 1, "ui": { "debugOverlayVisible": true } }""").Ui;

    // Assert
    Assert.Equal(-2, result.Ui.HeightLimit);
    Assert.Null(old.HeightLimit);
    Assert.True(old.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that the scene lighting survives a save and a load.
  /// </summary>
  [Fact]
  public void SerializeThenDeserialize_SceneLighting_Kept()
  {
    // Arrange
    DatEditorSettings settings = DatEditorSettings.Default with { Ui = new DatUiSettings { SceneLighting = "Bloodbox" } };

    // Act: Write, then read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(settings));

    // Assert: The same name.
    Assert.Equal("Bloodbox", result.Ui.SceneLighting);
  }

  /// <summary>
  /// Verifies that members this editor does not know are ignored (files from newer builds).
  /// </summary>
  [Fact]
  public void Deserialize_UnknownMembers_AreIgnored()
  {
    // Arrange: An unknown section and an unknown member in a known section.
    const string json = """{ "settingsVersion": 1, "futureArea": { "a": 1 }, "levelGen": { "configuration": { "active": true, "extra": 2 } } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Known values read.
    Assert.True(result.LevelGen.Configuration.Active);
  }

  /// <summary>
  /// Verifies that files of which nothing can be used are rejected.
  /// </summary>
  /// <param name="json">File content.</param>
  [Theory]
  [InlineData("")]
  [InlineData("{ not json")]
  [InlineData("null")]
  [InlineData("[]")]
  [InlineData("5")]
  [InlineData("""{ "settingsVersion": 2 }""")]
  [InlineData("""{ "settingsVersion": "1" }""")]
  [InlineData("""{ "settingsVersion": 1.5 }""")]
  [InlineData("""{ "settingsVersion": null }""")]
  [InlineData("""{ "settingsVersion": 1, "\ud800": 1 }""")] // broken Unicode escape in a member name
  public void Deserialize_InvalidContent_Throws(string json)
  {
    // Act + Assert: Rejected as an argument error.
    Assert.Throws<ArgumentException>(() => EditorSettingsSerializer.Deserialize(json));
  }

  #region Damaged sections

  /// <summary>
  /// Writes <see cref="Sample"/> with one value replaced.
  /// </summary>
  /// <param name="path">Place of the value: member names separated by dots.</param>
  /// <param name="value">New value, as JSON.</param>
  /// <returns>Settings JSON.</returns>
  private static string DamagedSample(string path, string value)
  {
    JsonNode root = JsonNode.Parse(EditorSettingsSerializer.Serialize(Sample))!;
    string[] names = path.Split('.');
    JsonNode parent = names[..^1].Aggregate(root, (node, name) => node[name]!);
    parent[names[^1]] = JsonNode.Parse(value);
    return root.ToJsonString();
  }

  /// <summary>
  /// <see cref="Sample"/> with one section (or group of sections) at its default.
  /// </summary>
  /// <param name="section">Section, as written in the file.</param>
  /// <returns>Settings.</returns>
  private static DatEditorSettings SampleWithDefault(string section) => section switch
  {
    "levelGen" => Sample with { LevelGen = DatLevelGenSettings.Default },
    "levelGen.properties" => Sample with { LevelGen = Sample.LevelGen with { Properties = PropMain.Default } },
    "levelGen.start" => Sample with { LevelGen = Sample.LevelGen with { Start = DatStartFormSettings.Default } },
    "levelGen.configuration" => Sample with { LevelGen = Sample.LevelGen with { Configuration = DatConfigFormSettings.Default } },
    "ui" => Sample with { Ui = DatUiSettings.Default },
    "options" => Sample with { Options = DatOptions.Default },
    "options.controls" => Sample with { Options = Sample.Options with { Controls = DatControlsOptions.Default } },
    "options.graphics" => Sample with { Options = Sample.Options with { Graphics = DatGraphicsOptions.Default } },
    "window" => Sample with { Window = DatWindowPlacement.Default },
    "camera" => Sample with { Camera = DatCameraPose.Default },
    "machinima" => Sample with { Machinima = DatMachinimaSettings.Default },
    "maps" => Sample with { Maps = DatMapsSettings.Default },
    _ => throw new ArgumentOutOfRangeException(nameof(section), section, "Unknown section."),
  };

  /// <summary>
  /// Verifies that one bad value resets only its section and is reported once, with its place in the file.
  /// </summary>
  /// <param name="path">Place of the bad value.</param>
  /// <param name="value">Bad value, as JSON.</param>
  /// <param name="section">Section expected to be reset.</param>
  /// <param name="place">Place expected in the problem text.</param>
  [Theory]
  // Unreadable values: reported with the exact place.
  [InlineData("options.graphics.windowMode", "\"Fullscreen\"", "options.graphics", "options.graphics.windowMode")]
  [InlineData("options.controls.mouseSensitivityX", "\"fast\"", "options.controls", "options.controls.mouseSensitivityX")]
  [InlineData("levelGen.properties.difficulty", "\"hard\"", "levelGen.properties", "levelGen.properties.difficulty")]
  [InlineData("levelGen.configuration.graphBuilder", "\"Nope\"", "levelGen.configuration", "levelGen.configuration.graphBuilder")]
  [InlineData("levelGen.configuration.graphBuilder", "1", "levelGen.configuration", "levelGen.configuration.graphBuilder")]
  [InlineData("levelGen.start.graph", "\"maybe\"", "levelGen.start", "levelGen.start.graph")]
  [InlineData("levelGen.start.size", "5", "levelGen.start", "levelGen.start.size")]
  [InlineData("levelGen.start.tags", "null", "levelGen.start", "levelGen.start")]
  [InlineData("ui.debugOverlayVisible", "\"yes\"", "ui", "ui.debugOverlayVisible")]
  [InlineData("window.x", "1.5", "window", "window.x")]
  [InlineData("camera.position.x", "\"left\"", "camera", "camera.position.x")]
  [InlineData("machinima.selectedAnimation", "5", "machinima", "machinima.selectedAnimation")]
  [InlineData("maps.directory", "[]", "maps", "maps.directory")]
  [InlineData("maps.lastImportedFile", "5", "maps", "maps.lastImportedFile")]
  // Readable but unusable properties.
  [InlineData("levelGen.properties.configVersion", "99", "levelGen.properties", "levelGen.properties")]
  [InlineData("levelGen.properties.difficulty", "-1", "levelGen.properties", "levelGen.properties")]
  // A section or group that is not an object.
  [InlineData("maps", "5", "maps", "maps")]
  [InlineData("options", "[]", "options", "options")]
  [InlineData("levelGen", "\"x\"", "levelGen", "levelGen")]
  // A section or group that is null.
  [InlineData("levelGen", "null", "levelGen", "levelGen")]
  [InlineData("levelGen.properties", "null", "levelGen.properties", "levelGen.properties")]
  [InlineData("levelGen.configuration", "null", "levelGen.configuration", "levelGen.configuration")]
  [InlineData("options", "null", "options", "options")]
  [InlineData("options.graphics", "null", "options.graphics", "options.graphics")]
  [InlineData("ui", "null", "ui", "ui")]
  [InlineData("camera", "null", "camera", "camera")]
  public void Deserialize_DamagedSection_ResetsOnlyThatSection(string path, string value, string section, string place)
  {
    // Arrange: One bad value in otherwise good settings.
    string json = DamagedSample(path, value);

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json, out IReadOnlyList<string> problems);

    // Assert: Only that section is at its default, and the only problem names the place.
    Assert.Equal(SampleWithDefault(section), result);
    string problem = Assert.Single(problems);
    Assert.StartsWith(place + ": ", problem);
    Assert.DoesNotContain('\n', problem);
  }

  /// <summary>
  /// Verifies that several damaged sections are all reported, and the rest is kept.
  /// </summary>
  [Fact]
  public void Deserialize_TwoDamagedSections_BothReported()
  {
    // Arrange: Bad window mode and a maps section that is a number.
    JsonNode root = JsonNode.Parse(DamagedSample("options.graphics.windowMode", "\"Fullscreen\""))!;
    root["maps"] = 5;

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(root.ToJsonString(), out IReadOnlyList<string> problems);

    // Assert: Both reset and reported.
    Assert.Equal(SampleWithDefault("options.graphics") with { Maps = DatMapsSettings.Default }, result);
    Assert.Equal(2, problems.Count);
  }

  /// <summary>
  /// Verifies that a corrected (out-of-range) option is reported, and the other values of its section are kept.
  /// </summary>
  [Fact]
  public void Deserialize_OutOfRangeOption_CorrectedAndReported()
  {
    // Arrange: Windowed width below the minimum.
    string json = DamagedSample("options.graphics.windowedWidth", "10");

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json, out IReadOnlyList<string> problems);

    // Assert: Clamped, height kept, one problem.
    Assert.Equal(DatGraphicsOptions.MinWindowWidth, result.Options.Graphics.WindowedWidth);
    Assert.Equal(Sample.Options.Graphics.WindowedHeight, result.Options.Graphics.WindowedHeight);
    Assert.StartsWith("options.graphics: ", Assert.Single(problems));
  }

  /// <summary>
  /// Verifies that good files, files from older builds (missing members) and from newer builds (unknown members) have
  /// no problems.
  /// </summary>
  /// <param name="json">Settings JSON; null for the written sample.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("{}")]
  [InlineData("""{ "settingsVersion": 1, "levelGen": {}, "options": {} }""")]
  [InlineData("""{ "settingsVersion": 1, "futureArea": { "a": 1 }, "ui": { "extra": 2 } }""")]
  public void Deserialize_UsableFile_NoProblems(string? json)
  {
    // Act: Read.
    EditorSettingsSerializer.Deserialize(json ?? EditorSettingsSerializer.Serialize(Sample), out IReadOnlyList<string> problems);

    // Assert: Nothing to report.
    Assert.Empty(problems);
  }

  /// <summary>
  /// Verifies that section names are found ignoring case, and the last of repeated sections counts.
  /// </summary>
  [Fact]
  public void Deserialize_OtherCaseAndRepeatedSection_LastOneRead()
  {
    // Arrange: The maps section twice, in different case.
    const string json = """{ "SettingsVersion": 1, "maps": { "tab": "Import" }, "MAPS": { "Tab": "Export" } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Last one.
    Assert.Equal("Export", result.Maps.Tab);
  }

  #endregion

  /// <summary>
  /// Verifies that the maps section is written under "maps" and read back.
  /// </summary>
  [Fact]
  public void Maps_AllValues_WrittenAndRead()
  {
    // Act: Write, then read.
    string json = EditorSettingsSerializer.Serialize(Sample);
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Camel-case section; same values back.
    Assert.Contains("\"maps\"", json);
    Assert.Contains("\"tab\": \"Export\"", json);
    Assert.Contains("\"lastImportedFile\"", json);
    Assert.Equal(Sample.Maps, result.Maps);
  }

  /// <summary>
  /// Verifies that a missing or null maps section restores as the defaults (Import tab, default directory).
  /// </summary>
  /// <param name="json">Settings JSON.</param>
  [Theory]
  [InlineData("""{ "settingsVersion": 1 }""")]
  [InlineData("""{ "settingsVersion": 1, "maps": null }""")]
  public void Deserialize_MissingOrNullMaps_UsesDefault(string json)
  {
    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Defaults.
    Assert.Equal(DatMapsSettings.Default, result.Maps);
  }
}
