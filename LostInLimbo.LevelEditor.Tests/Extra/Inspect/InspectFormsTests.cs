using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectForms"/>.
/// </summary>
public sealed class InspectFormsTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler over the fake editor.
  /// </summary>
  public InspectFormsTests()
  {
    _actions = new InspectActions(new InspectForms(_editor.Gate, _editor.Host));
  }

  /// <summary>
  /// Sends a request that must succeed.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Answer as JSON.</returns>
  private async Task<JsonElement> Ok(string route, params (string Name, string Value)[] parameters)
  {
    InspectResponse response = await _editor.Send(_actions, route, parameters);
    Assert.True(response.StatusCode == InspectResponse.Ok, response.Json);
    return JsonDocument.Parse(response.Json).RootElement;
  }

  /// <summary>
  /// The values of the generation forms are told together with the possible ones; reading changes nothing.
  /// </summary>
  [Fact]
  public async Task Forms_TellsValuesAndChoices()
  {
    // Arrange
    _editor.LevelGen.Forms = new LevelGenForms(new DatLevelGenSettings
    {
      Catalog = "two",
      Properties = PropMain.Default with { TextSeed = " mordor ", Difficulty = 15, ManyThemes = true },
      Configuration = new DatConfigFormSettings { Active = true, GraphBuilder = EnGraphBuilder.Linear },
      Start = new DatStartFormSettings { Builder = "third", Size = "4 x", Graph = EnStartGraph.No },
    }, CanChange: false, FakeLevelGenControl.Catalogs, new StartFormChoices(["third"], ["t"], ["s"], ["z", "y"]));

    // Act
    JsonElement answer = await Ok("forms");

    // Assert: Values as in the forms, the seed with its spaces, and all choices.
    Assert.False(answer.GetProperty("canChange").GetBoolean());
    Assert.Equal(" mordor ", answer.GetProperty("seed").GetString());
    Assert.False(answer.GetProperty("randomSeed").GetBoolean());
    Assert.Equal(15, answer.GetProperty("difficulty").GetInt32());
    Assert.True(answer.GetProperty("manyThemes").GetBoolean());
    Assert.True(answer.GetProperty("overrideActive").GetBoolean());
    Assert.Equal("Linear", answer.GetProperty("graphBuilder").GetString());
    Assert.Equal("two", answer.GetProperty("catalog").GetString());
    Assert.Equal(["one", "two"], answer.GetProperty("catalogs").EnumerateArray().Select(choice => choice.GetProperty("id").GetString()));
    Assert.Equal([0, 5, 10, 15, 20], answer.GetProperty("difficulties").EnumerateArray().Select(choice => choice.GetProperty("value").GetInt32()));
    Assert.Equal(["auto", .. Enum.GetNames<EnGraphBuilder>()], answer.GetProperty("graphBuilders").EnumerateArray().Select(name => name.GetString()));
    Assert.Empty(_editor.LevelGen.FormChanges);

    // Assert: The start under the names that change it; what is left to the library is "auto".
    foreach ((string name, string value) in new[]
    {
      ("startBuilder", "third"), ("startSize", "4 x"), ("startTheme", "auto"), ("startSubtheme", "auto"), ("startZone", "auto"), ("startTags", "auto"), ("startGraph", "no"),
    }) Assert.True(value == answer.GetProperty(name).GetString(), name);
    foreach ((string name, string[] choices) in new (string, string[])[]
    {
      ("startBuilders", ["auto", "third"]), ("startThemes", ["auto", "t"]), ("startSubthemes", ["auto", "s"]), ("startZones", ["auto", "z", "y"]),
      ("startGraphs", ["auto", "yes", "no"]),
    }) Assert.Equal(choices, answer.GetProperty(name).EnumerateArray().Select(choice => choice.GetString()));
  }

  /// <summary>
  /// Each value of what the map starts with arrives as its own; "auto" sets it back, and what isn't given stays.
  /// </summary>
  [Fact]
  public async Task SetForms_Start_ArrivesAsGiven()
  {
    // Act
    JsonElement all = await Ok("set-forms", ("startBuilder", "second"), ("startSize", "4 x 7 x 3"), ("startTheme", "t"), ("startSubtheme", "s"),
                               ("startZone", "z"), ("startTags", "m.washing, m.grand"), ("startGraph", "YES"));
    JsonElement back = await Ok("set-forms", ("startTheme", "Auto"), ("startGraph", "auto"));
    await Ok("set-forms", ("seed", "7"));
    JsonElement off = await Ok("set-forms", ("overrideActive", "false"));

    // Assert
    Assert.Equal(
    [
      new LevelGenCommandInputs(Start: new LevelGenStartInputs("second", "4 x 7 x 3", "t", "s", "z", "m.washing, m.grand", EnStartGraph.Yes)),
      new LevelGenCommandInputs(Start: new LevelGenStartInputs(Theme: "", Graph: EnStartGraph.Automatic)),
      new LevelGenCommandInputs("7"),
      new LevelGenCommandInputs(OverrideActive: false),
    ], _editor.LevelGen.FormChanges);
    Assert.True(all.GetProperty("overrideActive").GetBoolean());
    Assert.Equal((false, "z"), (off.GetProperty("overrideActive").GetBoolean(), off.GetProperty("startZone").GetString()));
    Assert.Equal(("t", "yes"), (all.GetProperty("startTheme").GetString(), all.GetProperty("startGraph").GetString()));
    Assert.Equal(("auto", "auto", "z"), (back.GetProperty("startTheme").GetString(), back.GetProperty("startGraph").GetString(), back.GetProperty("startZone").GetString()));
  }

  /// <summary>
  /// A blank seed means a random one. Values in a form that is switched off are told, and that it is off.
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" ")]
  public async Task Forms_BlankSeedAndOverrideOff_ToldAsTheyAre(string? seed)
  {
    // Arrange
    _editor.LevelGen.Forms = new LevelGenForms(new DatLevelGenSettings
    {
      Properties = PropMain.Default with { TextSeed = seed },
      Configuration = new DatConfigFormSettings { Active = false, GraphBuilder = EnGraphBuilder.Linear },
    }, CanChange: true, [], new StartFormChoices(["third"], [], [], []));

    // Act
    JsonElement answer = await Ok("forms");

    // Assert: No blank text for the seed.
    Assert.True(answer.GetProperty("canChange").GetBoolean());
    Assert.True(answer.GetProperty("randomSeed").GetBoolean());
    Assert.False(answer.TryGetProperty("seed", out _));
    Assert.False(answer.GetProperty("overrideActive").GetBoolean());
    Assert.Equal("Linear", answer.GetProperty("graphBuilder").GetString());
  }

  /// <summary>
  /// Only given values change, and each answer has the forms as they are now.
  /// </summary>
  [Fact]
  public async Task SetForms_ChangesWhatIsGivenAndAnswersWithNewValues()
  {
    // Act
    JsonElement seed = await Ok("set-forms", ("seed", "7"), ("difficulty", "20"));
    JsonElement random = await Ok("set-forms", ("randomSeed", "true"), ("graphBuilder", "simple"), ("manyThemes", "true"), ("catalog", "two"));

    // Assert: No command was given; only the forms changed.
    Assert.Equal([new LevelGenCommandInputs("7", 20), new LevelGenCommandInputs("", null, true, new LevelGenConfigOverrides(EnGraphBuilder.Simple), "two")],
                 _editor.LevelGen.FormChanges);
    Assert.Empty(_editor.LevelGen.Commands);
    Assert.Equal("7", seed.GetProperty("seed").GetString());
    Assert.True(random.GetProperty("randomSeed").GetBoolean());
    Assert.Equal(20, random.GetProperty("difficulty").GetInt32());
    Assert.Equal("Simple", random.GetProperty("graphBuilder").GetString());
    Assert.Equal("two", random.GetProperty("catalog").GetString());
  }

  /// <summary>
  /// A wrong value, or none at all, is refused with a message that helps.
  /// </summary>
  [Theory]
  [InlineData("", "", "at least one parameter")]
  [InlineData("seed", "", "no value")]
  [InlineData("graphBuilder", "Star", "Linear")]
  [InlineData("randomSeed", "maybe", "true or false")]
  [InlineData("overrideActive", "maybe", "true or false")]
  [InlineData("startGraph", "maybe", "auto, yes, no")]
  [InlineData("startSize", "", "no value")]
  public async Task SetForms_BadParameter_ChangesNothing(string name, string value, string message)
  {
    // Act
    InspectResponse response = await _editor.Send(_actions, "set-forms", name.Length == 0 ? [] : [(name, value)]);

    // Assert: Refused, forms untouched.
    Assert.Equal(InspectResponse.BadRequest, response.StatusCode);
    Assert.Contains(message, response.Json);
    Assert.Empty(_editor.LevelGen.FormChanges);
  }

  /// <summary>
  /// When the control doesn't accept the values, the caller gets its reason and a matching status code.
  /// </summary>
  [Theory]
  [InlineData(EnLevelGenCommandOutcome.InvalidInputs, InspectResponse.BadRequest)]
  [InlineData(EnLevelGenCommandOutcome.Refused, InspectResponse.Conflict)]
  public async Task SetForms_ControlRefuses_ReasonAndStatusCode(EnLevelGenCommandOutcome outcome, int statusCode)
  {
    // Arrange
    _editor.LevelGen.FormsResult = new LevelGenCommandResult(outcome, "Because.");

    // Act
    InspectResponse response = await _editor.Send(_actions, "set-forms", ("seed", "7"));

    // Assert: The control's reason, not a general one.
    Assert.Equal(statusCode, response.StatusCode);
    Assert.Contains("Because.", response.Json);
  }
}
