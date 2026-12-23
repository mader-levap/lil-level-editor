using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectMachinima"/> with animation files in a temporary folder and a fake player.
/// </summary>
public sealed class InspectMachinimaTests : IDisposable
{
  /// <summary>Two waypoints in one track, 4 seconds.</summary>
  private const string Track =
    """[ { "waypoints": [ { "time": 0, "position": [0, 0, 0], "rotation": [0, 0, 0, 1] }, { "time": 4, "position": [1, 0, 0], "rotation": [0, 0, 0, 1] } ] } ]""";

  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler over a folder with two animations and a broken file. Nothing is selected.
  /// </summary>
  public InspectMachinimaTests()
  {
    _actions = new InspectActions(new InspectMachinima(_editor.Gate, _editor.Host, playerTimeout: TimeSpan.FromMilliseconds(200)));
    Directory.CreateDirectory(_editor.Machinima.FolderPath);
    Write("fly.json", $$"""{ "name": "Fly", "description": "From afar.", "preRollSeconds": 1, "postRollSeconds": 2, "tracks": {{Track}} }""");
    Write("circle.json", $$"""{ "name": "Circle", "loop": true, "tracks": {{Track}} }""");
    Write("broken.json", "{ not json");
    _editor.Machinima.Rescan();
  }

  /// <inheritdoc />
  public void Dispose() => Directory.Delete(_editor.Machinima.FolderPath, recursive: true);

  /// <summary>
  /// Gets the path of a file in the folder.
  /// </summary>
  /// <param name="fileName">File name.</param>
  /// <returns>Path.</returns>
  private string PathOf(string fileName) => Path.Combine(_editor.Machinima.FolderPath, fileName);

  /// <summary>
  /// Writes a file into the folder.
  /// </summary>
  /// <param name="fileName">File name.</param>
  /// <param name="content">Content.</param>
  private void Write(string fileName, string content) => File.WriteAllText(PathOf(fileName), content);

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
  /// Sends a request that must be refused.
  /// </summary>
  /// <param name="statusCode">Expected status code.</param>
  /// <param name="text">Text the message must contain.</param>
  /// <param name="route">Route.</param>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Task that ends when it is checked.</returns>
  private async Task Refused(int statusCode, string text, string route, params (string Name, string Value)[] parameters)
  {
    InspectResponse response = await _editor.Send(_actions, route, parameters);
    Assert.Equal(statusCode, response.StatusCode);
    Assert.Contains(text, JsonDocument.Parse(response.Json).RootElement.GetProperty("error").GetString());
  }

  /// <summary>
  /// Gets the file names of an answer.
  /// </summary>
  /// <param name="answer">Answer.</param>
  /// <returns>File names in order.</returns>
  private static IEnumerable<string?> FilesOf(JsonElement answer) =>
    answer.GetProperty("animations").EnumerateArray().Select(animation => animation.GetProperty("file").GetString());

  #region List and selection

  /// <summary>
  /// The list has the details of every animation, and the reason why a file is unusable.
  /// </summary>
  [Fact]
  public async Task List_TellsAnimationsAndProblems()
  {
    // Act
    JsonElement answer = await Ok("machinima");

    // Assert: The unusable file first, with the reason and nothing else.
    Assert.Equal(["broken.json", "circle.json", "fly.json"], FilesOf(answer));
    JsonElement[] animations = answer.GetProperty("animations").EnumerateArray().ToArray();
    Assert.NotEqual("", animations[0].GetProperty("error").GetString());
    Assert.False(animations[0].TryGetProperty("name", out _));

    // Assert: Details of the others.
    Assert.True(animations[1].GetProperty("loop").GetBoolean());
    Assert.False(animations[1].TryGetProperty("description", out _));
    JsonElement fly = animations[2];
    Assert.False(fly.TryGetProperty("error", out _));
    Assert.Equal(("Fly", "From afar."), (fly.GetProperty("name").GetString(), fly.GetProperty("description").GetString()));
    Assert.False(fly.GetProperty("loop").GetBoolean());
    Assert.Equal((4, 1, 2), (fly.GetProperty("motionSeconds").GetSingle(), fly.GetProperty("preRollSeconds").GetSingle(),
                             fly.GetProperty("postRollSeconds").GetSingle()));
    Assert.Equal((1, 2), (fly.GetProperty("tracks").GetInt32(), fly.GetProperty("waypoints").GetInt32()));

    // Assert: Folder, and nothing selected or playing.
    Assert.Equal(_editor.Machinima.FolderPath, answer.GetProperty("folder").GetString());
    Assert.False(answer.GetProperty("playing").GetBoolean());
    Assert.False(answer.TryGetProperty("selected", out _));
  }

