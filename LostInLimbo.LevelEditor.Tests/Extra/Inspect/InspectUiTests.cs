using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Ui.Main;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectUi"/> with a fake UI.
/// </summary>
public sealed class InspectUiTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectUiTests()
  {
    _actions = new InspectActions(new InspectUi(_editor.Gate, _editor.Host));
  }

  [Fact]
  public async Task State_ReportsDialog()
  {
    // Arrange
    _editor.Ui.State = new EditorUiState("Maps", new EditorDialog(4, "Overwrite map", "Replace it?", null, "Overwrite", true), "LevelInfo", false);

    // Act
    InspectResponse answer = await _editor.Send(_actions, "ui/state");

    // Assert
    JsonElement json = JsonDocument.Parse(answer.Json).RootElement;
    Assert.Equal(InspectResponse.Ok, answer.StatusCode);
    Assert.Equal("Maps", json.GetProperty("menu").GetString());
    Assert.Equal(4, json.GetProperty("dialog").GetProperty("id").GetInt32());
    Assert.Equal("Overwrite", json.GetProperty("dialog").GetProperty("confirmText").GetString());
    Assert.Equal("LevelInfo", json.GetProperty("overlay").GetString());
    Assert.Empty(_editor.Ui.Calls);
  }

  [Theory]
  [InlineData("confirm", true)]
  [InlineData("CANCEL", false)]
  public async Task Answer_PassedOn(string answer, bool confirm)
  {
    // Act
    InspectResponse response = await _editor.Send(_actions, "dialog/answer", ("id", "4"), ("answer", answer));

    // Assert
    Assert.True(response.StatusCode == InspectResponse.Ok, response.Json);
    Assert.Equal([$"answer 4 {confirm}"], _editor.Ui.Calls);
  }

  [Theory]
  [InlineData("4", null)]
  [InlineData("4", "yes")]
  [InlineData(null, "confirm")]
  public async Task Answer_BadParameters_NothingDone(string? id, string? answer)
  {
    // Arrange
    var parameters = new List<(string, string)>();
    if (id != null) parameters.Add(("id", id));
    if (answer != null) parameters.Add(("answer", answer));

    // Act + Assert
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "dialog/answer", [.. parameters])).StatusCode);
    Assert.Empty(_editor.Ui.Calls);
  }

  [Fact]
  public async Task Refusal_IsConflictWithReason()
  {
    // Arrange
    _editor.Ui.Refusal = "Not open.";

    // Act
    InspectResponse answer = await _editor.Send(_actions, "menu/close");

    // Assert
    Assert.Equal(InspectResponse.Conflict, answer.StatusCode);
    Assert.Contains("Not open.", answer.Json);
  }
}
