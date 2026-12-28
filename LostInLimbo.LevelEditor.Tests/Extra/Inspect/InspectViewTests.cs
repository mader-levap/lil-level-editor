using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectView"/> with fake services.
/// </summary>
public sealed class InspectViewTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectViewTests()
  {
    _actions = new InspectActions(new InspectView(_editor.Gate, _editor.Host));
  }

  /// <summary>Everything the area can change, as one comparable value.</summary>
  private (bool, DebugOverlayParts, string, bool, EnSceneLighting, int?) State => (
    _editor.LevelReal.DebugOverlayVisible, _editor.LevelReal.DebugOverlayParts, _editor.LevelReal.SelectedRealizer,
    _editor.RenderingEffects.Effects.ScreenSpaceAmbientOcclusion, _editor.SceneLighting.Lighting, _editor.LevelReal.HeightLimit);

  /// <summary>
  /// The view settings are told together with the possible realizers.
  /// </summary>
  [Fact]
  public async Task View_Describes()
  {
    // Arrange: Two settings not at their defaults.
    _editor.LevelReal.DebugOverlayVisible = true;
    _editor.LevelReal.DebugOverlayParts = new DebugOverlayParts { Areas = false };

    // Act
    InspectResponse answer = await _editor.Send(_actions, "view");

    // Assert: All settings as set, and the names of the realizers.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.Equal("""{"debugOverlay":true,"chunkBorders":true,"areas":false,"reservations":true,"collisions":false,"pois":true""" +
                 ""","realizer":"First","screenSpaceAo":true""" +
                 ""","sceneLighting":"Daylight","height":"all","heightInEffect":"all","realizers":["First","Second one"],"catalog":"debug"}""", answer.Json);
  }

  /// <summary>
  /// Why no level is shown is told as a problem.
  /// </summary>
  [Fact]
  public async Task View_NothingShown_TellsProblem()
  {
    // Arrange
    _editor.LevelReal.Problems = ["First.", "Second."];

    // Act
    InspectResponse answer = await _editor.Send(_actions, "view");

    // Assert
    Assert.Equal("The theme catalog can't be used: First (and 1 more problem).",
                 JsonDocument.Parse(answer.Json).RootElement.GetProperty("problem").GetString());
  }

  /// <summary>Each parameter with the state after the change (of the overlay: the names of the parts that are on); all else is as before.</summary>
  public static TheoryData<string, string, bool, string, string, bool, EnSceneLighting> SingleChanges => new()
  {
    { "debugOverlay", "true", true, "chunkBorders areas reservations pois", "First", true, EnSceneLighting.Daylight },
    { "chunkBorders", "false", false, "areas reservations pois", "First", true, EnSceneLighting.Daylight },
    { "areas", "false", false, "chunkBorders reservations pois", "First", true, EnSceneLighting.Daylight },
    { "reservations", "false", false, "chunkBorders areas pois", "First", true, EnSceneLighting.Daylight },
    { "collisions", "true", false, "chunkBorders areas reservations collisions pois", "First", true, EnSceneLighting.Daylight },
    { "pois", "false", false, "chunkBorders areas reservations", "First", true, EnSceneLighting.Daylight },
    { "realizer", "second ONE", false, "chunkBorders areas reservations pois", "Second one", true, EnSceneLighting.Daylight },
    { "screenSpaceAo", "false", false, "chunkBorders areas reservations pois", "First", false, EnSceneLighting.Daylight },
    { "sceneLighting", "BLOODbox", false, "chunkBorders areas reservations pois", "First", true, EnSceneLighting.Bloodbox },
  };

  /// <summary>
  /// A change of one setting leaves the others alone.
  /// </summary>
  [Theory]
  [MemberData(nameof(SingleChanges))]
  public async Task SetView_OneValue_ChangesOnlyThat(
    string name, string value, bool overlay, string shownParts, string realizer, bool ao, EnSceneLighting lighting)
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-view", (name, value));

    // Assert: The services have it, and the answer is the new state.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    string[] shown = shownParts.Split(' ');
    var parts = new DebugOverlayParts
    {
      ChunkBorders = shown.Contains("chunkBorders"),
      Areas = shown.Contains("areas"),
      Reservations = shown.Contains("reservations"),
      Collisions = shown.Contains("collisions"),
      Pois = shown.Contains("pois"),
    };
    Assert.Equal((overlay, parts, realizer, ao, lighting, null), State);
    Assert.Equal(answer.Json, (await _editor.Send(_actions, "view")).Json);
  }

  /// <summary>
  /// Settings that aren't given keep their values, also when these are not the defaults.
  /// </summary>
  [Fact]
  public async Task SetView_KeepsOtherValues()
  {
    // Arrange: Nothing at its default.
    _editor.LevelReal.DebugOverlayVisible = true;
    _editor.LevelReal.DebugOverlayParts = new DebugOverlayParts
    {
      ChunkBorders = false, Areas = false, Reservations = false, Collisions = true, Pois = false,
    };
    _editor.LevelReal.SelectedRealizer = "Second one";
    _editor.RenderingEffects.Effects = new RenderingEffects { ScreenSpaceAmbientOcclusion = false };
    _editor.SceneLighting.Lighting = EnSceneLighting.Darkbox;
    _editor.LevelReal.HeightLimit = 9; // none of the level's: there is no level
    var before = State;

    // Act: Two different values, so that each one is once not given.
    await _editor.Send(_actions, "set-view", ("debugOverlay", "false"));
    Assert.Equal(before with { Item1 = false }, State);
    await _editor.Send(_actions, "set-view", ("sceneLighting", "Bloodbox"));

    // Assert: Only the two given ones differ.
    Assert.Equal(before with { Item1 = false, Item5 = EnSceneLighting.Bloodbox }, State);
  }

  /// <summary>
  /// A wrong value is refused, and nothing of the request is applied.
  /// </summary>
  [Theory]
  [InlineData("realizer", "Third", "Second one")]
  [InlineData("realizer", "Third", "'debug'")]
  [InlineData("sceneLighting", "dark", "Bloodbox")]
  [InlineData("sceneLighting", "2", "Bloodbox")]
  [InlineData("daylight", "true", "daylight")]
  [InlineData("areas", "", "areas")]
  public async Task SetView_BadValue_NothingChanged(string name, string value, string expectedInMessage)
  {
    // Arrange
    var before = State;

    // Act: Together with a good value.
    InspectResponse answer = await _editor.Send(_actions, "set-view", ("debugOverlay", "true"), (name, value));

    // Assert: Refused as a whole, and the message helps.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Contains(expectedInMessage, JsonDocument.Parse(answer.Json).RootElement.GetProperty("error").GetString());
    Assert.Equal(before, State);
  }

  /// <summary>
  /// The height can be set to every number of the level and to "all"; the answer tells the range and what is in effect.
  /// </summary>
  /// <param name="given">Given value.</param>
  /// <param name="limit">Limit after that.</param>
  /// <param name="expected">Part of the answer.</param>
  [Theory]
  [InlineData("3", 3, "\"height\":\"3\",\"heightInEffect\":\"3\"")]
  [InlineData("-1", -1, "\"height\":\"-1\",\"heightInEffect\":\"-1\"")]
  [InlineData("ALL", null, "\"height\":\"all\",\"heightInEffect\":\"all\"")]
  public async Task SetView_Height_SetsLimit(string given, int? limit, string expected)
  {
    // Arrange
    _editor.LevelReal.Heights = new LevelHeights(-2, 3);
    _editor.LevelReal.HeightLimit = 1;

    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-view", ("height", given));

    // Assert
    Assert.Equal(limit, _editor.LevelReal.HeightLimit);
    Assert.Contains(expected + ",\"heightRange\":{\"min\":-1,\"max\":3}", answer.Json);
  }

  /// <summary>
  /// A number kept from another level is told together with what it means for this one, and stays when something else is changed.
  /// </summary>
  [Fact]
  public async Task SetView_HeightOfOtherLevel_IsKept()
  {
    // Arrange
    _editor.LevelReal.Heights = new LevelHeights(5, 8);
    _editor.LevelReal.HeightLimit = 2;

    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-view", ("debugOverlay", "true"));

    // Assert
    Assert.Equal(2, _editor.LevelReal.HeightLimit);
    Assert.Contains("\"height\":\"2\",\"heightInEffect\":\"6\"", answer.Json);
  }

  /// <summary>
  /// A height the level doesn't have is refused with the possible ones, and nothing of the request is applied. Without a level only "all"
  /// can be set.
  /// </summary>
  /// <param name="hasLevel">Whether there is a level.</param>
  /// <param name="given">Given value.</param>
  /// <param name="expectedInMessage">Part of the message.</param>
  [Theory]
  [InlineData(true, "4", "-1 to 3")]
  [InlineData(true, "-2", "-1 to 3")]
  [InlineData(true, "1.5", "whole number")]
  [InlineData(true, "top", "'all'")]
  [InlineData(true, "", "height")]
  [InlineData(false, "2", "No level")]
  public async Task SetView_BadHeight_NothingChanged(bool hasLevel, string given, string expectedInMessage)
  {
    // Arrange
    if (hasLevel) _editor.LevelReal.Heights = new LevelHeights(-2, 3);
    _editor.LevelReal.HeightLimit = 1;
    var before = State;

    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-view", ("debugOverlay", "true"), ("height", given));

    // Assert
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Contains(expectedInMessage, JsonDocument.Parse(answer.Json).RootElement.GetProperty("error").GetString());
    Assert.Equal(before, State);
    if (!hasLevel) Assert.Equal(InspectResponse.Ok, (await _editor.Send(_actions, "set-view", ("height", "all"))).StatusCode);
  }

  /// <summary>
  /// A request must give at least one setting.
  /// </summary>
  [Fact]
  public async Task SetView_NoValue_IsBadRequest()
  {
    // Act + Assert: Refused, or the caller would believe that something was changed.
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "set-view")).StatusCode);
  }
}