  /// <summary>
  /// New files are found by a refresh, as in the panel, not by reading the list.
  /// </summary>
  [Fact]
  public async Task Refresh_FindsNewFiles_ListAloneDoesNot()
  {
    // Arrange
    Write("new.json", $$"""{ "name": "New", "tracks": {{Track}} }""");

    // Act + Assert: Unknown at first, there after the refresh.
    Assert.DoesNotContain("new.json", FilesOf(await Ok("machinima")));
    Assert.Contains("new.json", FilesOf(await Ok("machinima/refresh")));
  }

  /// <summary>
  /// An animation can be selected by its file name, and deselected.
  /// </summary>
  [Fact]
  public async Task Select_AndDeselect()
  {
    // Act + Assert: Case is ignored, the answer has the real name; an unusable file can be selected, as in the panel.
    Assert.Equal("fly.json", (await Ok("machinima/select", ("file", "FLY.json"))).GetProperty("selected").GetString());
    Assert.Equal("broken.json", (await Ok("machinima/select", ("file", "broken.json"))).GetProperty("selected").GetString());
    Assert.False((await Ok("machinima/select", ("deselect", "true"))).TryGetProperty("selected", out _));
    Assert.Null(_editor.Machinima.SelectedFileName);
  }

  /// <summary>
  /// A request that names no listed file, or not exactly one action, keeps the selection.
  /// </summary>
  [Fact]
  public async Task Select_BadRequest_KeepsSelection()
  {
    // Arrange
    _editor.Machinima.Select("fly.json");

    // Act + Assert: Refused with a message that helps.
    await Refused(InspectResponse.NotFound, "no animation 'none.json'", "machinima/select", ("file", "none.json"));
    await Refused(InspectResponse.BadRequest, "without folders", "machinima/select", ("file", "fly"));
    await Refused(InspectResponse.BadRequest, "either", "machinima/select");
    await Refused(InspectResponse.BadRequest, "either", "machinima/select", ("deselect", "false"));
    await Refused(InspectResponse.BadRequest, "either", "machinima/select", ("file", "fly.json"), ("deselect", "true"));
    Assert.Equal("fly.json", _editor.Machinima.SelectedFileName);
  }

  #endregion

  #region Playback

  /// <summary>
  /// The answers to play and stop come when the player has followed.
  /// </summary>
  [Fact]
  public async Task PlayAndStop_AnswerOnceThePlayerFollowed()
  {
    // Arrange: A player that takes a few frames.
    _editor.Machinima.Select("circle.json");
    _editor.PlayerDelay = 5;

    // Act + Assert: Playing, then stopped, both in the answer and in fact.
    Assert.True((await Ok("machinima/play")).GetProperty("playing").GetBoolean());
    Assert.True(_editor.IsPlaying);
    Assert.False((await Ok("machinima/stop")).GetProperty("playing").GetBoolean());
    Assert.False(_editor.IsPlaying);
  }

  /// <summary>
  /// Without a usable selected animation, playing is refused.
  /// </summary>
  [Fact]
  public async Task Play_NothingUsableSelected_IsConflict()
  {
    // Act + Assert: First nothing is selected, then a broken file.
    await Refused(InspectResponse.Conflict, "No animation is selected", "machinima/play");
    _editor.Machinima.Select("broken.json");
    await Refused(InspectResponse.Conflict, "'broken.json' is not a usable animation: ", "machinima/play");
    Assert.False(_editor.Playback.IsPlayRequested);
  }

  /// <summary>
  /// While a machinima plays, another start is refused, and the message tells how to stop.
  /// </summary>
  [Fact]
  public async Task Play_AlreadyPlaying_TellsTheWayOut()
  {
    // Arrange
    _editor.Machinima.Select("circle.json");
    _editor.IsPlaying = true;

    // Act + Assert: Neither played again nor replaced.
    await Refused(InspectResponse.Conflict, "machinima/stop", "machinima/play");
    Assert.False(_editor.Playback.IsPlayRequested);
  }

