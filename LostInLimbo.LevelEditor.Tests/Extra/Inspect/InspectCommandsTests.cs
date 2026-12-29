using System.Diagnostics;
using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectCommands"/> with a fake control; the test pumps the game thread queue itself.
/// </summary>
public sealed class InspectCommandsTests : IDisposable
{
  /// <summary>Times short enough for tests.</summary>
  private static readonly InspectCommandTiming Timing =
    new(Poll: TimeSpan.FromMilliseconds(1), Settle: TimeSpan.FromMilliseconds(100));

  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Fake control.</summary>
  private FakeLevelGenControl Control => _editor.LevelGen;

  /// <summary>Generation state the answers report.</summary>
  private readonly FakeLevelGenService _levelGen = new();

  /// <summary>Shutdown signal.</summary>
  private readonly CancellationTokenSource _stopping = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _commands;

  /// <summary>
  /// Creates the handler over the fakes. A start or step makes the service run, as the real one does.
  /// </summary>
  public InspectCommandsTests()
  {
    Control.OnCommand = command =>
    {
      if (command is EnLevelGenCommand.Start or EnLevelGenCommand.Step) _levelGen.Start(LostInLimbo.LevelGen.Data.Prop.PropMain.Default);
      return LevelGenCommandResult.Accepted;
    };
    _commands = Commands(Timing);
  }

  /// <inheritdoc />
  public void Dispose() => _stopping.Dispose();

  /// <summary>
  /// Creates a handler over the fakes.
  /// </summary>
  /// <param name="timing">Waiting times.</param>
  /// <returns>Handler.</returns>
  private InspectActions Commands(InspectCommandTiming timing) =>
    new(new InspectCommands(_editor.Gate, () => InspectSnapshot.Take(_levelGen, null), _editor.Host, timing));

  /// <summary>
  /// Sends a request without pumping.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Running request.</returns>
  private Task<InspectResponse> Send(string route, params (string Name, string Value)[] parameters) => _commands.HandleAsync(
    InspectRequest.Create(route, parameters.Select(pair => new KeyValuePair<string, string>(pair.Name, pair.Value))), _stopping.Token);

  /// <summary>
  /// Pumps frames until a request is answered.
  /// </summary>
  /// <param name="request">Running request.</param>
  /// <param name="onFrame">Called after each frame; null for nothing.</param>
  /// <returns>Answer.</returns>
  private Task<InspectResponse> Pump(Task<InspectResponse> request, Action? onFrame = null) => _editor.Pump(request, onFrame);

  /// <summary>
  /// Checks that a request succeeded.
  /// </summary>
  /// <param name="response">Answer.</param>
  /// <returns>Answer as JSON.</returns>
  private static JsonElement Ok(InspectResponse response)
  {
    Assert.True(response.StatusCode == InspectResponse.Ok, response.Json);
    return JsonDocument.Parse(response.Json).RootElement;
  }

  /// <summary>
  /// Checks that a request failed and gave no command.
  /// </summary>
  /// <param name="response">Answer.</param>
  /// <param name="statusCode">Expected status code.</param>
  /// <param name="text">Text the message must contain.</param>
  private void Refused(InspectResponse response, int statusCode, string text)
  {
    Assert.Equal(statusCode, response.StatusCode);
    Assert.Contains(text, JsonDocument.Parse(response.Json).RootElement.GetProperty("error").GetString());
    Assert.Empty(Control.Commands);
    Assert.Empty(Control.Imports);
  }

  #region Parameters

  /// <summary>
  /// Every generation route gives its own command, once, and answers with the status and the new lines of the log.
  /// </summary>
  [Theory]
  [InlineData("generation/start", EnLevelGenCommand.Start)]
  [InlineData("generation/step", EnLevelGenCommand.Step)]
  [InlineData("generation/pause", EnLevelGenCommand.Pause)]
  [InlineData("generation/stop", EnLevelGenCommand.Stop)]
  [InlineData("generation/clear", EnLevelGenCommand.Clear)]
  [InlineData("generation/next", EnLevelGenCommand.Next)]
  [InlineData("generation/loop?on=true", EnLevelGenCommand.LoopOn)]
  [InlineData("generation/loop?on=false", EnLevelGenCommand.LoopOff)]
  public async Task Route_GivesItsCommand(string address, EnLevelGenCommand expected)
  {
    // Arrange
    string[] parts = address.Split('?', '=');
    (string, string)[] parameters = parts.Length == 3 ? [(parts[1], parts[2])] : [];

    // Act
    JsonElement answer = Ok(await Pump(Send(parts[0], parameters)));

    // Assert: The command once, nothing changed in the forms, its log line and the status in the answer.
    Assert.Equal([expected], Control.Commands);
    Assert.True(Control.LastInputs?.IsEmpty ?? true);
    Assert.Equal(expected.ToString(), Assert.Single(answer.GetProperty("log").EnumerateArray()).GetProperty("text").GetString());
    Assert.True(answer.GetProperty("settled").GetBoolean());
    Assert.True(answer.GetProperty("status").TryGetProperty("result", out _));
    Assert.False(answer.TryGetProperty("followUp", out _));
    Assert.False(Control.HasListeners, "The handler must stop listening to the log.");
  }

