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

  [Fact]
  public async Task Forms_TellsValuesAndChoices()
  {
    // Arrange
    _editor.LevelGen.Forms = new LevelGenForms(new DatLevelGenSettings
    {
      Properties = PropMain.Default with { TextSeed = " mordor ", Difficulty = 15, ManyThemes = true },
      Configuration = new DatConfigFormSettings { Active = true, GraphBuilder = EnGraphBuilder.Linear },
    }, CanChange: false);

    // Act
    JsonElement answer = await Ok("forms");

    // Assert
    Assert.False(answer.GetProperty("canChange").GetBoolean());
    Assert.Equal(" mordor ", answer.GetProperty("seed").GetString());
    Assert.False(answer.GetProperty("randomSeed").GetBoolean());
    Assert.Equal(15, answer.GetProperty("difficulty").GetInt32());
    Assert.True(answer.GetProperty("manyThemes").GetBoolean());
    Assert.Equal("Linear", answer.GetProperty("graphBuilder").GetString());
    Assert.Equal([0, 5, 10, 15, 20], answer.GetProperty("difficulties").EnumerateArray().Select(choice => choice.GetProperty("value").GetInt32()));
    Assert.Equal(["auto", .. Enum.GetNames<EnGraphBuilder>()], answer.GetProperty("graphBuilders").EnumerateArray().Select(name => name.GetString()));
    Assert.Empty(_editor.LevelGen.FormChanges);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" ")]
  public async Task Forms_BlankSeedAndNoOverride_RandomAndAuto(string? seed)
  {
    // Arrange: The builder picked last stays in the form that is switched off.
    _editor.LevelGen.Forms = new LevelGenForms(new DatLevelGenSettings
    {
      Properties = PropMain.Default with { TextSeed = seed },
      Configuration = new DatConfigFormSettings { Active = false, GraphBuilder = EnGraphBuilder.Linear },
    }, CanChange: true);

    // Act
    JsonElement answer = await Ok("forms");

    // Assert
    Assert.True(answer.GetProperty("canChange").GetBoolean());
    Assert.True(answer.GetProperty("randomSeed").GetBoolean());
    Assert.False(answer.TryGetProperty("seed", out _));
    Assert.Equal("auto", answer.GetProperty("graphBuilder").GetString());
  }

  [Fact]
  public async Task SetForms_ChangesWhatIsGivenAndAnswersWithNewValues()
  {
    // Act
    JsonElement seed = await Ok("set-forms", ("seed", "7"), ("difficulty", "20"));
    JsonElement random = await Ok("set-forms", ("randomSeed", "true"), ("graphBuilder", "simple"), ("manyThemes", "true"));

    // Assert: No command was given; only the forms changed.
    Assert.Equal([new LevelGenCommandInputs("7", 20), new LevelGenCommandInputs("", null, true, new LevelGenConfigOverrides(EnGraphBuilder.Simple))],
                 _editor.LevelGen.FormChanges);
    Assert.Empty(_editor.LevelGen.Commands);
    Assert.Equal("7", seed.GetProperty("seed").GetString());
    Assert.True(random.GetProperty("randomSeed").GetBoolean());
    Assert.Equal(20, random.GetProperty("difficulty").GetInt32());
    Assert.Equal("Simple", random.GetProperty("graphBuilder").GetString());
  }

  [Theory]
  [InlineData("", "", "at least one parameter")]
  [InlineData("seed", "", "no value")]
  [InlineData("graphBuilder", "Star", "Linear")]
  [InlineData("randomSeed", "maybe", "true or false")]
  public async Task SetForms_BadParameter_ChangesNothing(string name, string value, string message)
  {
    // Act
    InspectResponse response = await _editor.Send(_actions, "set-forms", name.Length == 0 ? [] : [(name, value)]);

    // Assert
    Assert.Equal(InspectResponse.BadRequest, response.StatusCode);
    Assert.Contains(message, response.Json);
    Assert.Empty(_editor.LevelGen.FormChanges);
  }

  [Theory]
  [InlineData(EnLevelGenCommandOutcome.InvalidInputs, InspectResponse.BadRequest)]
  [InlineData(EnLevelGenCommandOutcome.Refused, InspectResponse.Conflict)]
  public async Task SetForms_ControlRefuses_ReasonAndStatusCode(EnLevelGenCommandOutcome outcome, int statusCode)
  {
    // Arrange
    _editor.LevelGen.FormsResult = new LevelGenCommandResult(outcome, "Because.");

    // Act
    InspectResponse response = await _editor.Send(_actions, "set-forms", ("seed", "7"));

    // Assert
    Assert.Equal(statusCode, response.StatusCode);
    Assert.Contains("Because.", response.Json);
  }
}
