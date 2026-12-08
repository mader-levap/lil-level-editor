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
    Options = DatOptions.Default with { Controls = DatControlsOptions.Default with { MouseSensitivityX = 1.5f, MouseSensitivityY = 0.5f } },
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
}