  /// <summary>
  /// All inputs of a start reach the control as they were given.
  /// </summary>
  [Fact]
  public async Task Inputs_AllGiven_ReachTheControl()
  {
    // Act: Spaces are part of a seed; names ignore case.
    Ok(await Pump(Send("generation/start", ("seed", " mordor "), ("difficulty", "15"), ("manythemes", "true"), ("graphBuilder", "linear"),
                              ("startBuilder", "second"), ("startZone", "auto"), ("overrideActive", "true"))));

    // Assert: Every input, the seed with its spaces.
    Assert.Equal(new LevelGenCommandInputs(" mordor ", 15, true, new LevelGenConfigOverrides(EnGraphBuilder.Linear),
                                           Start: new LevelGenStartInputs("second", Zone: ""), OverrideActive: true), Control.LastInputs);
  }

  /// <summary>
  /// A random seed is a blank seed text, which is how the form asks for one.
  /// </summary>
  [Theory]
  [InlineData("generation/start")]
  [InlineData("generation/step")]
  public async Task Inputs_RandomSeed_IsBlankSeed(string route)
  {
    // Act
    Ok(await Pump(Send(route, ("randomSeed", "true"))));

    // Assert: Blank, not "keep".
    Assert.Equal(new LevelGenCommandInputs(Seed: ""), Control.LastInputs);
  }

  /// <summary>
  /// A seed and a random seed contradict each other.
  /// </summary>
  [Fact]
  public async Task Inputs_RandomSeedAndSeed_IsBadRequest()
  {
    // Act + Assert: Refused with the reason, nothing done.
    Refused(await Pump(Send("generation/start", ("seed", "a"), ("randomSeed", "true"))), InspectResponse.BadRequest, "not both");
  }

  /// <summary>
  /// The graph builder "auto" leaves the choice to the library.
  /// </summary>
  [Fact]
  public async Task Inputs_AutoGraphBuilder_IsNoOverride()
  {
    // Act
    Ok(await Pump(Send("generation/loop", ("on", "1"), ("graphBuilder", "auto"))));

    // Assert: An override that says "none", not a missing one, which would keep the value of the form.
    Assert.Equal(new LevelGenCommandInputs(Overrides: LevelGenConfigOverrides.None), Control.LastInputs);
  }

  /// <summary>
  /// Unknown, missing, misplaced and wrong parameters are refused with a message that helps.
  /// </summary>
  [Theory]
  [InlineData("generation/start", "graphBuilder", "1", "graphBuilder")]
  [InlineData("generation/start", "graphBuilder", "Star", "Linear")]
  [InlineData("generation/start", "difficulty", "hard", "integer")]
  [InlineData("generation/start", "manyThemes", "maybe", "true or false")]
  [InlineData("generation/start", "then", "clear", "'pause' or 'stop'")]
  [InlineData("generation/start", "afterMs", "5", "needs 'then'")]
  [InlineData("generation/start", "dificulty", "5", "Unknown parameter 'dificulty'")]
  [InlineData("generation/step", "then", "pause", "Unknown parameter 'then'")]
  [InlineData("generation/stop", "seed", "x", "Unknown parameter 'seed'")]
  [InlineData("generation/clear", "wait", "true", "no parameters")]
  [InlineData("generation/start", "seed", " ", "'seed' has no value")]
  [InlineData("generation/next", "seed", "x", "Unknown parameter 'seed'")]
  [InlineData("generation/loop", "randomSeed", "true", "Unknown parameter 'randomSeed'")]
  [InlineData("generation/loop", "seed", "x", "'on' is required")]
  [InlineData("import", "path", "a.lilmap", "absolute")]
  public async Task BadParameter_IsBadRequest(string route, string name, string value, string message)
  {
    // Act + Assert: Refused with the reason, nothing done.
    Refused(await Pump(Send(route, (name, value))), InspectResponse.BadRequest, message);
  }

