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
  /// <summary>Settings with every saved value different from its default.</summary>
  private static readonly DatEditorSettings Sample = DatEditorSettings.Default with
  {
    LevelGen = new DatLevelGenSettings
    {
      Properties = PropMain.Default with { TextSeed = "mordor", Difficulty = 10, ManyThemes = true },
      Configuration = new DatConfigFormSettings { Active = true, GraphBuilder = EnGraphBuilder.Linear },
    },
    Ui = new DatUiSettings { OpenOverlay = "LevelInfo", DebugOverlayVisible = true },
    Options = DatOptions.Default with
    {
      Controls = DatControlsOptions.Default with { MouseSensitivityX = 1.5f, MouseSensitivityY = 0.5f },
      Graphics = new DatGraphicsOptions { WindowMode = EnWindowMode.Borderless, WindowedWidth = 1600, WindowedHeight = 900 },
    },
    Window = new DatWindowPlacement { X = -1200, Y = 40 },
    Camera = new DatCameraPose
    {
      Position = new DatVector3(12.5f, -3f, 40.25f),
      Rotation = new DatQuaternion(0.1f, 0.2f, 0.3f, 0.9f),
    },
    Machinima = new DatMachinimaSettings { SelectedAnimation = "room-circle-loop.json" },
    Maps = new DatMapsSettings { Tab = "Export", Directory = @"D:\Levels" },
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
  /// Verifies that a UI section without debug overlay parts (files from older builds) shows every part.
  /// </summary>
  [Fact]
  public void Deserialize_MissingDebugOverlayParts_AllShown()
  {
    // Arrange: A UI section written before the parts existed.
    const string json = """{ "settingsVersion": 1, "ui": { "debugOverlayVisible": true } }""";

    // Act: Read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Every part on.
    Assert.True(result.Ui.DebugOverlayChunkBorders);
    Assert.True(result.Ui.DebugOverlayAreas);
    Assert.True(result.Ui.DebugOverlayReservations);
  }

  /// <summary>
  /// Verifies that debug overlay parts switched off survive a save and a load.
  /// </summary>
  [Fact]
  public void SerializeThenDeserialize_DebugOverlayPartsOff_Kept()
  {
    // Arrange: Settings with every part off.
    DatEditorSettings settings = DatEditorSettings.Default with
    {
      Ui = new DatUiSettings { DebugOverlayChunkBorders = false, DebugOverlayAreas = false, DebugOverlayReservations = false },
    };

    // Act: Write, then read.
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(EditorSettingsSerializer.Serialize(settings));

    // Assert: Every part still off.
    Assert.False(result.Ui.DebugOverlayChunkBorders);
    Assert.False(result.Ui.DebugOverlayAreas);
    Assert.False(result.Ui.DebugOverlayReservations);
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
  /// Verifies that unusable files are rejected.
  /// </summary>
  /// <param name="json">File content.</param>
  [Theory]
  [InlineData("")]
  [InlineData("{ not json")]
  [InlineData("""{ "settingsVersion": 2 }""")]
  [InlineData("""{ "settingsVersion": 1, "levelGen": { "properties": { "difficulty": -1 } } }""")]
  [InlineData("""{ "settingsVersion": 1, "levelGen": { "properties": { "configVersion": 99 } } }""")]
  [InlineData("""{ "settingsVersion": 1, "levelGen": { "configuration": { "graphBuilder": 1 } } }""")]
  [InlineData("""{ "settingsVersion": 1, "levelGen": { "configuration": { "graphBuilder": "Nope" } } }""")]
  [InlineData("""{ "settingsVersion": 1, "levelGen": null }""")]
  [InlineData("""{ "settingsVersion": 1, "ui": null }""")]
  public void Deserialize_InvalidContent_Throws(string json)
  {
    // Act + Assert: Rejected as an argument error.
    Assert.Throws<ArgumentException>(() => EditorSettingsSerializer.Deserialize(json));
  }

  /// <summary>
  /// Verifies that the maps section is written under "maps" and read back.
  /// </summary>
  [Fact]
  public void Maps_TabAndDirectory_WrittenAndRead()
  {
    // Act: Write, then read.
    string json = EditorSettingsSerializer.Serialize(Sample);
    DatEditorSettings result = EditorSettingsSerializer.Deserialize(json);

    // Assert: Camel-case section; same values back.
    Assert.Contains("\"maps\"", json);
    Assert.Contains("\"tab\": \"Export\"", json);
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
