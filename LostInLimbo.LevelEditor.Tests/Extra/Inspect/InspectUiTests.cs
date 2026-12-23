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

  /// <summary>
  /// The state of the UI has the open menu page, the dialog and the overlay; reading does nothing else.
  /// </summary>
  [Fact]
  public async Task State_ReportsDialog()
  {
    // Arrange
    _editor.Ui.State = new EditorUiState("Maps", new EditorDialog(4, "Overwrite map", "Replace it?", null, "Overwrite", true), "LevelInfo", false);

    // Act
    InspectResponse answer = await _editor.Send(_actions, "ui/state");

    // Assert: Everything the UI told.
    JsonElement json = JsonDocument.Parse(answer.Json).RootElement;
    Assert.Equal(InspectResponse.Ok, answer.StatusCode);
    Assert.Equal("Maps", json.GetProperty("menu").GetString());
    Assert.Equal(4, json.GetProperty("dialog").GetProperty("id").GetInt32());
    Assert.Equal("Overwrite", json.GetProperty("dialog").GetProperty("confirmText").GetString());
    Assert.Equal("LevelInfo", json.GetProperty("overlay").GetString());
    Assert.Empty(_editor.Ui.Calls);
  }

  /// <summary>
  /// The answer to a dialog is passed on with the dialog's id, so that it cannot hit another dialog.
  /// </summary>
  [Theory]
  [InlineData("confirm", true)]
  [InlineData("CANCEL", false)]
  public async Task Answer_PassedOn(string answer, bool confirm)
  {
    // Act
    InspectResponse response = await _editor.Send(_actions, "dialog/answer", ("id", "4"), ("answer", answer));

    // Assert: Given once, in any case of the word.
    Assert.True(response.StatusCode == InspectResponse.Ok, response.Json);
    Assert.Equal([$"answer 4 {confirm}"], _editor.Ui.Calls);
  }

  /// <summary>
  /// A dialog is answered only with an id and one of the two answers.
  /// </summary>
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

    // Act + Assert: Refused, nothing passed on.
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "dialog/answer", [.. parameters])).StatusCode);
    Assert.Empty(_editor.Ui.Calls);
  }

  /// <summary>
  /// An overlay is shown by its name; "none" closes it.
  /// </summary>
  [Theory]
  [InlineData("LevelInfo", "LevelInfo")]
  [InlineData("machinima", "Machinima")]
  [InlineData("none", "None")]
  public async Task Overlay_ShownByName(string name, string expected)
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "show-overlay", ("overlay", name));

    // Assert: Shown, and told as it is now.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.Equal([$"overlay {expected}"], _editor.Ui.Calls);
    Assert.Equal(expected, JsonDocument.Parse(answer.Json).RootElement.GetProperty("overlay").GetString());
  }

  /// <summary>
  /// A name that is missing or belongs to no overlay is refused.
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("Options")]
  [InlineData("1")]
  public async Task Overlay_UnknownName_NothingDone(string? name)
  {
    // Act: Missing, empty, no overlay, and the number of one.
    InspectResponse answer = await _editor.Send(_actions, "show-overlay", name == null ? [] : [("overlay", name)]);

    // Assert: Refused, nothing shown.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Empty(_editor.Ui.Calls);
  }

  /// <summary>
  /// The main menu is opened on the page that is named.
  /// </summary>
  [Theory]
  [InlineData("main", "Main")]
  [InlineData("Options", "Options")]
  [InlineData("MAPS", "Maps")]
  public async Task OpenMenu_OnThePage(string name, string expected)
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "menu/open", ("page", name));

    // Assert: Opened once, on that page.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.Equal([$"open menu {expected}"], _editor.Ui.Calls);
  }

  /// <summary>
  /// A page that is missing or doesn't exist is refused; "Closed" is a state of the menu, not a page.
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData("Closed")]
  [InlineData("Quit")]
  public async Task OpenMenu_NoPageToOpen_NothingDone(string? name)
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "menu/open", name == null ? [] : [("page", name)]);

    // Assert: Refused, nothing opened.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Empty(_editor.Ui.Calls);
  }

  /// <summary>
  /// When the UI refuses an action, the caller gets a conflict with the UI's reason.
  /// </summary>
  [Fact]
  public async Task Refusal_IsConflictWithReason()
  {
    // Arrange
    _editor.Ui.Refusal = "Not open.";

    // Act
    InspectResponse answer = await _editor.Send(_actions, "menu/close");

    // Assert: The reason is in the answer.
    Assert.Equal(InspectResponse.Conflict, answer.StatusCode);
    Assert.Contains("Not open.", answer.Json);
  }
}
