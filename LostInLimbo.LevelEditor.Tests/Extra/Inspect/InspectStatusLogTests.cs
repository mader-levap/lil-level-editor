using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectStatusLog"/>.
/// </summary>
public sealed class InspectStatusLogTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler over the fake editor.
  /// </summary>
  public InspectStatusLogTests()
  {
    _actions = new InspectActions(new InspectStatusLog(_editor.Gate, _editor.Host));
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
  /// Fills the log with numbered lines.
  /// </summary>
  /// <param name="count">Number of lines.</param>
  private void Fill(int count)
  {
    for (int line = 1; line <= count; line++) _editor.LevelGen.Lines.Add(new LevelGenLogLine("Info", $"line {line}"));
  }

  /// <summary>
  /// Gets the texts of an answer.
  /// </summary>
  /// <param name="answer">Answer.</param>
  /// <returns>Texts in order.</returns>
  private static IEnumerable<string?> TextsOf(JsonElement answer) =>
    answer.GetProperty("items").EnumerateArray().Select(line => line.GetProperty("text").GetString());

  /// <summary>
  /// The log is read in pages, newest line first; reading doesn't clear it.
  /// </summary>
  [Fact]
  public async Task Log_NewestFirstInPages()
  {
    // Arrange
    Fill(5);

    // Act
    JsonElement first = await Ok("status-log", ("limit", "2"));
    JsonElement last = await Ok("status-log", ("offset", "4"));

    // Assert: The two newest lines, and the oldest at the end.
    Assert.Equal(5, first.GetProperty("total").GetInt32());
    Assert.Equal(["line 5", "line 4"], TextsOf(first));
    Assert.Equal("Info", first.GetProperty("items")[0].GetProperty("severity").GetString());
    Assert.Equal(["line 1"], TextsOf(last));
    Assert.Equal(0, _editor.LevelGen.LogClears);
  }

  /// <summary>
  /// An invalid page is refused.
  /// </summary>
  [Fact]
  public async Task Log_BadPage_IsBadRequest()
  {
    // Act + Assert: Not taken for the first page.
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "status-log", ("offset", "-1"))).StatusCode);
  }

  /// <summary>
  /// The log can be cleared; the answer tells how many lines are gone.
  /// </summary>
  [Fact]
  public async Task Clear_ClearsAndTellsHowMany()
  {
    // Arrange
    Fill(3);

    // Act
    JsonElement answer = await Ok("status-log/clear");

    // Assert: Cleared once, three lines.
    Assert.Equal(3, answer.GetProperty("removed").GetInt32());
    Assert.Equal(1, _editor.LevelGen.LogClears);
  }
}