  /// <summary>
  /// The delay of a follow-up command is limited.
  /// </summary>
  [Theory]
  [InlineData("-1")]
  [InlineData("5001")]
  public async Task FollowUpDelay_OutOfRange_IsBadRequest(string delay)
  {
    // Act + Assert: Refused, and the message tells the limit.
    Refused(await Pump(Send("generation/start", ("then", "stop"), ("afterMs", delay))), InspectResponse.BadRequest, "5000");
  }

  /// <summary>
  /// When the control doesn't accept a command, the caller gets its reason and a matching status code.
  /// </summary>
  [Theory]
  [InlineData(EnLevelGenCommandOutcome.InvalidInputs, InspectResponse.BadRequest)]
  [InlineData(EnLevelGenCommandOutcome.Refused, InspectResponse.Conflict)]
  public async Task ControlRefuses_ReasonAndStatusCode(EnLevelGenCommandOutcome outcome, int statusCode)
  {
    // Arrange
    Control.OnCommand = _ => new LevelGenCommandResult(outcome, "Because.");

    // Act
    InspectResponse response = await Pump(Send("generation/start"));

    // Assert: The control's reason, not a general one.
    Assert.Equal(statusCode, response.StatusCode);
    Assert.Contains("Because.", response.Json);
    Assert.False(Control.HasListeners, "The handler must stop listening to the log.");
  }

  #endregion

  #region Editor state

  /// <summary>
  /// Until the UI exists, commands are refused.
  /// </summary>
  [Fact]
  public async Task NoUiYet_IsUnavailable()
  {
    // Arrange
    _editor.HasUi = false;

    // Act + Assert: The caller learns that the editor is still loading.
    Refused(await Pump(Send("generation/start")), InspectResponse.Unavailable, "loading");
  }

  /// <summary>
  /// While a machinima plays, neither commands nor imports are possible.
  /// </summary>
  [Theory]
  [InlineData("generation/start")]
  [InlineData("import")]
  public async Task MachinimaPlays_IsConflict(string route)
  {
    // Arrange
    _editor.IsPlaying = true;
    (string, string)[] parameters = route == "import" ? [("path", @"C:\a.lilmap")] : [];

    // Act + Assert: Refused with the reason, nothing done.
    Refused(await Pump(Send(route, parameters)), InspectResponse.Conflict, "machinima");
  }

  /// <summary>
  /// Closing the editor ends requests that still wait.
  /// </summary>
  [Fact]
  public async Task Shutdown_EndsWaitingRequest()
  {
    // Arrange: A request that waits for a run.
    Control.IsSettled = false;
    Task<InspectResponse> request = Send("generation/start");
    _editor.Queue.Pump();

    // Act
    await _stopping.CancelAsync();
    _editor.Queue.Close();

    // Assert: Ends at once with an exception the server knows as shutdown.
    Exception exception = await Assert.ThrowsAnyAsync<Exception>(() => request);
    Assert.True(exception is OperationCanceledException or ObjectDisposedException, exception.ToString());
    Assert.False(Control.HasListeners, "The handler must stop listening to the log.");
  }

  #endregion

  #region Waiting

  /// <summary>
  /// The answer comes when the run has ended and the level is drawn, with what was logged meanwhile.
  /// </summary>
  [Fact]
  public async Task Wait_AnswersOnceSettled_WithLaterLogLines()
  {
    // Arrange: The run ends after a few frames. The long wait keeps a busy computer from ending it first.
    Control.IsSettled = false;
    InspectActions commands = Commands(Timing with { Settle = TimeSpan.FromSeconds(30) });
    int frames = 0;

    // Act
    JsonElement answer = Ok(await Pump(commands.HandleAsync(InspectRequest.Create("generation/start"), _stopping.Token), () =>
    {
      if (++frames != 5) return;
      _levelGen.SetResult(EnGenResult.Finished);
      Control.Log("Outcome");
      Control.IsSettled = true;
    }));

    // Assert: The outcome, and both log lines.
    Assert.True(answer.GetProperty("settled").GetBoolean());
    Assert.Equal("Finished", answer.GetProperty("status").GetProperty("result").GetString());
    Assert.Equal(["Start", "Outcome"], answer.GetProperty("log").EnumerateArray().Select(line => line.GetProperty("text").GetString()));
  }

  /// <summary>
  /// A run that takes longer than the wait is reported as still running.
  /// </summary>
  [Fact]
  public async Task Wait_RunTakesTooLong_AnswersStillRunning()
  {
    // Arrange
    Control.IsSettled = false;

    // Act
    JsonElement answer = Ok(await Pump(Send("generation/start")));

    // Assert: No error; the caller sees that it goes on.
    Assert.False(answer.GetProperty("settled").GetBoolean());
    Assert.Equal("Running", answer.GetProperty("status").GetProperty("result").GetString());
  }