  /// <summary>
  /// A request to play that no player follows is taken back.
  /// </summary>
  [Fact]
  public async Task Play_PlayerDoesNotReact_RequestTakenBack()
  {
    // Arrange
    _editor.Machinima.Select("fly.json");
    _editor.HasPlayer = false;

    // Act + Assert: Nothing may start long after the answer.
    await Refused(InspectResponse.Unavailable, "does not react", "machinima/play");
    Assert.False(_editor.Playback.IsPlayRequested);
  }

  /// <summary>
  /// Stopping while nothing plays is a conflict.
  /// </summary>
  [Fact]
  public async Task Stop_NothingPlays_IsConflict()
  {
    // Act + Assert: Refused with the reason.
    await Refused(InspectResponse.Conflict, "No machinima plays", "machinima/stop");
  }

  #endregion

  #region Delete

  /// <summary>
  /// Deleting removes one file, keeps the selection of another one, and is reported to the user.
  /// </summary>
  [Fact]
  public async Task Delete_RemovesOnlyThatFileAndTellsTheUser()
  {
    // Arrange: The selected one is another.
    _editor.Machinima.Select("circle.json");

    // Act
    JsonElement answer = await Ok("machinima/delete", ("file", "Fly.json"));

    // Assert: Gone from the list and the folder, everything else kept, reported with its path.
    Assert.Equal(["broken.json", "circle.json"], FilesOf(answer));
    Assert.Equal("circle.json", answer.GetProperty("selected").GetString());
    Assert.Equal(["broken.json", "circle.json"], Directory.GetFiles(_editor.Machinima.FolderPath).Select(Path.GetFileName).Order());
    Assert.Equal([PathOf("fly.json")], _editor.LevelGen.Deletions);
  }

  /// <summary>
  /// Only a file of the list can be deleted: no other path, no other file type and no pattern.
  /// </summary>
  [Theory]
  [InlineData(@"..\outside.json", InspectResponse.BadRequest)]
  [InlineData(@"sub/inside.json", InspectResponse.BadRequest)]
  [InlineData(@"C:\outside.json", InspectResponse.BadRequest)]
  [InlineData("notes.txt", InspectResponse.BadRequest)]
  [InlineData("*.json", InspectResponse.BadRequest)]
  [InlineData("", InspectResponse.BadRequest)]
  [InlineData("unlisted.json", InspectResponse.NotFound)]
  public async Task Delete_NotAListedAnimation_DeletesNothing(string file, int statusCode)
  {
    // Arrange: Files that some of the names would hit.
    Directory.CreateDirectory(PathOf("sub"));
    Write(@"sub\inside.json", "");
    Write("notes.txt", "");
    Write("unlisted.json", ""); // not there when the folder was scanned
    int before = Directory.GetFiles(_editor.Machinima.FolderPath, "*", SearchOption.AllDirectories).Length;

    // Act + Assert: Refused, all files still there, nothing reported.
    await Refused(statusCode, "file", "machinima/delete", ("file", file));
    Assert.Equal(before, Directory.GetFiles(_editor.Machinima.FolderPath, "*", SearchOption.AllDirectories).Length);
    Assert.Empty(_editor.LevelGen.Deletions);
  }

  /// <summary>
  /// Without a file name nothing is deleted.
  /// </summary>
  [Fact]
  public async Task Delete_WithoutFile_IsBadRequest()
  {
    // Act + Assert: Refused with the name of the missing parameter.
    await Refused(InspectResponse.BadRequest, "'file' is required", "machinima/delete");
  }

  /// <summary>
  /// A file that cannot be deleted is a conflict and isn't reported as deleted.
  /// </summary>
  [Fact]
  public async Task Delete_FileInUse_IsConflictAndNotReported()
  {
    // Arrange: Another program has the file open.
    using FileStream open = new(PathOf("fly.json"), FileMode.Open, FileAccess.Read, FileShare.None);

    // Act + Assert: Refused, the file is kept.
    await Refused(InspectResponse.Conflict, "could not be deleted", "machinima/delete", ("file", "fly.json"));
    Assert.True(File.Exists(PathOf("fly.json")));
    Assert.Empty(_editor.LevelGen.Deletions);
  }

  #endregion
}
