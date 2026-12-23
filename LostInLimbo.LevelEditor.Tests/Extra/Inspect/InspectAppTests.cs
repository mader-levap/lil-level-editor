using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectApp"/> with a fake editor.
/// </summary>
public sealed class InspectAppTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectAppTests()
  {
    _actions = new InspectActions(new InspectApp(_editor.Gate, _editor.Host));
  }

  /// <summary>
  /// The application is described at any time.
  /// </summary>
  [Fact]
  public async Task Info_DescribesTheApplication()
  {
    // Act: Also possible while a dialog is open.
    _editor.IsModalOpen = true;
    InspectResponse answer = await _editor.Send(_actions, "app-info");

    // Assert: What the host tells, and the editor keeps running.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    JsonElement json = JsonDocument.Parse(answer.Json).RootElement;
    Assert.Equal("1.2.3", json.GetProperty("version").GetString());
    Assert.Equal("Debug", json.GetProperty("build").GetString());
    Assert.Equal(60f, json.GetProperty("fps").GetSingle());
    Assert.Equal((1600, 900), (json.GetProperty("windowWidth").GetInt32(), json.GetProperty("windowHeight").GetInt32()));
    Assert.False(json.GetProperty("minimized").GetBoolean());
    Assert.Equal(0, _editor.Quits);
  }

  /// <summary>
  /// A minimized window can be restored at any time; a window that isn't minimized is reported as a conflict.
  /// </summary>
  [Fact]
  public async Task Restore_OnlyAMinimizedWindow()
  {
    // Arrange: The user can do it at any time, too.
    _editor.IsModalOpen = true;
    _editor.Window.IsMinimized = true;

    // Act + Assert: Restored, and described as it is now.
    InspectResponse answer = await _editor.Send(_actions, "window/restore");
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.False(_editor.Window.IsMinimized);
    Assert.Contains("windowWidth", answer.Json);

    // Act + Assert: Nothing to restore.
    answer = await _editor.Send(_actions, "window/restore");
    Assert.Equal(InspectResponse.Conflict, answer.StatusCode);
    Assert.Contains("not minimized", answer.Json);
  }

  /// <summary>
  /// Quitting begins only after the answer was sent, or the caller would never get it.
  /// </summary>
  [Fact]
  public async Task Quit_OnlyAfterTheAnswer()
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "editor/quit");

    // Assert: The answer is there, and the editor still runs.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.True(JsonDocument.Parse(answer.Json).RootElement.GetProperty("quitting").GetBoolean());
    Assert.Equal(0, _editor.Quits);
    Assert.NotNull(answer.AfterSent);

    // Act: The answer was sent. The user opened a dialog meanwhile, but the caller was told already.
    _editor.IsModalOpen = true;
    Task quitting = answer.AfterSent();
    Assert.Equal(0, _editor.Quits); // on the game thread only
    _editor.Queue.Pump();
    await quitting;

    // Assert: Now it closes.
    Assert.Equal(1, _editor.Quits);
  }

  /// <summary>
  /// A refused request to quit leaves nothing that runs after the answer.
  /// </summary>
  [Fact]
  public async Task Quit_Refused_NothingFollows()
  {
    // Arrange
    _editor.IsModalOpen = true;

    // Act
    InspectResponse answer = await _editor.Send(_actions, "editor/quit");

    // Assert: A conflict, and no work for later.
    Assert.Equal(InspectResponse.Conflict, answer.StatusCode);
    Assert.Null(answer.AfterSent);
  }
}