  /// <summary>
  /// Creates a handler that gives up on the game thread quickly.
  /// </summary>
  /// <param name="settle">Longest wait for a command to finish.</param>
  /// <returns>Handler.</returns>
  private InspectActions ImpatientCommands(TimeSpan settle) => new(new InspectCommands(
    new InspectGate(_editor.Queue, _editor.Host, TimeSpan.FromMilliseconds(100)), () => InspectSnapshot.Take(_levelGen, null), _editor.Host,
    Timing with { Settle = settle }));

  /// <summary>
  /// A long frame while the level is drawn doesn't end the wait: only the command itself has to be taken quickly.
  /// </summary>
  [Fact]
  public async Task Wait_GameThreadStalls_GoesOnWaiting()
  {
    // Arrange: The command is accepted, then a big level is drawn: no frame for a while.
    Control.IsSettled = false;
    Task<InspectResponse> request = ImpatientCommands(TimeSpan.FromSeconds(30)).HandleAsync(InspectRequest.Create("generation/start"), _stopping.Token);
    _editor.Queue.Pump();
    await Task.Delay(400);

    // Act: Drawn.
    _levelGen.SetResult(EnGenResult.Finished);
    Control.IsSettled = true;
    JsonElement answer = Ok(await Pump(request));

    // Assert: The caller learns how it ended, not that the editor was slow.
    Assert.True(answer.GetProperty("settled").GetBoolean());
    Assert.Equal([EnLevelGenCommand.Start], Control.Commands);
  }

  /// <summary>
  /// When the editor hangs after it took a command, the answer says that the command was accepted.
  /// </summary>
  [Fact]
  public async Task Wait_GameThreadHangs_TellsThatTheCommandWasAccepted()
  {
    // Arrange
    Control.IsSettled = false;
    Task<InspectResponse> request = ImpatientCommands(TimeSpan.FromMilliseconds(100)).HandleAsync(InspectRequest.Create("generation/start"), _stopping.Token);
    _editor.Queue.Pump();

    // Act: No frame anymore.
    InspectResponse answer = await request;

    // Assert: Otherwise the caller would give the command again.
    Assert.Equal(InspectResponse.Unavailable, answer.StatusCode);
    Assert.Contains("was accepted", answer.Json);
    Assert.False(Control.HasListeners, "The handler must stop listening to the log.");
  }

  /// <summary>
  /// Without waiting, and for the generation loop, the answer comes at once.
  /// </summary>
  [Theory]
  [InlineData("generation/start", "wait", "false")]
  [InlineData("generation/loop", "on", "true")]
  public async Task NoWait_AnswersAtOnce(string route, string name, string value)
  {
    // Arrange: A handler that would wait very long.
    Control.IsSettled = false;
    var commands = Commands(Timing with { Settle = TimeSpan.FromSeconds(30) });
    var clock = Stopwatch.StartNew();

    // Act
    JsonElement answer = Ok(await Pump(commands.HandleAsync(
      InspectRequest.Create(route, [new KeyValuePair<string, string>(name, value)]), _stopping.Token)));

    // Assert: Not settled yet, and far below the 30 seconds.
    Assert.False(answer.GetProperty("settled").GetBoolean());
    Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Took {clock.Elapsed}.");
  }

  #endregion

  #region Follow-up

  /// <summary>
  /// A follow-up command without a delay is given in the same frame as the start, so it cannot come too late.
  /// </summary>
  [Theory]
  [InlineData("pause", EnLevelGenCommand.Pause)]
  [InlineData("stop", EnLevelGenCommand.Stop)]
  public async Task FollowUp_WithoutDelay_InTheSameFrame(string then, EnLevelGenCommand expected)
  {
    // Arrange
    Task<InspectResponse> request = Send("generation/start", ("then", then));

    // Act: One frame.
    _editor.Queue.Pump();

    // Assert: Both commands were given in it.
    Assert.Equal([EnLevelGenCommand.Start, expected], Control.Commands);
    JsonElement followUp = Ok(await Pump(request)).GetProperty("followUp");
    Assert.Equal(then, followUp.GetProperty("command").GetString());
    Assert.True(followUp.GetProperty("done").GetBoolean());
  }

