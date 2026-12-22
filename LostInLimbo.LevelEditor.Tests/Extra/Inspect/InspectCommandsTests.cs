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
    new(GameThread: TimeSpan.FromSeconds(30), Poll: TimeSpan.FromMilliseconds(1), Settle: TimeSpan.FromMilliseconds(100));

  /// <summary>Fake control.</summary>
  private readonly FakeLevelGenControl _control = new();

  /// <summary>Generation state the answers report.</summary>
  private readonly FakeLevelGenService _levelGen = new();

  /// <summary>Queue between the handler and the "game thread" of the test.</summary>
  private readonly GameThreadQueue _queue = new();

  /// <summary>Shutdown signal.</summary>
  private readonly CancellationTokenSource _stopping = new();

  /// <summary>Whether the UI exists.</summary>
  private bool _hasUi = true;

  /// <summary>Whether a machinima plays.</summary>
  private bool _playing;

  /// <summary>Reads a map file.</summary>
  private Func<string, ImportedMap> _readMap = path => new ImportedMap(path, new LilWorld(), [], null);

  /// <summary>Handler under test.</summary>
  private readonly InspectCommands _commands;

  /// <summary>
  /// Creates the handler over the fakes. A start or step makes the service run, as the real one does.
  /// </summary>
  public InspectCommandsTests()
  {
    _control.OnCommand = command =>
    {
      if (command is EnLevelGenCommand.Start or EnLevelGenCommand.Step) _levelGen.Start(LostInLimbo.LevelGen.Data.Prop.PropMain.Default);
      return LevelGenCommandResult.Accepted;
    };
    _commands = new InspectCommands(
      _queue, () => InspectSnapshot.Take(_levelGen, null),
      new InspectCommandHost(() => _hasUi ? _control : null, () => _playing, path => _readMap(path)), Timing);
  }

  /// <inheritdoc />
  public void Dispose() => _stopping.Dispose();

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
  private async Task<InspectResponse> Pump(Task<InspectResponse> request, Action? onFrame = null)
  {
    while (!request.IsCompleted)
    {
      _queue.Pump();
      onFrame?.Invoke();
      await Task.Delay(1);
    }
    return await request;
  }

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
    Assert.Empty(_control.Commands);
    Assert.Empty(_control.Imports);
  }

  #region Parameters

  [Theory]
  [InlineData("generation/start", EnLevelGenCommand.Start)]
  [InlineData("generation/step", EnLevelGenCommand.Step)]
  [InlineData("generation/pause", EnLevelGenCommand.Pause)]
  [InlineData("generation/stop", EnLevelGenCommand.Stop)]
  [InlineData("generation/clear", EnLevelGenCommand.Clear)]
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
    Assert.Equal([expected], _control.Commands);
    Assert.True(_control.LastInputs?.IsEmpty ?? true);
    Assert.Equal(expected.ToString(), Assert.Single(answer.GetProperty("log").EnumerateArray()).GetProperty("text").GetString());
    Assert.True(answer.GetProperty("settled").GetBoolean());
    Assert.True(answer.GetProperty("status").TryGetProperty("result", out _));
    Assert.False(answer.TryGetProperty("followUp", out _));
    Assert.False(_control.HasListeners, "The handler must stop listening to the log.");
  }

  [Fact]
  public async Task Inputs_AllGiven_ReachTheControl()
  {
    // Act: Spaces are part of a seed; names ignore case.
    Ok(await Pump(Send("generation/start", ("seed", " mordor "), ("difficulty", "15"), ("manythemes", "true"), ("graphBuilder", "linear"))));

    // Assert
    Assert.Equal(new LevelGenCommandInputs(" mordor ", 15, true, new LevelGenConfigOverrides(EnGraphBuilder.Linear)), _control.LastInputs);
  }

  [Fact]
  public async Task Inputs_AutoGraphBuilder_IsNoOverride()
  {
    // Act
    Ok(await Pump(Send("generation/loop", ("on", "1"), ("graphBuilder", "auto"))));

    // Assert
    Assert.Equal(new LevelGenCommandInputs(Overrides: LevelGenConfigOverrides.None), _control.LastInputs);
  }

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
  [InlineData("generation/loop", "seed", "x", "'on' is required")]
  [InlineData("import", "path", "a.lilmap", "absolute")]
  public async Task BadParameter_IsBadRequest(string route, string name, string value, string message)
  {
    // Act + Assert: Refused with the reason, nothing done.
    Refused(await Pump(Send(route, (name, value))), InspectResponse.BadRequest, message);
  }

  [Theory]
  [InlineData("-1")]
  [InlineData("5001")]
  public async Task FollowUpDelay_OutOfRange_IsBadRequest(string delay)
  {
    // Act + Assert
    Refused(await Pump(Send("generation/start", ("then", "stop"), ("afterMs", delay))), InspectResponse.BadRequest, "5000");
  }

  [Theory]
  [InlineData(EnLevelGenCommandOutcome.InvalidInputs, InspectResponse.BadRequest)]
  [InlineData(EnLevelGenCommandOutcome.Refused, InspectResponse.Conflict)]
  public async Task ControlRefuses_ReasonAndStatusCode(EnLevelGenCommandOutcome outcome, int statusCode)
  {
    // Arrange
    _control.OnCommand = _ => new LevelGenCommandResult(outcome, "Because.");

    // Act
    InspectResponse response = await Pump(Send("generation/start"));

    // Assert
    Assert.Equal(statusCode, response.StatusCode);
    Assert.Contains("Because.", response.Json);
    Assert.False(_control.HasListeners, "The handler must stop listening to the log.");
  }

  #endregion

  #region Editor state

  [Fact]
  public async Task NoUiYet_IsUnavailable()
  {
    // Arrange
    _hasUi = false;

    // Act + Assert
    Refused(await Pump(Send("generation/start")), InspectResponse.Unavailable, "loading");
  }

  [Theory]
  [InlineData("generation/start")]
  [InlineData("import")]
  public async Task MachinimaPlays_IsConflict(string route)
  {
    // Arrange
    _playing = true;
    (string, string)[] parameters = route == "import" ? [("path", @"C:\a.lilmap")] : [];

    // Act + Assert
    Refused(await Pump(Send(route, parameters)), InspectResponse.Conflict, "machinima");
  }

  [Fact]
  public async Task Shutdown_EndsWaitingRequest()
  {
    // Arrange: A request that waits for a run.
    _control.IsSettled = false;
    Task<InspectResponse> request = Send("generation/start");
    _queue.Pump();

    // Act
    await _stopping.CancelAsync();
    _queue.Close();

    // Assert: Ends at once with an exception the server knows as shutdown.
    Exception exception = await Assert.ThrowsAnyAsync<Exception>(() => request);
    Assert.True(exception is OperationCanceledException or ObjectDisposedException, exception.ToString());
    Assert.False(_control.HasListeners, "The handler must stop listening to the log.");
  }

  #endregion

  #region Waiting

  [Fact]
  public async Task Wait_AnswersOnceSettled_WithLaterLogLines()
  {
    // Arrange: The run ends after a few frames.
    _control.IsSettled = false;
    int frames = 0;

    // Act
    JsonElement answer = Ok(await Pump(Send("generation/start"), () =>
    {
      if (++frames != 5) return;
      _levelGen.SetResult(EnGenResult.Finished);
      _control.Log("Outcome");
      _control.IsSettled = true;
    }));

    // Assert
    Assert.True(answer.GetProperty("settled").GetBoolean());
    Assert.Equal("Finished", answer.GetProperty("status").GetProperty("result").GetString());
    Assert.Equal(["Start", "Outcome"], answer.GetProperty("log").EnumerateArray().Select(line => line.GetProperty("text").GetString()));
  }

  [Fact]
  public async Task Wait_RunTakesTooLong_AnswersStillRunning()
  {
    // Arrange
    _control.IsSettled = false;

    // Act
    JsonElement answer = Ok(await Pump(Send("generation/start")));

    // Assert: No error; the caller sees that it goes on.
    Assert.False(answer.GetProperty("settled").GetBoolean());
    Assert.Equal("Running", answer.GetProperty("status").GetProperty("result").GetString());
  }

  [Theory]
  [InlineData("generation/start", "wait", "false")]
  [InlineData("generation/loop", "on", "true")]
  public async Task NoWait_AnswersAtOnce(string route, string name, string value)
  {
    // Arrange: A handler that would wait very long.
    _control.IsSettled = false;
    var commands = new InspectCommands(_queue, () => InspectSnapshot.Take(_levelGen, null),
      new InspectCommandHost(() => _control, () => false, _readMap), Timing with { Settle = TimeSpan.FromSeconds(30) });
    var clock = Stopwatch.StartNew();

    // Act
    JsonElement answer = Ok(await Pump(commands.HandleAsync(
      InspectRequest.Create(route, [new KeyValuePair<string, string>(name, value)]), _stopping.Token)));

    // Assert
    Assert.False(answer.GetProperty("settled").GetBoolean());
    Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Took {clock.Elapsed}.");
  }

  #endregion

  #region Follow-up

  [Theory]
  [InlineData("pause", EnLevelGenCommand.Pause)]
  [InlineData("stop", EnLevelGenCommand.Stop)]
  public async Task FollowUp_WithoutDelay_InTheSameFrame(string then, EnLevelGenCommand expected)
  {
    // Arrange
    Task<InspectResponse> request = Send("generation/start", ("then", then));

    // Act: One frame.
    _queue.Pump();

    // Assert: Both commands were given in it.
    Assert.Equal([EnLevelGenCommand.Start, expected], _control.Commands);
    JsonElement followUp = Ok(await Pump(request)).GetProperty("followUp");
    Assert.Equal(then, followUp.GetProperty("command").GetString());
    Assert.True(followUp.GetProperty("done").GetBoolean());
  }

  [Fact]
  public async Task FollowUp_Delayed_NotBeforeItsTime()
  {
    // Arrange
    var clock = Stopwatch.StartNew();
    TimeSpan? stoppedAt = null;
    var onCommand = _control.OnCommand;
    _control.OnCommand = command =>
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
    Assert.Equal([EnLevelGenCommand.Start], _control.Commands);
  }

  [Fact]
  public async Task FollowUp_RunEndsWhileItIsGiven_ReportedAsTooLate()
  {
    // Arrange: The service refuses the pause because the run has just ended.
    var onCommand = _control.OnCommand;
    _control.OnCommand = command =>
    {
      if (command != EnLevelGenCommand.Pause) return onCommand(command);
      _levelGen.SetResult(EnGenResult.Finished);
      return LevelGenCommandResult.Refused("Failed to pause generation.");
    };

    // Act
    JsonElement answer = Ok(await Pump(Send("generation/start", ("then", "pause"))));

    // Assert
    Assert.Contains("Too late", answer.GetProperty("followUp").GetProperty("reason").GetString());
  }

  [Fact]
  public async Task FollowUp_AnotherRunStartedMeanwhile_LeavesItAlone()
  {
    // Arrange
    Task<InspectResponse> request = Send("generation/start", ("then", "stop"), ("afterMs", "20"));
    bool restarted = false;

    // Act: The user starts another run right away.
    JsonElement answer = Ok(await Pump(request, () =>
    {
      if (restarted || _control.Commands.Count == 0) return;
      restarted = true;
      _levelGen.CommandVersion++;
    }));

    // Assert
    Assert.False(answer.GetProperty("followUp").GetProperty("done").GetBoolean());
    Assert.Equal([EnLevelGenCommand.Start], _control.Commands);
  }

  #endregion

  #region Import

  [Fact]
  public async Task Import_ReadsFileAndShowsMap()
  {
    // Act
    Ok(await Pump(Send("import", ("path", @"C:\maps\a.lilmap"))));

    // Assert
    Assert.Equal(@"C:\maps\a.lilmap", Assert.Single(_control.Imports).FilePath);
  }

  /// <summary>Exceptions of a map file that cannot be read.</summary>
  public static TheoryData<Exception> ReadFailures { get; } =
    [new FileNotFoundException("gone"), new UnauthorizedAccessException("denied"), new InvalidDataException("damaged")];

  [Theory]
  [MemberData(nameof(ReadFailures))]
  public async Task Import_UnreadableFile_IsBadRequest(Exception failure)
  {
    // Arrange
    _readMap = _ => throw failure;

    // Act + Assert
    Refused(await Pump(Send("import", ("path", @"C:\maps\a.lilmap"))), InspectResponse.BadRequest, failure.Message);
  }

  #endregion
}