  /// <summary>
  /// A delayed follow-up command is given after its delay.
  /// </summary>
  [Fact]
  public async Task FollowUp_Delayed_NotBeforeItsTime()
  {
    // Arrange
    var clock = Stopwatch.StartNew();
    TimeSpan? stoppedAt = null;
    var onCommand = Control.OnCommand;
    Control.OnCommand = command =>
    {
      if (command == EnLevelGenCommand.Stop) stoppedAt = clock.Elapsed;
      return onCommand(command);
    };

    // Act
    JsonElement answer = Ok(await Pump(Send("generation/start", ("then", "stop"), ("afterMs", "100"))));

    // Assert: Timers may fire a little early.
    Assert.True(answer.GetProperty("followUp").GetProperty("done").GetBoolean());
    Assert.True(stoppedAt >= TimeSpan.FromMilliseconds(80), $"Stopped after {stoppedAt}.");
  }

  /// <summary>
  /// When the run ends before the follow-up command is due, the command isn't given, and the answer says so.
  /// </summary>
  [Fact]
  public async Task FollowUp_RunAlreadyEnded_ReportedAsTooLate()
  {
    // Arrange: The run ends in the first frame.
    Task<InspectResponse> request = Send("generation/start", ("then", "pause"), ("afterMs", "20"));

    // Act
    JsonElement answer = Ok(await Pump(request, () => _levelGen.SetResult(EnGenResult.Finished)));

    // Assert: Not an error, and no useless command.
    JsonElement followUp = answer.GetProperty("followUp");
    Assert.False(followUp.GetProperty("done").GetBoolean());
    Assert.Contains("Too late", followUp.GetProperty("reason").GetString());
    Assert.Equal([EnLevelGenCommand.Start], Control.Commands);
  }

  /// <summary>
  /// When the run ends just as the follow-up command is given, that is too late, too, and no failure.
  /// </summary>
  [Fact]
  public async Task FollowUp_RunEndsWhileItIsGiven_ReportedAsTooLate()
  {
    // Arrange: The service refuses the pause because the run has just ended.
    var onCommand = Control.OnCommand;
    Control.OnCommand = command =>
    {
      if (command != EnLevelGenCommand.Pause) return onCommand(command);
      _levelGen.SetResult(EnGenResult.Finished);
      return LevelGenCommandResult.Refused("Failed to pause generation.");
    };

    // Act
    JsonElement answer = Ok(await Pump(Send("generation/start", ("then", "pause"))));

    // Assert: Too late, not the refusal of the service.
    Assert.Contains("Too late", answer.GetProperty("followUp").GetProperty("reason").GetString());
  }

  /// <summary>
  /// A follow-up command is meant for its own run: another run started meanwhile is left alone.
  /// </summary>
  [Fact]
  public async Task FollowUp_AnotherRunStartedMeanwhile_LeavesItAlone()
  {
    // Arrange
    Task<InspectResponse> request = Send("generation/start", ("then", "stop"), ("afterMs", "20"));
    bool restarted = false;

    // Act: The user starts another run right away.
    JsonElement answer = Ok(await Pump(request, () =>
    {
      if (restarted || Control.Commands.Count == 0) return;
      restarted = true;
      _levelGen.CommandVersion++;
    }));

    // Assert: No stop was given.
    Assert.False(answer.GetProperty("followUp").GetProperty("done").GetBoolean());
    Assert.Equal([EnLevelGenCommand.Start], Control.Commands);
  }

  #endregion

  #region Import

  /// <summary>
  /// An import reads the file and hands the map to the control.
  /// </summary>
  [Fact]
  public async Task Import_ReadsFileAndShowsMap()
  {
    // Act
    Ok(await Pump(Send("import", ("path", @"C:\maps\a.lilmap"))));

    // Assert: One import, of that file.
    Assert.Equal(@"C:\maps\a.lilmap", Assert.Single(Control.Imports).FilePath);
  }

  /// <summary>Exceptions of a map file that cannot be read.</summary>
  public static TheoryData<Exception> ReadFailures { get; } =
    [new FileNotFoundException("gone"), new UnauthorizedAccessException("denied"), new InvalidDataException("damaged")];

  /// <summary>
  /// A map file that cannot be read is refused with the reason, and the level stays.
  /// </summary>
  [Theory]
  [MemberData(nameof(ReadFailures))]
  public async Task Import_UnreadableFile_IsBadRequest(Exception failure)
  {
    // Arrange
    _editor.ReadMap = _ => throw failure;

    // Act + Assert: The message of the failure, nothing done.
    Refused(await Pump(Send("import", ("path", @"C:\maps\a.lilmap"))), InspectResponse.BadRequest, failure.Message);
  }

  #endregion
}
