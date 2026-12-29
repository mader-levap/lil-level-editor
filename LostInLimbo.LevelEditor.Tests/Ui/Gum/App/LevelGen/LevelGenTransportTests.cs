using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen;

/// <summary>
/// Headless tests for <see cref="LevelGenTransport"/> with a scripted generation service, a fake realization service
/// and a recording view.
/// </summary>
public sealed class LevelGenTransportTests
{
  /// <summary>
  /// Recording <see cref="ILevelGenTransportView"/>.
  /// </summary>
  private sealed class FakeView : ILevelGenTransportView
  {
    /// <inheritdoc />
    public string? Seed { get; set; }

    /// <summary>UI states applied, in order.</summary>
    public List<LevelGenUiState> States { get; } = [];

    /// <summary>Loop indications shown, in order.</summary>
    public List<bool> Looping { get; } = [];

    /// <summary>Progress resets, in order.</summary>
    public List<float> Resets { get; } = [];

    /// <summary>Progress targets, in order.</summary>
    public List<float> Targets { get; } = [];

    /// <summary>Last applied UI state; null when none.</summary>
    public LevelGenUiState? LastState => States.Count == 0 ? null : States[^1];

    /// <summary>Settings the forms were filled with, in order.</summary>
    public List<DatLevelGenSettings> Shown { get; } = [];

    /// <summary>State of the forms apart from the seed.</summary>
    private DatLevelGenSettings _settings = DatLevelGenSettings.Default;

    /// <inheritdoc />
    public DatLevelGenSettings? CaptureSettings() => _settings with { Properties = BuildProps() };

    /// <inheritdoc />
    public void ShowSettings(DatLevelGenSettings settings)
    {
      Shown.Add(settings);
      _settings = settings;
      Seed = settings.Properties.TextSeed ?? string.Empty;
    }

    /// <inheritdoc />
    public PropMain BuildProps() => _settings.Properties with { TextSeed = Seed };

    /// <inheritdoc />
    public LevelGenConfigOverrides BuildOverrides() => _settings.Configuration.ToOverrides();

    /// <inheritdoc />
    public void ApplyUiState(LevelGenUiState state) => States.Add(state);

    /// <inheritdoc />
    public void ShowLooping(bool looping) => Looping.Add(looping);

    /// <inheritdoc />
    public void ResetProgress(float completion) => Resets.Add(completion);

    /// <inheritdoc />
    public void SetProgressTarget(float completion) => Targets.Add(completion);
  }

  /// <summary>Scripted generation service.</summary>
  private readonly FakeLevelGenService _levelGen = new();

  /// <summary>Fake realization service.</summary>
  private readonly FakeLevelRealService _levelReal = new();

  /// <summary>Recording view.</summary>
  private readonly FakeView _view = new() { Seed = "5" };

  /// <summary>Status log receiving the messages.</summary>
  private readonly StatusLog _log = new();

  /// <summary>Transport under test.</summary>
  private readonly LevelGenTransport _transport;

  /// <summary>
  /// Creates the transport over the fakes.
  /// </summary>
  public LevelGenTransportTests()
  {
    _transport = new LevelGenTransport(_levelGen, _levelReal, _log, _view);
  }

  /// <summary>What a map starts with when the Configuration form is left alone.</summary>
  private static readonly CnfMapStart DefaultStart = new() { Builder = StartForm.LibraryBuilder };

  /// <summary>Last message logged.</summary>
  private StatusEntry LastEntry => _log.Entries[^1];

  /// <summary>
  /// Makes the faked run end with a result (and run inputs for its seed, as a real start records them).
  /// </summary>
  /// <param name="result">Non-running result.</param>
  private void EndRun(EnGenResult result)
  {
    _levelGen.SetResult(result);
    _levelGen.CurrentRunInputs = new LevelGenRunInputs(_levelGen.LastProps ?? PropMain.Default, CnfLevelGeneration.Default);
  }

  #region Commands

  /// <summary>
  /// An accepted Start frames the level, shows the running state, logs and waits for the result.
  /// </summary>
  [Fact]
  public void Start_Accepted_RunningAndAwaiting()
  {
    // Act
    _transport.Start();

    // Assert: One start with the seed of the form, framed, logged and awaited, with the buttons of a running run.
    Assert.Equal([nameof(ILevelGenService.Start)], _levelGen.Calls);
    Assert.Equal("5", _levelGen.LastProps?.TextSeed);
    Assert.Equal([EnCameraFraming.Always], _levelReal.Framings);
    Assert.Equal(LevelGenUiState.For(EnGenResult.Running), _view.LastState);
    Assert.Equal(LevelGenStatusMessages.ForStart(false, true, "5"), LastEntry);
    Assert.True(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// A Start from a paused run is reported as a resume.
  /// </summary>
  [Fact]
  public void Start_WhilePaused_LoggedAsResume()
  {
    // Arrange
    _levelGen.SetResult(EnGenResult.Paused);

    // Act
    _transport.Start();

    // Assert: Logged as a resume.
    Assert.Equal(LevelGenStatusMessages.ForStart(true, true, "5"), LastEntry);
  }

  /// <summary>
  /// A refused Start only logs: no framing, no state change, nothing awaited.
  /// </summary>
  [Fact]
  public void Start_Refused_OnlyLogs()
  {
    // Arrange
    _levelGen.StartResult = false;

    // Act
    _transport.Start();

    // Assert: The failure is logged, and nothing else happens.
    Assert.Equal(LevelGenStatusMessages.ForStart(false, false, "5"), LastEntry);
    Assert.Empty(_levelReal.Framings);
    Assert.Empty(_view.States);
    Assert.False(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// Step disables everything until the step ends and never frames; a refused Step only logs.
  /// </summary>
  /// <param name="accepted">Whether the service accepts the step.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Step_DisablesUntilDoneOrLogs(bool accepted)
  {
    // Arrange
    _levelGen.StepResult = accepted;

    // Act
    _transport.Step();

    // Assert: Logged, never framed; disabled and awaited only when accepted.
    Assert.Equal(LevelGenStatusMessages.ForStep(accepted), LastEntry);
    Assert.Empty(_levelReal.Framings);
    Assert.Equal(accepted, _transport.IsAwaitingResult);
    Assert.Equal(accepted ? [LevelGenUiState.AllDisabled] : [], _view.States);
  }

  /// <summary>
  /// A paused run that could not be resumed stays paused; the log tells the reason and nothing else changes.
  /// </summary>
  /// <param name="step">Whether Step is clicked instead of Start.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void ResumeFailed_StillPaused_LogsReason(bool step)
  {
    // Arrange: The service refuses and tells the reason.
    _levelGen.StartResult = false;
    _levelGen.StepResult = false;
    _levelGen.StartProblem = "no thread";
    _levelGen.SetResult(EnGenResult.Paused);

    // Act
    if (step) _transport.Step();
    else _transport.Start();

    // Assert: Reason logged; no framing, no state change, nothing awaited.
    string text = step ? "Failed to make one generation step - no thread." : "Failed to resume generation - no thread.";
    Assert.Equal(new StatusEntry(text, EnStatusSeverity.Error), LastEntry);
    Assert.Empty(_levelReal.Framings);
    Assert.Empty(_view.States);
    Assert.False(_transport.IsAwaitingResult, "A refused command must not be awaited.");
  }

  /// <summary>
  /// The log tells why the service refused a new run, whichever command asked for it; a tool gets the same line.
  /// </summary>
  /// <param name="command">Command.</param>
  /// <param name="text">Expected line.</param>
  [Theory]
  [InlineData(EnLevelGenCommand.Start, "Failed to start generation - No chair.")]
  [InlineData(EnLevelGenCommand.Step, "Failed to make one generation step - No chair.")]
  [InlineData(EnLevelGenCommand.LoopOn, "Loop: failed to start generation with seed \"5\" - No chair. Loop stopped.")]
  [InlineData(EnLevelGenCommand.Next, "F5: failed to start generation with seed \"5\" - No chair.")]
  public void NewRunRefused_LogsReason(EnLevelGenCommand command, string text)
  {
    // Arrange
    _transport.ApplyCurrentState();
    _levelGen.StartResult = _levelGen.StepResult = false;
    _levelGen.StartProblem = "No chair.";

    // Act
    LevelGenCommandResult result = _transport.Execute(command);

    // Assert
    Assert.Equal(new StatusEntry(text, EnStatusSeverity.Error), LastEntry);
    Assert.Equal(LevelGenCommandResult.Refused(text), result);
  }

  /// <summary>
  /// The error of an earlier failed run is not the reason why a new start or step was refused.
  /// </summary>
  /// <param name="step">Whether Step is clicked instead of Start.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void StartRefused_AfterFailedRun_DoesNotShowOldError(bool step)
  {
    // Arrange: The last run failed; the service refuses the next one for an unknown reason.
    _levelGen.StartResult = false;
    _levelGen.StepResult = false;
    _levelGen.CurrentStatus = new GenerationStatus
    {
      Result = EnGenResult.Error,
      Error = new InvalidOperationException("old"),
    };

    // Act
    if (step) _transport.Step();
    else _transport.Start();

    // Assert: The usual text without a reason.
    string text = step ? "Failed to make one generation step." : "Failed to start generation.";
    Assert.Equal(new StatusEntry(text, EnStatusSeverity.Error), LastEntry);
  }

  /// <summary>
  /// The result decides whether a run failed: a paused status with an error is reported as paused.
  /// </summary>
  [Fact]
  public void Update_PausedWithError_ReportedAsPaused()
  {
    // Arrange: A step ended paused, with an error in the status.
    _transport.Step();
    _levelGen.CurrentStatus = new GenerationStatus
    {
      Result = EnGenResult.Paused,
      Error = new InvalidOperationException("no thread"),
    };

    // Act
    _transport.Update();

    // Assert: Paused buttons, no error entry, no error text.
    Assert.Equal(LevelGenUiState.For(EnGenResult.Paused), _view.LastState);
    Assert.Equal(
      LevelGenStatusMessages.ForOutcome(
        EnGenResult.Paused, null, 0, 0, 0, LevelMapCounts.Empty, null, TimeSpan.Zero, 0, 0),
      LastEntry);
  }

  /// <summary>
  /// Pause disables everything until the pause takes effect; a refused Pause logs a failure.
  /// </summary>
  /// <param name="accepted">Whether the service accepts the pause.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Pause_DisablesUntilDoneOrLogsFailure(bool accepted)
  {
    // Arrange
    _levelGen.PauseResult = accepted;

    // Act
    _transport.Pause();

    // Assert: Disabled and awaited when accepted, otherwise the failure is logged.
    Assert.Equal(accepted, _transport.IsAwaitingResult);
    if (accepted) Assert.Equal([LevelGenUiState.AllDisabled], _view.States);
    else Assert.Equal(LevelGenStatusMessages.PauseFailed, LastEntry);
  }

  /// <summary>
  /// Stop on a paused run clears it synchronously: no cancel, state applied at once, nothing awaited.
  /// </summary>
  [Fact]
  public void Stop_Paused_ClearsAtOnce()
  {
    // Arrange: Paused; the clear is accepted.
    _levelGen.SetResult(EnGenResult.Paused);
    _levelGen.ClearResult = true;

    // Act
    _transport.Stop();

    // Assert: Cleared, not canceled; logged, and the current state applied (the fake keeps its result after a clear).
    Assert.Equal([nameof(ILevelGenService.Clear)], _levelGen.Calls);
    Assert.Equal(LevelGenStatusMessages.Cleared, LastEntry);
    Assert.Equal(LevelGenUiState.For(EnGenResult.Paused), _view.LastState);
    Assert.False(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// A failed clear of a paused run, or a failed cancel of a running one, logs a stop failure and changes nothing.
  /// </summary>
  /// <param name="paused">Whether the run is paused (clear) or running (cancel).</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Stop_Refused_LogsStopFailed(bool paused)
  {
    // Arrange
    _levelGen.SetResult(paused ? EnGenResult.Paused : EnGenResult.Running);
    _levelGen.ClearResult = false;
    _levelGen.CancelResult = false;

    // Act
    _transport.Stop();

    // Assert: The failure is logged, and nothing else happens.
    Assert.Equal(LevelGenStatusMessages.StopFailed, LastEntry);
    Assert.Empty(_view.States);
    Assert.False(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// Stop on a running run requests a cancel and waits for the run to end.
  /// </summary>
  [Fact]
  public void Stop_Running_CancelsAndAwaits()
  {
    // Arrange
    _levelGen.SetResult(EnGenResult.Running);

    // Act
    _transport.Stop();

    // Assert: Canceled, disabled and awaited.
    Assert.Equal([nameof(ILevelGenService.Cancel)], _levelGen.Calls);
    Assert.Equal([LevelGenUiState.AllDisabled], _view.States);
    Assert.True(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// Clear on any non-running generation clears it synchronously: logged, state applied at once, nothing awaited.
  /// </summary>
  /// <param name="result">Result of the generation to clear.</param>
  [Theory]
  [InlineData(EnGenResult.Finished)]
  [InlineData(EnGenResult.Paused)]
  [InlineData(EnGenResult.Cancelled)]
  [InlineData(EnGenResult.Error)]
  [InlineData(EnGenResult.ValidationError)]
  public void Clear_Generation_ClearsAtOnce(EnGenResult result)
  {
    // Arrange: A generation exists; the clear is accepted.
    _levelGen.SetResult(result);
    _levelGen.ClearResult = true;

    // Act: Clear.
    _transport.Clear();

    // Assert: Cleared, logged, current state applied, nothing awaited.
    Assert.Equal([nameof(ILevelGenService.Clear)], _levelGen.Calls);
    Assert.Equal(LevelGenStatusMessages.MapCleared, LastEntry);
    Assert.Equal(LevelGenUiState.For(result), _view.LastState); // the fake keeps its result after a clear
    Assert.False(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// A refused clear logs a failure and changes nothing.
  /// </summary>
  [Fact]
  public void Clear_Refused_LogsClearFailed()
  {
    // Arrange: Finished generation; the clear is refused.
    _levelGen.SetResult(EnGenResult.Finished);
    _levelGen.ClearResult = false;

    // Act: Clear.
    _transport.Clear();

    // Assert: Failure logged, no state applied.
    Assert.Equal(LevelGenStatusMessages.ClearFailed, LastEntry);
    Assert.Empty(_view.States);
  }

  /// <summary>
  /// Clear does nothing when no generation exists (None) or a run is running: no service call, no log, no state.
  /// </summary>
  /// <param name="result">Current generation result.</param>
  [Theory]
  [InlineData(EnGenResult.None)]
  [InlineData(EnGenResult.Running)]
  public void Clear_NothingToClearOrRunning_DoesNothing(EnGenResult result)
  {
    // Arrange: No generation, or a running one.
    _levelGen.SetResult(result);

    // Act: Clear.
    _transport.Clear();

    // Assert: Nothing happened.
    Assert.Empty(_levelGen.Calls);
    Assert.Empty(_log.Entries);
    Assert.Empty(_view.States);
  }

  /// <summary>
  /// Clear does nothing while a request is in flight (a step that has not reported yet).
  /// </summary>
  [Fact]
  public void Clear_WhileAwaitingResult_DoesNothing()
  {
    // Arrange: A step is accepted; the fake reports Paused already, but the outcome was not polled yet.
    _transport.Step();
    _levelGen.SetResult(EnGenResult.Paused);
    int entries = _log.Entries.Count;

    // Act: Clear.
    _transport.Clear();

    // Assert: No clear, no new message.
    Assert.DoesNotContain(nameof(ILevelGenService.Clear), _levelGen.Calls);
    Assert.Equal(entries, _log.Entries.Count);
  }

  /// <summary>
  /// Clear does nothing during loop generation, even between runs.
  /// </summary>
  [Fact]
  public void Clear_WhileLooping_DoesNothing()
  {
    // Arrange: A loop runs; its first run finished and the next waits for the realization.
    _levelReal.IsInSync = false;
    _transport.ToggleLoop();
    EndRun(EnGenResult.Finished);
    _transport.Update();
    Assert.True(_transport.IsLooping);
    Assert.False(_transport.IsAwaitingResult);

    // Act: Clear.
    _transport.Clear();

    // Assert: No clear.
    Assert.DoesNotContain(nameof(ILevelGenService.Clear), _levelGen.Calls);
  }

  #endregion

  #region Polling

  /// <summary>
  /// While idle, Update touches nothing.
  /// </summary>
  [Fact]
  public void Update_Idle_DoesNothing()
  {
    // Act
    _transport.Update();

    // Assert: No state, no progress, no message.
    Assert.Empty(_view.States);
    Assert.Empty(_view.Targets);
    Assert.Empty(_log.Entries);
  }

  /// <summary>
  /// While the run is running, Update only moves the progress bar.
  /// </summary>
  [Fact]
  public void Update_Running_OnlyProgress()
  {
    // Arrange
    _transport.Start();
    _levelGen.CurrentStatus = _levelGen.CurrentStatus with { Result = EnGenResult.Running, Completion = 0.4f };
    int states = _view.States.Count;
    int entries = _log.Entries.Count;

    // Act
    _transport.Update();

    // Assert: The bar moves; no new state or message, and still waiting.
    Assert.Equal([0.4f], _view.Targets);
    Assert.Equal(states, _view.States.Count);
    Assert.Equal(entries, _log.Entries.Count);
    Assert.True(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// When the run ends, Update applies the real state and logs the outcome once.
  /// </summary>
  [Fact]
  public void Update_RunEnded_StateAndOutcomeOnce()
  {
    // Arrange: A started run that finished with two warnings and one error.
    _transport.Start();
    EndRun(EnGenResult.ValidationError);
    _levelGen.CurrentStatus = _levelGen.CurrentStatus with
    {
      ValidationIssues =
      [
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w1"),
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.BuildFailure, "e1"),
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w2"),
      ],
    };

    // Act
    _transport.Update();
    int entries = _log.Entries.Count;
    _transport.Update();

    // Assert: Outcome logged with the run's seed and issue counts; the second Update does nothing.
    StatusEntry expected = LevelGenStatusMessages.ForOutcome(
      EnGenResult.ValidationError, "5", 0, 0, 0, LevelMapCounts.Of(null), null, TimeSpan.Zero, 1, 2);
    Assert.Equal(expected, LastEntry);
    Assert.Equal(entries, _log.Entries.Count);
    Assert.Equal(LevelGenUiState.For(EnGenResult.ValidationError), _view.LastState);
    Assert.False(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// Issues are split into errors and warnings.
  /// </summary>
  [Fact]
  public void CountIssues_SplitsBySeverity()
  {
    // Arrange
    GenerationStatus status = GenerationStatus.Default with
    {
      ValidationIssues =
      [
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.BuildFailure, "e1"),
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.BuildFailure, "e2"),
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w1"),
      ],
    };

    // Act + Assert: Errors first, then warnings; none without issues.
    Assert.Equal((2, 1), LevelGenTransport.CountIssues(status));
    Assert.Equal((0, 0), LevelGenTransport.CountIssues(GenerationStatus.Default));
  }

  #endregion

  #region Loop

  /// <summary>
  /// Starting a loop shows it, starts the first run with the form seed and frames only when zooming out.
  /// </summary>
  [Fact]
  public void ToggleLoop_Start_FirstIteration()
  {
    // Act
    _transport.ToggleLoop();

    // Assert: Looping is shown and logged; one run started with the seed of the form, framed only to zoom out, and awaited.
    Assert.True(_transport.IsLooping);
    Assert.Equal([true], _view.Looping);
    Assert.Equal("5", _view.Seed);
    Assert.Equal([nameof(ILevelGenService.Start)], _levelGen.Calls);
    Assert.Equal([EnCameraFraming.ZoomOutOnly], _levelReal.Framings);
    Assert.Equal(LevelGenUiState.Looping, _view.LastState);
    Assert.Single(_view.Resets);
    Assert.Equal(LevelGenStatusMessages.ForLoopStart("5"), _log.Entries[0]);
    Assert.True(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// A finished loop run starts the next seed at once when the realization is in sync.
  /// </summary>
  [Fact]
  public void Loop_RunFinishedInSync_NextSeedAtOnce()
  {
    // Arrange
    _transport.ToggleLoop();
    EndRun(EnGenResult.Finished);

    // Act
    _transport.Update();

    // Assert: Iteration logged for seed 5, then run 6 started.
    Assert.Contains(_log.Entries, entry => entry.Text.Contains("\"5\"", StringComparison.Ordinal));
    Assert.Equal("6", _view.Seed);
    Assert.Equal(2, _levelGen.Calls.Count(call => call == nameof(ILevelGenService.Start)));
    Assert.True(_transport.IsLooping);
    Assert.True(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// A finished loop run waits for the realization to show the map before starting the next run.
  /// </summary>
  [Fact]
  public void Loop_RunFinishedNotInSync_WaitsForRealization()
  {
    // Arrange: The realization lags behind.
    _transport.ToggleLoop();
    EndRun(EnGenResult.Finished);
    _levelReal.IsInSync = false;

    // Act + Assert: The run ends, nothing new starts while out of sync.
    _transport.Update();
    _transport.Update();
    Assert.Single(_levelGen.Calls);
    Assert.False(_transport.IsAwaitingResult);

    // Act + Assert: Once in sync, the next Update starts the next seed.
    _levelReal.IsInSync = true;
    _transport.Update();
    Assert.Equal(2, _levelGen.Calls.Count);
    Assert.Equal("6", _view.Seed);
    Assert.True(_transport.IsAwaitingResult);
  }

  /// <summary>
  /// A failed loop run ends the loop and restores the buttons.
  /// </summary>
  [Fact]
  public void Loop_RunFailed_EndsLoop()
  {
    // Arrange
    _transport.ToggleLoop();
    EndRun(EnGenResult.Error);

    // Act
    _transport.Update();

    // Assert: The loop is over and logged as failed; the buttons are those of the failed run, and no other run started.
    Assert.False(_transport.IsLooping);
    Assert.Equal([true, false], _view.Looping);
    Assert.Equal(
      LevelGenStatusMessages.ForLoopFailure("5", EnGenResult.Error, null, TimeSpan.Zero, 0, 0), LastEntry);
    Assert.Equal(LevelGenUiState.For(EnGenResult.Error), _view.LastState);
    Assert.Single(_levelGen.Calls);
  }

  /// <summary>
  /// A loop whose run cannot start ends at once.
  /// </summary>
  [Fact]
  public void Loop_StartRefused_EndsLoop()
  {
    // Arrange
    _levelGen.StartResult = false;

    // Act
    _transport.ToggleLoop();

    // Assert: The loop is over and logged as failed; nothing is awaited or framed.
    Assert.False(_transport.IsLooping);
    Assert.Equal([true, false], _view.Looping);
    Assert.Equal(LevelGenStatusMessages.ForLoopStartFailed("5"), LastEntry);
    Assert.False(_transport.IsAwaitingResult);
    Assert.Empty(_levelReal.Framings);
  }

  /// <summary>
  /// Stopping a loop cancels its run, which is then reported as a normal run.
  /// </summary>
  [Fact]
  public void ToggleLoop_Stop_CancelsAndReportsAsNormalRun()
  {
    // Arrange: A loop with a running run.
    _transport.ToggleLoop();
    _levelGen.SetResult(EnGenResult.Running);

    // Act
    _transport.ToggleLoop();

    // Assert: Stopped and canceled; still awaiting the run's end.
    Assert.False(_transport.IsLooping);
    Assert.Equal([true, false], _view.Looping);
    Assert.Equal(nameof(ILevelGenService.Cancel), _levelGen.Calls[^1]);
    Assert.Equal(LevelGenUiState.AllDisabled, _view.LastState);
    Assert.True(_transport.IsAwaitingResult);

    // Act + Assert: The canceled run is reported as an outcome, and no new run starts.
    EndRun(EnGenResult.Cancelled);
    _transport.Update();
    Assert.Equal(LevelGenUiState.For(EnGenResult.Cancelled), _view.LastState);
    Assert.Single(_levelGen.Calls, call => call == nameof(ILevelGenService.Start));
  }

  /// <summary>
  /// Stopping a loop while it waits for the realization (no run to cancel) restores the buttons at once.
  /// </summary>
  [Fact]
  public void ToggleLoop_StopWhileWaiting_RestoresButtons()
  {
    // Arrange: A finished loop run waiting for the realization; cancel has nothing to cancel.
    _transport.ToggleLoop();
    EndRun(EnGenResult.Finished);
    _levelReal.IsInSync = false;
    _transport.Update();
    _levelGen.CancelResult = false;

    // Act
    _transport.ToggleLoop();

    // Assert: Buttons for the finished state, and nothing starts when the realization catches up.
    Assert.Equal(LevelGenUiState.For(EnGenResult.Finished), _view.LastState);
    _levelReal.IsInSync = true;
    _transport.Update();
    Assert.Single(_levelGen.Calls, call => call == nameof(ILevelGenService.Start));
  }

  #endregion

  #region Quick generate

  /// <summary>
  /// Quick generation starts with the box seed, frames, logs and waits; the next one uses the next seed.
  /// </summary>
  [Fact]
  public void QuickGenerate_StartsThenAdvancesSeed()
  {
    // Act: First quick generation.
    _transport.QuickGenerate();

    // Assert: The seed as entered; framed, logged and awaited.
    Assert.Equal("5", _view.Seed);
    Assert.Equal([EnCameraFraming.Always], _levelReal.Framings);
    Assert.Equal(LevelGenStatusMessages.ForQuickGenerateStart("5"), LastEntry);
    Assert.Single(_view.Resets);
    Assert.True(_transport.IsAwaitingResult);

    // Act: The run finishes; quick generation again.
    EndRun(EnGenResult.Finished);
    _transport.Update();
    _transport.QuickGenerate();

    // Assert: The box moved on to the next seed.
    Assert.Equal("6", _view.Seed);
    Assert.Equal("6", _levelGen.LastProps?.TextSeed);
  }

  /// <summary>
  /// Quick generation does nothing while a result is awaited or a run is paused.
  /// </summary>
  [Fact]
  public void QuickGenerate_Blocked_DoesNothing()
  {
    // Arrange + Act + Assert: Awaiting a step.
    _transport.Step();
    _transport.QuickGenerate();
    Assert.DoesNotContain(nameof(ILevelGenService.Start), _levelGen.Calls);

    // Arrange + Act + Assert: Paused.
    _levelGen.SetResult(EnGenResult.Paused);
    _transport.Update();
    _transport.QuickGenerate();
    Assert.DoesNotContain(nameof(ILevelGenService.Start), _levelGen.Calls);
  }

  /// <summary>
  /// A refused quick generation logs, keeps the seed in the box and waits for nothing.
  /// </summary>
  [Fact]
  public void QuickGenerate_Refused_Logs()
  {
    // Arrange
    _levelGen.StartResult = false;

    // Act
    _transport.QuickGenerate();

    // Assert: The failure is logged; the seed stays, and nothing is awaited or framed.
    Assert.Equal(LevelGenStatusMessages.ForQuickGenerateStartFailed("5"), LastEntry);
    Assert.Equal("5", _view.Seed);
    Assert.False(_transport.IsAwaitingResult);
    Assert.Empty(_levelReal.Framings);
  }

  /// <summary>
  /// Without a realization service, loops do not wait and nothing is framed.
  /// </summary>
  [Fact]
  public void NoRealizationService_LoopDoesNotWait()
  {
    // Arrange
    var transport = new LevelGenTransport(_levelGen, null, _log, _view);
    transport.ToggleLoop();
    EndRun(EnGenResult.Finished);

    // Act
    transport.Update();

    // Assert: The next run started at once.
    Assert.Equal(2, _levelGen.Calls.Count);
    Assert.Equal("6", _view.Seed);
  }

  #endregion

  #region Tools

  /// <summary>
  /// Brings the transport into a named state the way a user does.
  /// </summary>
  /// <param name="state">State name.</param>
  private void Enter(string state)
  {
    _transport.ApplyCurrentState();
    switch (state)
    {
      case "Idle":
        break;
      case "Running":
        _transport.Start();
        break;
      case "Pending":
        _transport.Step();
        break;
      case "Looping":
        _transport.ToggleLoop();
        break;
      default:
        _transport.Start();
        EndRun(Enum.Parse<EnGenResult>(state));
        _transport.Update();
        break;
    }
    _levelGen.Calls.Clear();
  }

  /// <summary>
  /// A command of a tool is accepted exactly when its button is enabled; a refused one changes and logs nothing. "Next" has no
  /// button: it needs what F5 needs.
  /// </summary>
  /// <param name="state">State (see <see cref="Enter"/>).</param>
  /// <param name="allowed">Commands possible in it.</param>
  [Theory]
  [InlineData("Idle", "Start Step LoopOn Next")]
  [InlineData("Running", "Pause Stop")]
  [InlineData("Pending", "")]
  [InlineData("Paused", "Start Step Stop Clear")]
  [InlineData("Finished", "Start Step Clear LoopOn Next")]
  [InlineData("Cancelled", "Start Step Clear LoopOn Next")]
  [InlineData("Error", "Start Step Clear LoopOn")]
  [InlineData("ValidationError", "Start Step Clear LoopOn")]
  [InlineData("Looping", "LoopOff")]
  public void Execute_AcceptedExactlyWhenButtonEnabled(string state, string allowed)
  {
    foreach (EnLevelGenCommand command in Enum.GetValues<EnLevelGenCommand>())
    {
      // Arrange: Fresh objects for every command.
      var test = new LevelGenTransportTests();
      test.Enter(state);
      int entries = test._log.Entries.Count;
      bool listed = test._transport.State.PossibleCommands.Contains(command);

      // Act
      LevelGenCommandResult result = test._transport.Execute(command);

      // Assert: Accepted and listed as possible as expected; the log names the tool, or a reason is given and nothing happened.
      bool expected = allowed.Split(' ').Contains(command.ToString());
      Assert.True(expected == (result.Outcome == EnLevelGenCommandOutcome.Accepted), $"{command} while {state}: {result}");
      Assert.True(expected == listed, $"{command} while {state}: listed as possible is {listed}.");
      if (expected)
      {
        Assert.Equal(LevelGenStatusMessages.ForToolCommand(command), test._log.Entries[entries]);
      }
      else
      {
        Assert.Equal(EnLevelGenCommandOutcome.Refused, result.Outcome);
        Assert.False(string.IsNullOrEmpty(result.Reason));
        Assert.Empty(test._levelGen.Calls);
        Assert.Equal(entries, test._log.Entries.Count);
      }
    }
  }

  /// <summary>
  /// Before the panel is built nothing is possible.
  /// </summary>
  [Fact]
  public void Execute_BeforeBuild_Refused()
  {
    // Act + Assert: Nothing is listed as possible, and nothing reaches the service.
    Assert.Empty(_transport.State.PossibleCommands);
    Assert.Equal(EnLevelGenCommandOutcome.Refused, _transport.Execute(EnLevelGenCommand.Next).Outcome);
    Assert.Equal(EnLevelGenCommandOutcome.Refused, _transport.Execute(EnLevelGenCommand.Start).Outcome);
    Assert.Empty(_levelGen.Calls);
  }

  /// <summary>
  /// A start of a tool does what a click does, after a line that names the tool.
  /// </summary>
  [Fact]
  public void Execute_Start_SameAsClick()
  {
    // Arrange
    _transport.ApplyCurrentState();
    var lines = new List<LevelGenLogLine>();
    _transport.LogLineAdded += (_, line) => lines.Add(line);

    // Act
    LevelGenCommandResult result = _transport.Execute(EnLevelGenCommand.Start);

    // Assert: Everything a click does, with the tool's line first; the forms are not filled.
    Assert.Equal(LevelGenCommandResult.Accepted, result);
    Assert.Equal([EnCameraFraming.Always], _levelReal.Framings);
    Assert.Equal(LevelGenUiState.For(EnGenResult.Running), _view.LastState);
    Assert.True(_transport.IsAwaitingResult);
    Assert.Equal([LevelGenStatusMessages.ForToolCommand(EnLevelGenCommand.Start), LevelGenStatusMessages.ForStart(false, true, "5")],
                 _log.Entries);
    Assert.Equal(_log.Entries.Select(entry => new LevelGenLogLine(entry.Severity.ToString(), entry.Text)), lines);
    Assert.Empty(_view.Shown);
  }

  /// <summary>
  /// Given values go into the forms and the run; the others stay.
  /// </summary>
  [Fact]
  public void Execute_WithInputs_ChangesOnlyThose()
  {
    // Arrange
    _transport.ApplyCurrentState();

    // Act: First two values, then two others.
    _transport.Execute(EnLevelGenCommand.Start, new LevelGenCommandInputs("mordor", Overrides: new LevelGenConfigOverrides(EnGraphBuilder.Linear)));
    EndRun(EnGenResult.Finished);
    _transport.Update();
    _transport.Execute(EnLevelGenCommand.Step, new LevelGenCommandInputs(Difficulty: 15, ManyThemes: true));

    // Assert: The seed and builder of the first call are kept, and the forms filled once per call.
    Assert.Equal(PropMain.Default with { TextSeed = "mordor", Difficulty = 15, ManyThemes = true }, _levelGen.LastProps);
    Assert.Equal(new LevelGenConfigOverrides(EnGraphBuilder.Linear, DefaultStart), _levelGen.LastOverrides);
    Assert.Equal(2, _view.Shown.Count);

    // Act + Assert: "No override" sets the builder back; the form stays on.
    EndRun(EnGenResult.Finished);
    _transport.Update();
    _transport.Execute(EnLevelGenCommand.LoopOn, new LevelGenCommandInputs(Overrides: LevelGenConfigOverrides.None));
    Assert.Equal(new LevelGenConfigOverrides(null, DefaultStart), _levelGen.LastOverrides);
    Assert.Equal(new DatConfigFormSettings { Active = true }, _view.Shown[^1].Configuration);
  }

  /// <summary>
  /// Values the form cannot show, and values for a command that takes none, are invalid.
  /// </summary>
  [Fact]
  public void Execute_UnusableInputs_Invalid()
  {
    // Arrange
    _transport.ApplyCurrentState();

    // Act
    LevelGenCommandResult difficulty = _transport.Execute(EnLevelGenCommand.Start, new LevelGenCommandInputs(Difficulty: 7));
    LevelGenCommandResult loopOff = _transport.Execute(EnLevelGenCommand.LoopOff, new LevelGenCommandInputs("a"));

    // Assert: Both invalid; the reason lists the difficulties on offer, and nothing happened.
    Assert.Equal(EnLevelGenCommandOutcome.InvalidInputs, difficulty.Outcome);
    Assert.Contains("0, 5, 10, 15, 20", difficulty.Reason);
    Assert.Equal(EnLevelGenCommandOutcome.InvalidInputs, loopOff.Outcome);
    Assert.Empty(_levelGen.Calls);
    Assert.Empty(_view.Shown);
  }

  /// <summary>
  /// A paused run would ignore the values, so they are refused instead of only changing the hidden forms.
  /// </summary>
  [Fact]
  public void Execute_InputsForPausedRun_Refused()
  {
    // Arrange
    Enter("Paused");

    // Act
    LevelGenCommandResult result = _transport.Execute(EnLevelGenCommand.Start, new LevelGenCommandInputs("mordor"));

    // Assert: Refused, with nothing started or filled in.
    Assert.Equal(EnLevelGenCommandOutcome.Refused, result.Outcome);
    Assert.Empty(_levelGen.Calls);
    Assert.Empty(_view.Shown);
  }

  /// <summary>
  /// A command the service refuses is reported with the message in the log.
  /// </summary>
  /// <param name="command">Command.</param>
  [Theory]
  [InlineData(EnLevelGenCommand.Start)]
  [InlineData(EnLevelGenCommand.Step)]
  [InlineData(EnLevelGenCommand.LoopOn)]
  [InlineData(EnLevelGenCommand.Next)]
  public void Execute_ServiceRefuses_ReasonFromLog(EnLevelGenCommand command)
  {
    // Arrange
    _transport.ApplyCurrentState();
    _levelGen.StartResult = false;
    _levelGen.StepResult = false;

    // Act
    LevelGenCommandResult result = _transport.Execute(command);

    // Assert: Refused with the text of the last message, which is an error.
    Assert.Equal(LevelGenCommandResult.Refused(LastEntry.Text), result);
    Assert.Equal(EnStatusSeverity.Error, LastEntry.Severity);
  }

  /// <summary>
  /// "Next" of a tool does what F5 does, after a line that names the tool.
  /// </summary>
  [Fact]
  public void Execute_Next_SameAsF5()
  {
    // Arrange: The seed in the form was generated already.
    Enter("Finished");
    int entries = _log.Entries.Count;

    // Act
    LevelGenCommandResult result = _transport.Execute(EnLevelGenCommand.Next);

    // Assert: The next seed, and the tool's line before that of F5.
    Assert.Equal(LevelGenCommandResult.Accepted, result);
    Assert.Equal("6", _view.Seed);
    Assert.Equal([LevelGenStatusMessages.ForToolCommand(EnLevelGenCommand.Next), LevelGenStatusMessages.ForQuickGenerateStart("6")],
                 _log.Entries.Skip(entries));
  }

  /// <summary>
  /// "Next" is pickier than Start; the reason tells the way out.
  /// </summary>
  /// <param name="state">State (see <see cref="Enter"/>).</param>
  /// <param name="reason">Text the reason must contain.</param>
  [Theory]
  [InlineData("Paused", "Continue or stop it first")]
  [InlineData("ValidationError", "failed run (ValidationError)")]
  [InlineData("Looping", "loop runs")]
  public void Execute_NextNotPossible_ReasonTellsWhy(string state, string reason)
  {
    // Arrange
    Enter(state);

    // Act + Assert: The reason fits the state.
    Assert.Contains(reason, _transport.Execute(EnLevelGenCommand.Next).Reason);
  }

  /// <summary>
  /// An empty seed is not "keep": it blanks the box, so the library takes the seed from the current time.
  /// </summary>
  [Fact]
  public void Execute_EmptySeed_BlanksTheBox()
  {
    // Arrange
    _transport.ApplyCurrentState();

    // Act
    LevelGenCommandResult result = _transport.Execute(EnLevelGenCommand.Start, new LevelGenCommandInputs(Seed: ""));

    // Assert: Accepted; the seed is empty in the box and in the run.
    Assert.Equal(LevelGenCommandResult.Accepted, result);
    Assert.Equal("", _view.Seed);
    Assert.Equal("", _levelGen.LastProps?.TextSeed);
  }

  /// <summary>
  /// Forms change exactly while the panel shows them, without a run; the user is told.
  /// </summary>
  /// <param name="state">State (see <see cref="Enter"/>).</param>
  /// <param name="possible">Whether the panel shows the forms.</param>
  [Theory]
  [InlineData("Idle", true)]
  [InlineData("Finished", true)]
  [InlineData("Error", true)]
  [InlineData("Running", false)]
  [InlineData("Paused", false)]
  [InlineData("Pending", false)]
  [InlineData("Looping", false)]
  public void SetForms_OnlyWhileShown(string state, bool possible)
  {
    // Arrange
    Enter(state);
    int entries = _log.Entries.Count;

    // Act
    LevelGenCommandResult result = _transport.SetForms(new LevelGenCommandInputs("mordor", ManyThemes: true));

    // Assert: Never a run; the forms and one line in the log change only when possible.
    Assert.Equal(possible, _transport.Forms?.CanChange);
    Assert.Empty(_levelGen.Calls);
    if (possible)
    {
      Assert.Equal(LevelGenCommandResult.Accepted, result);
      Assert.Equal(PropMain.Default with { TextSeed = "mordor", ManyThemes = true }, _transport.Forms?.Values.Properties);
      Assert.Equal([LevelGenStatusMessages.ToolForms], _log.Entries.Skip(entries));
    }
    else
    {
      Assert.Equal(EnLevelGenCommandOutcome.Refused, result.Outcome);
      Assert.Contains("forms cannot be changed", result.Reason);
      Assert.Empty(_view.Shown);
      Assert.Equal(entries, _log.Entries.Count);
    }
  }

  /// <summary>
  /// Nothing to change, or a value the form cannot show, is invalid.
  /// </summary>
  [Fact]
  public void SetForms_UnusableInputs_Invalid()
  {
    // Arrange
    _transport.ApplyCurrentState();

    // Act + Assert: Both invalid, with nothing filled in or logged.
    Assert.Equal(EnLevelGenCommandOutcome.InvalidInputs, _transport.SetForms(new LevelGenCommandInputs()).Outcome);
    Assert.Equal(EnLevelGenCommandOutcome.InvalidInputs, _transport.SetForms(new LevelGenCommandInputs(Difficulty: 7)).Outcome);
    Assert.Empty(_view.Shown);
    Assert.Empty(_log.Entries);
  }

  /// <summary>
  /// A tool reads the lines oldest first; when it clears them, a line tells the user who did it.
  /// </summary>
  [Fact]
  public void Log_ReadAndCleared()
  {
    // Arrange
    _log.Add("one");
    _log.Add("two", EnStatusSeverity.Error);

    // Act + Assert: Both lines in order; the clear removes both and leaves its own.
    Assert.Equal([new LevelGenLogLine("Info", "one"), new LevelGenLogLine("Error", "two")], _transport.LogLines);
    Assert.Equal(2, _transport.ClearLog());
    Assert.Equal([LevelGenStatusMessages.ToolLogCleared], _log.Entries);
  }

  /// <summary>
  /// The state tells about the loop and whether all is finished.
  /// </summary>
  [Fact]
  public void State_TellsLoopAndSettled()
  {
    // Arrange
    _transport.ApplyCurrentState();
    LevelGenControlState idle = _transport.State;

    // Act
    _transport.ToggleLoop();

    // Assert: Settled before the loop, not during it.
    Assert.Equal((false, true), (idle.IsLooping, idle.IsSettled));
    Assert.Equal((true, false), (_transport.State.IsLooping, _transport.State.IsSettled));
  }

  /// <summary>
  /// Settled means: no run, no loop, and the level is drawn.
  /// </summary>
  [Fact]
  public void IsSettled_OnlyWhenNothingGoesOn()
  {
    // Arrange + Assert: Idle.
    Assert.True(_transport.IsSettled);

    // Act + Assert: Running, ended but not drawn, drawn.
    _transport.Start();
    Assert.False(_transport.IsSettled);
    EndRun(EnGenResult.Finished);
    _levelReal.IsInSync = false;
    _transport.Update();
    Assert.False(_transport.IsSettled);
    _levelReal.IsInSync = true;
    Assert.True(_transport.IsSettled);

    // Act + Assert: A loop never settles, also between two runs.
    _transport.ToggleLoop();
    EndRun(EnGenResult.Finished);
    _levelReal.IsInSync = false;
    _transport.Update();
    _levelReal.IsInSync = true;
    Assert.False(_transport.IsAwaitingResult);
    Assert.False(_transport.IsSettled);
  }

  /// <summary>
  /// An import of a tool is shown and logged like one of the Maps panel; during a run it is refused.
  /// </summary>
  [Fact]
  public void ImportMap_LikeMapsPanelOrRefused()
  {
    // Arrange
    ImportedMap map = GeneratedMap("41", 5, EnPhase.Completed, "Complete.");
    var imported = new List<ImportedMap>();
    _transport.Imported += (_, importedMap) => imported.Add(importedMap);

    // Act + Assert: Refused while a run is running.
    Enter("Running");
    Assert.Equal(EnLevelGenCommandOutcome.Refused, _transport.ImportMap(map).Outcome);
    Assert.Empty(_levelGen.Calls);
    Assert.Empty(imported);

    // Act + Assert: Shown once it ended, and told to whoever remembers it for the next start.
    EndRun(EnGenResult.Finished);
    _transport.Update();
    Assert.Equal(LevelGenCommandResult.Accepted, _transport.ImportMap(map));
    Assert.Same(map, _levelGen.CurrentImport);
    Assert.Equal("41", _view.Seed);
    Assert.Contains(LevelGenStatusMessages.ToolImport, _log.Entries);
    Assert.Same(map, Assert.Single(imported));
  }

  #endregion

  #region Maps

  /// <summary>
  /// An idle transport imports: the service takes the map, the camera frames it, the buttons follow and the import is
  /// logged with its counts and issues.
  /// </summary>
  [Fact]
  public void Import_Idle_FramesAndLogs()
  {
    // Arrange: An incomplete map with one warning.
    var world = new LilWorld { Phase = EnPhase.Map };
    var map = new ImportedMap(@"C:\maps\a.lilmap", world, [], "No reason.");
    _levelGen.CurrentStatus = GenerationStatus.Default with
    {
      ValidationIssues = [new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w")],
    };
    _levelGen.ImportResult = true;
    Assert.True(_transport.CanImport);

    // Act
    bool imported = _transport.Import(map);

    // Assert: Taken, framed, and logged with its phase, its warning and the reason why it can't be continued.
    Assert.True(imported);
    Assert.Same(map, _levelGen.CurrentImport);
    Assert.Equal([EnCameraFraming.Always], _levelReal.Framings);
    Assert.Equal(LevelGenUiState.For(EnGenResult.Finished), _view.LastState);
    Assert.Equal(LevelGenStatusMessages.ForImport(map.FilePath, EnGenResult.Finished, EnPhase.Map, 0, 0, 0,
                                                  LevelMapCounts.Of(world.Map), 0, 1, "No reason."), LastEntry);

    // Assert: The map has no properties, so the forms stay as they are.
    Assert.Empty(_view.Shown);
    Assert.Equal("5", _view.Seed);
  }

  /// <summary>
  /// The map of the last session is shown with its buttons and logged, but the camera and the forms stay as restored.
  /// </summary>
  [Fact]
  public void Restore_Idle_KeepsCameraAndForms()
  {
    // Arrange: A paused map with other properties than the forms.
    ImportedMap map = GeneratedMap("mordor", 7, EnPhase.Map, null);
    _levelGen.ImportedStatus = EnGenResult.Paused;
    _transport.Imported += (_, _) => Assert.Fail("Restoring is no import.");

    // Act
    Assert.True(_transport.Restore(map));

    // Assert: Taken, with the buttons of a paused run and its line in the log.
    Assert.Same(map, _levelGen.CurrentImport);
    Assert.Equal(LevelGenUiState.For(EnGenResult.Paused), _view.LastState);
    Assert.Equal(LevelGenStatusMessages.ForImport(map.FilePath, EnGenResult.Paused, EnPhase.Map, 0, 0, 0,
                                                  LevelMapCounts.Of(map.World.Map), 0, 0, null), LastEntry);

    // Assert: Nothing framed or filled in.
    Assert.Empty(_levelReal.Framings);
    Assert.Empty(_view.Shown);
    Assert.Equal("5", _view.Seed);
  }

  /// <summary>
  /// The map of the last session doesn't replace a run the user has started already.
  /// </summary>
  [Fact]
  public void Restore_Busy_Refused()
  {
    // Arrange
    _transport.Start();
    int entries = _log.Entries.Count;

    // Act
    bool restored = _transport.Restore(GeneratedMap("mordor", 5, EnPhase.Map, null));

    // Assert: Refused without asking the service or logging.
    Assert.False(restored);
    Assert.DoesNotContain(nameof(ILevelGenService.Import), _levelGen.Calls);
    Assert.Equal(entries, _log.Entries.Count);
  }

  /// <summary>
  /// A paused map is imported with the buttons of a paused run and its settings in the (hidden) forms.
  /// </summary>
  [Fact]
  public void Import_PausedMap_PausedStateAndFilledForms()
  {
    // Arrange
    ImportedMap map = GeneratedMap("mordor", 5, EnPhase.Map, null);
    _levelGen.ImportedStatus = EnGenResult.Paused;

    // Act
    Assert.True(_transport.Import(map));

    // Assert: Buttons of a paused run, the forms filled from the map, nothing awaited.
    Assert.Equal(LevelGenUiState.For(EnGenResult.Paused), _view.LastState);
    Assert.Equal(map.World.Meta.Props, Assert.Single(_view.Shown).Properties);
    Assert.False(_transport.IsAwaitingResult);
    Assert.Equal(LevelGenStatusMessages.ForImport(map.FilePath, EnGenResult.Paused, EnPhase.Map, 0, 0, 0,
                                                  LevelMapCounts.Of(map.World.Map), 0, 0, null), LastEntry);
  }

  /// <summary>
  /// After the import of a complete map its seed is in the form, so quick generation goes on to the next one.
  /// </summary>
  [Fact]
  public void Import_CompleteMap_QuickGenerateUsesNextSeed()
  {
    // Arrange
    Assert.True(_transport.Import(GeneratedMap("41", 5, EnPhase.Completed, "Complete.")));
    Assert.Equal("41", _view.Seed);
    Assert.Single(_view.Shown);

    // Act
    _transport.QuickGenerate();

    // Assert: The seed after the map's.
    Assert.Equal("42", _levelGen.LastProps?.TextSeed);
  }

  /// <summary>
  /// Forms that can't describe the map exactly are filled anyway, and a warning follows the import message.
  /// </summary>
  [Fact]
  public void Import_FormsCannotReproduceMap_Warned()
  {
    // Arrange: No preset has difficulty 7.
    ImportedMap map = GeneratedMap("mordor", 7, EnPhase.Completed, "Complete.");

    // Act
    Assert.True(_transport.Import(map));

    // Assert: The forms are filled; the warning comes after the import message.
    Assert.Equal("mordor", _view.Seed);
    Assert.Equal(2, _log.Entries.Count);
    Assert.Contains(map.FilePath, _log.Entries[0].Text);
    Assert.Equal(LevelGenStatusMessages.ImportedFormDiffers, LastEntry);
  }

  /// <summary>
  /// The map's catalog is compared with that of new runs: when they differ, the warning comes too.
  /// </summary>
  [Fact]
  public void Import_MapWithOtherCatalog_Warned()
  {
    // Arrange
    ImportedMap map = GeneratedMap("mordor", 5, EnPhase.Completed, "Complete.");
    map.World.Meta.Catalog = TestCatalogs.WithExtraMaterial();

    // Act
    Assert.True(_transport.Import(map));

    // Assert: The warning; none once new runs use the same catalog.
    Assert.Equal(LevelGenStatusMessages.ImportedFormDiffers, LastEntry);
    _levelGen.Catalogs.Contents[FakeCatalogLibrary.First] = LoadedCatalog.Usable(TestCatalogs.WithExtraMaterial());
    Assert.True(_transport.Import(map));
    Assert.NotEqual(LevelGenStatusMessages.ImportedFormDiffers, LastEntry);
  }

  #region What the map starts with

  /// <summary>
  /// Fills in what the map starts with, as the user does.
  /// </summary>
  /// <param name="start">Values.</param>
  /// <param name="active">Whether the Configuration form is active.</param>
  private void FillStart(DatStartFormSettings start, bool active = true) => _view.ShowSettings(DatLevelGenSettings.Default with
  {
    Properties = _view.BuildProps(),
    Configuration = new DatConfigFormSettings { Active = active },
    Start = start,
  });

  /// <summary>
  /// Gives a command as the user does.
  /// </summary>
  /// <param name="way">Start, Step, Loop or F5.</param>
  private void Give(string way)
  {
    switch (way)
    {
      case "Start":
        _transport.Start();
        break;
      case "Step":
        _transport.Step();
        break;
      case "Loop":
        _transport.ToggleLoop();
        break;
      default:
        _transport.QuickGenerate();
        break;
    }
  }

  /// <summary>
  /// What the map starts with reaches every new run while the Configuration form is active.
  /// </summary>
  /// <param name="way">How the run is started.</param>
  [Theory]
  [InlineData("Start")]
  [InlineData("Step")]
  [InlineData("Loop")]
  [InlineData("F5")]
  public void NewRun_StartFormFilled_ReachesIt(string way)
  {
    // Arrange
    FillStart(new DatStartFormSettings { Builder = FakeCatalogLibrary.RoomBuilder, Size = "4 x 7 x 3", Tags = "m.grand" });

    // Act
    Give(way);

    // Assert
    Assert.Equal(new LevelGenConfigOverrides(null, new CnfMapStart { Builder = FakeCatalogLibrary.RoomBuilder, Size = new LilPoint(4, 7, 3), Tags = ["m.grand"] }),
                 _levelGen.LastOverrides);
  }

  /// <summary>
  /// While the Configuration form is off, its values neither reach a run nor stop it, also when they can't be used. The map starts with
  /// the first builder of the picked catalog.
  /// </summary>
  /// <param name="way">How the run is started.</param>
  [Theory]
  [InlineData("Start")]
  [InlineData("Step")]
  [InlineData("Loop")]
  [InlineData("F5")]
  public void NewRun_FormOff_StartsAsUsual(string way)
  {
    foreach ((string catalog, string builder) in new[] { (FakeCatalogLibrary.First, StartForm.LibraryBuilder), (FakeCatalogLibrary.Second, FakeCatalogLibrary.RoomBuilder) })
    {
      // Arrange
      _transport.ApplyCurrentState();
      _levelGen.Catalogs.Select(catalog);
      FillStart(new DatStartFormSettings { Builder = FakeCatalogLibrary.RoomBuilder, Size = "big", Tags = "m.grand" }, active: false);

      // Act
      Give(way);

      // Assert
      Assert.Equal(new LevelGenConfigOverrides(null, new CnfMapStart { Builder = builder }), _levelGen.LastOverrides);

      // Clean up: ready for the next catalog.
      if (way == "Loop") _transport.ToggleLoop();
      EndRun(EnGenResult.Finished);
      _transport.Update();
    }
  }

  /// <summary>
  /// A value from a tool switches the form on, since it would have no effect otherwise; one left to the library doesn't, and what the tool
  /// says about the form itself comes first.
  /// </summary>
  [Fact]
  public void Tool_GivesValues_SwitchesTheFormOn()
  {
    (string Name, LevelGenCommandInputs Inputs, bool WasActive, bool Active)[] cases =
    [
      ("graph builder", new(Overrides: new LevelGenConfigOverrides(EnGraphBuilder.Linear)), false, true),
      ("builder", new(Start: new LevelGenStartInputs(FakeCatalogLibrary.RoomBuilder)), false, true),
      ("size", new(Start: new LevelGenStartInputs(Size: "4 x 7 x 3")), false, true),
      ("tags", new(Start: new LevelGenStartInputs(Tags: "m.grand")), false, true),
      ("graph", new(Start: new LevelGenStartInputs(Graph: EnStartGraph.No)), false, true),
      ("all left to the library", new(Overrides: LevelGenConfigOverrides.None, Start: new LevelGenStartInputs("", "", "", "", "", "", EnStartGraph.Automatic)), false, false),
      ("left to the library, on", new(Overrides: LevelGenConfigOverrides.None), true, true),
      ("seed", new("7"), false, false),
      ("seed, on", new("7"), true, true),
      ("value, but off", new(Start: new LevelGenStartInputs(Size: "4 x 7 x 3"), OverrideActive: false), false, false),
      ("only on", new(OverrideActive: true), false, true),
      ("only off", new(OverrideActive: false), true, false),
    ];
    _transport.ApplyCurrentState();
    foreach ((string name, LevelGenCommandInputs inputs, bool wasActive, bool active) in cases)
    {
      // Arrange
      FillStart(new DatStartFormSettings { Zone = "" }, wasActive);

      // Act
      LevelGenCommandResult result = _transport.SetForms(inputs);

      // Assert: Accepted, and the given values are in the form in any case.
      Assert.True(result.Outcome == EnLevelGenCommandOutcome.Accepted, $"{name}: {result.Reason}");
      Assert.True(_transport.Forms?.Values.Configuration.Active == active, name);
      Assert.True(_transport.Forms?.Values.Start.Size == (inputs.Start?.Size ?? string.Empty), name);
    }
  }

  /// <summary>
  /// A text that can't be used stops every way to start a run before a seed is used up, and the log tells why.
  /// </summary>
  /// <param name="way">How the run is started; tools use the names of their commands.</param>
  [Theory]
  [InlineData("Start")]
  [InlineData("Step")]
  [InlineData("Loop")]
  [InlineData("F5")]
  [InlineData("tool")]
  public void NewRun_StartFormUnusable_NothingStarts(string way)
  {
    // Arrange: The seed was generated already, so F5 would go on to the next one.
    EndRun(EnGenResult.Finished);
    _levelGen.CurrentRunInputs = _levelGen.CurrentRunInputs! with { Props = PropMain.Default with { TextSeed = "5" } };
    _transport.ApplyCurrentState();
    FillStart(new DatStartFormSettings { Size = "big" });

    // Act + Assert
    if (way == "tool")
    {
      foreach (EnLevelGenCommand command in new[] { EnLevelGenCommand.Start, EnLevelGenCommand.Step, EnLevelGenCommand.LoopOn, EnLevelGenCommand.Next })
      {
        LevelGenCommandResult result = _transport.Execute(command);
        Assert.Equal(EnLevelGenCommandOutcome.Refused, result.Outcome);
        Assert.Contains("\"big\"", result.Reason);
        Assert.DoesNotContain(command, _transport.State.PossibleCommands);
      }
    }
    else
    {
      Give(way);
      Assert.Equal(EnStatusSeverity.Error, LastEntry.Severity);
      Assert.Contains("\"big\"", LastEntry.Text);
    }
    Assert.Empty(_levelGen.Calls);
    Assert.Equal("5", _view.Seed);
    Assert.False(_transport.IsAwaitingResult);
    Assert.False(_transport.IsLooping);
  }

  /// <summary>
  /// A paused run has its own start, so a text that can't be used doesn't keep it from continuing.
  /// </summary>
  /// <param name="step">Whether it continues by a step.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void PausedRun_StartFormUnusable_Continues(bool step)
  {
    // Arrange
    _levelGen.SetResult(EnGenResult.Paused);
    FillStart(new DatStartFormSettings { Tags = "washing" });

    // Act + Assert
    Assert.True(step ? _transport.Step() : _transport.Start());
    Assert.Null(_levelGen.LastOverrides?.Start);
  }

  /// <summary>
  /// Values of a tool go into the form and the run; the others stay. They are judged together with the form: a right size of the tool
  /// takes the place of a wrong one.
  /// </summary>
  [Fact]
  public void Tool_GivesStart_ChangesOnlyThat()
  {
    // Arrange
    _transport.ApplyCurrentState();
    FillStart(new DatStartFormSettings { Size = "big", Tags = "m.grand" });

    // Act
    LevelGenCommandResult result = _transport.Execute(
      EnLevelGenCommand.Start, new LevelGenCommandInputs(Start: new LevelGenStartInputs(FakeCatalogLibrary.RoomBuilder, "4 x 7 x 3", Graph: EnStartGraph.Yes)));

    // Assert
    Assert.Equal(EnLevelGenCommandOutcome.Accepted, result.Outcome);
    var state = new DatStartFormSettings { Builder = FakeCatalogLibrary.RoomBuilder, Size = "4 x 7 x 3", Tags = "m.grand", Graph = EnStartGraph.Yes };
    Assert.Equal(state, _transport.Forms?.Values.Start);
    Assert.Equal(new CnfMapStart { Builder = FakeCatalogLibrary.RoomBuilder, Size = new LilPoint(4, 7, 3), Tags = ["m.grand"], UseGraph = true },
                 _levelGen.LastOverrides?.Start);
  }

  /// <summary>
  /// Values the form doesn't offer are invalid, also when only the catalog given with them lacks them, and nothing changes.
  /// </summary>
  [Fact]
  public void Tool_GivesUnusableStart_NothingChanges()
  {
    // Arrange
    _transport.ApplyCurrentState();
    LevelGenCommandInputs[] wrong =
    [
      new(Start: new LevelGenStartInputs(Builder: "room.attic")),
      new(Start: new LevelGenStartInputs(Size: "big")),
      new(Start: new LevelGenStartInputs(Theme: "nowhere")),
      new(Catalog: FakeCatalogLibrary.Second, Start: new LevelGenStartInputs(Builder: FakeCatalogLibrary.FirstOnlyBuilder)),
    ];

    foreach (LevelGenCommandInputs inputs in wrong)
    {
      // Act + Assert
      Assert.Equal(EnLevelGenCommandOutcome.InvalidInputs, _transport.SetForms(inputs).Outcome);
      Assert.Equal(EnLevelGenCommandOutcome.InvalidInputs, _transport.Execute(EnLevelGenCommand.Start, inputs).Outcome);
    }
    Assert.Empty(_view.Shown);
    Assert.Empty(_levelGen.Calls);
    Assert.Equal(FakeCatalogLibrary.First, _levelGen.Catalogs.Selected.Id);

    // Act + Assert: The first catalog has it.
    Assert.Equal(EnLevelGenCommandOutcome.Accepted,
                 _transport.SetForms(new LevelGenCommandInputs(Start: new LevelGenStartInputs(Builder: FakeCatalogLibrary.FirstOnlyBuilder))).Outcome);
  }

  /// <summary>
  /// Another catalog given by a tool takes away what it lacks; the rest stays.
  /// </summary>
  [Fact]
  public void Tool_GivesCatalog_StartFollows()
  {
    // Arrange
    _transport.ApplyCurrentState();
    FillStart(new DatStartFormSettings { Builder = FakeCatalogLibrary.FirstOnlyBuilder, Size = "4 x 7 x 3" });

    // Act
    Assert.Equal(EnLevelGenCommandOutcome.Accepted, _transport.SetForms(new LevelGenCommandInputs(Catalog: FakeCatalogLibrary.Second)).Outcome);

    // Assert
    Assert.Equal(new DatStartFormSettings { Size = "4 x 7 x 3" }, _transport.Forms?.Values.Start);
    Assert.Equal([FakeCatalogLibrary.RoomBuilder, StartForm.LibraryBuilder], _transport.Forms?.StartChoices.Builders);
  }

  #endregion

  #region Catalogs

  /// <summary>
  /// The map's catalog is picked in the form when the editor has it, also for a map without properties, and compared with the map's. So
  /// no warning comes when they are the same.
  /// </summary>
  /// <param name="hasProps">Whether the map holds its properties.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Import_MapOfOtherCatalog_PicksIt(bool hasProps)
  {
    // Arrange
    ImportedMap map = GeneratedMap("mordor", 5, EnPhase.Completed, "Complete.");
    map.World.Meta.Catalog = TestCatalogs.WithId("SECOND");
    _levelGen.Catalogs.Contents[FakeCatalogLibrary.Second] = LoadedCatalog.Usable(map.World.Meta.Catalog);
    if (!hasProps) map.World.Meta.Props = null;

    // Act
    Assert.True(_transport.Import(map));

    // Assert
    Assert.Equal(FakeCatalogLibrary.Second, _levelGen.Catalogs.Selected.Id);
    Assert.Equal(FakeCatalogLibrary.Second, Assert.Single(_view.Shown).Catalog);
    Assert.Equal(hasProps ? "mordor" : "5", _view.Seed);
    Assert.NotEqual(LevelGenStatusMessages.ImportedFormDiffers, LastEntry);
  }

  /// <summary>
  /// A map of a catalog that the editor doesn't have leaves the pick alone.
  /// </summary>
  [Fact]
  public void Import_MapOfUnknownCatalog_KeepsPick()
  {
    // Arrange
    _levelGen.Catalogs.Select(FakeCatalogLibrary.Second);
    ImportedMap map = GeneratedMap("mordor", 5, EnPhase.Completed, "Complete.");
    map.World.Meta.Catalog = TestCatalogs.WithId("third");

    // Act
    Assert.True(_transport.Import(map));

    // Assert: The form can't describe the map then.
    Assert.Equal(FakeCatalogLibrary.Second, _levelGen.Catalogs.Selected.Id);
    Assert.Equal(FakeCatalogLibrary.Second, _view.Shown[^1].Catalog);
    Assert.Equal(LevelGenStatusMessages.ImportedFormDiffers, LastEntry);
  }

  /// <summary>
  /// A catalog given by a tool is picked, in the form too, with a run or without.
  /// </summary>
  [Fact]
  public void Tool_GivesCatalog_Picked()
  {
    // Arrange: The catalog picked at first can't be used, which must not matter.
    _levelGen.LoseCatalog("First.");
    _transport.ApplyCurrentState();

    // Act + Assert: The forms only.
    Assert.Equal(EnLevelGenCommandOutcome.Accepted, _transport.SetForms(new LevelGenCommandInputs(Catalog: "Second")).Outcome);
    Assert.Equal(FakeCatalogLibrary.Second, _levelGen.Catalogs.Selected.Id);
    Assert.Empty(_levelGen.Calls);
    Assert.Equal(_levelGen.Catalogs.Sources, _transport.Forms?.Catalogs);

    // Act + Assert: With a run.
    _levelGen.Catalogs.Select(FakeCatalogLibrary.First);
    Assert.Equal(EnLevelGenCommandOutcome.Accepted,
                 _transport.Execute(EnLevelGenCommand.Start, new LevelGenCommandInputs(Catalog: FakeCatalogLibrary.Second)).Outcome);
    Assert.Equal(FakeCatalogLibrary.Second, _levelGen.Catalogs.Selected.Id);
    Assert.Equal([nameof(ILevelGenService.Start)], _levelGen.Calls);
  }

  /// <summary>
  /// A catalog that doesn't exist is invalid; a run with a broken one is refused. The pick and the forms stay.
  /// </summary>
  [Fact]
  public void Tool_GivesUnusableCatalog_NothingChanges()
  {
    // Arrange
    _levelGen.Catalogs.Break(FakeCatalogLibrary.Second, "Broken.");
    _transport.ApplyCurrentState();
    var unknown = new LevelGenCommandInputs("7", Catalog: "third");
    var broken = new LevelGenCommandInputs("7", Catalog: FakeCatalogLibrary.Second);

    // Act + Assert: Unknown; the reason lists the ids on offer.
    foreach (LevelGenCommandResult result in new[] { _transport.SetForms(unknown), _transport.Execute(EnLevelGenCommand.Start, unknown) })
    {
      Assert.Equal(EnLevelGenCommandOutcome.InvalidInputs, result.Outcome);
      Assert.Contains($"{FakeCatalogLibrary.First}, {FakeCatalogLibrary.Second}", result.Reason);
    }

    // Act + Assert: Broken.
    foreach (EnLevelGenCommand command in new[] { EnLevelGenCommand.Start, EnLevelGenCommand.Step, EnLevelGenCommand.LoopOn })
    {
      LevelGenCommandResult result = _transport.Execute(command, broken);
      Assert.Equal(EnLevelGenCommandOutcome.Refused, result.Outcome);
      Assert.Equal("The theme catalog can't be used: Broken.", result.Reason);
    }

    // Assert
    Assert.Equal(FakeCatalogLibrary.First, _levelGen.Catalogs.Selected.Id);
    Assert.Empty(_view.Shown);
    Assert.Empty(_levelGen.Calls);
    Assert.Empty(_log.Entries);
  }

  /// <summary>
  /// The problems of a catalog are logged when it is first picked, and never again. A good catalog logs nothing.
  /// </summary>
  [Fact]
  public void Update_BrokenCatalog_LoggedOnce()
  {
    // Act + Assert: All is well.
    _levelGen.Catalogs.Break(FakeCatalogLibrary.Second, "First.", "Second.");
    _transport.Update();
    Assert.Empty(_log.Entries);

    // Act: Picked, left and picked again.
    foreach (string id in new[] { FakeCatalogLibrary.Second, FakeCatalogLibrary.First, FakeCatalogLibrary.Second })
    {
      _levelGen.Catalogs.Select(id);
      _transport.Update();
      _transport.Update();
    }

    // Assert
    Assert.Equal(LevelGenStatusMessages.ForCatalogProblems("Second one", ["First.", "Second."]), _log.Entries);
  }

  /// <summary>
  /// A click on a button that would start a run logs the reason, and nothing else happens: no loop begins, no seed is used up.
  /// </summary>
  [Fact]
  public void NoCatalog_UserCommands_LogReason()
  {
    // Arrange: The seed in the box was generated already, so F5 would go to the next one.
    const string Reason = "The theme catalog can't be used: First (and 1 more problem).";
    _levelGen.LoseCatalog("First.", "Second.");
    _levelGen.StartResult = _levelGen.StepResult = false;
    _levelGen.CurrentRunInputs = new LevelGenRunInputs(PropMain.Default with { TextSeed = "5" }, CnfLevelGeneration.Default);
    _transport.ApplyCurrentState();
    int states = _view.States.Count;

    // Act + Assert
    Assert.False(_transport.Start());
    Assert.Equal(LevelGenStatusMessages.ForStart(false, false, "5", Reason), LastEntry);
    Assert.False(_transport.Step());
    Assert.Equal(LevelGenStatusMessages.ForStep(false, Reason), LastEntry);
    Assert.False(_transport.QuickGenerate());
    Assert.Equal(LevelGenStatusMessages.ForQuickGenerateRefused(Reason), LastEntry);
    _transport.ToggleLoop();
    Assert.Equal(LevelGenStatusMessages.ForLoopRefused(Reason), LastEntry);

    // Assert: Four lines, and the panel is as before.
    Assert.Equal(4, _log.Entries.Count);
    Assert.False(_transport.IsLooping);
    Assert.False(_transport.IsAwaitingResult);
    Assert.Empty(_view.Looping);
    Assert.Equal(states, _view.States.Count);
    Assert.Equal("5", _view.Seed);
  }

  /// <summary>
  /// A tool can't start a run either and gets the reason; whatever needs no catalog stays possible, also continuing a paused run.
  /// </summary>
  /// <param name="result">Result the service reports.</param>
  /// <param name="allowed">Commands possible then.</param>
  [Theory]
  [InlineData(EnGenResult.None, "")]
  [InlineData(EnGenResult.Finished, "Clear")]
  [InlineData(EnGenResult.Paused, "Start Step Stop Clear")]
  public void NoCatalog_Execute_OnlyWhatNeedsNone(EnGenResult result, string allowed)
  {
    // Arrange
    _levelGen.LoseCatalog("First.");
    _levelGen.SetResult(result);
    _transport.ApplyCurrentState();

    // Act + Assert
    Assert.Equal(allowed, string.Join(' ', _transport.State.PossibleCommands));
    if (result == EnGenResult.Paused) return;
    foreach (EnLevelGenCommand command in new[] { EnLevelGenCommand.Start, EnLevelGenCommand.Step, EnLevelGenCommand.LoopOn, EnLevelGenCommand.Next })
    {
      LevelGenCommandResult answer = _transport.Execute(command);
      Assert.Equal(EnLevelGenCommandOutcome.Refused, answer.Outcome);
      Assert.Equal("The theme catalog can't be used: First.", answer.Reason);
    }
    Assert.Empty(_levelGen.Calls);
    Assert.Empty(_log.Entries);
  }

  /// <summary>
  /// A map can still be imported. It isn't reported as different from new runs, since there are none.
  /// </summary>
  [Fact]
  public void NoCatalog_Import_FillsForms()
  {
    // Arrange
    _levelGen.LoseCatalog("First.");

    // Act
    Assert.True(_transport.Import(GeneratedMap("mordor", 5, EnPhase.Completed, "Complete.")));

    // Assert
    Assert.Equal("mordor", _view.Seed);
    Assert.Single(_log.Entries);
  }

  #endregion

  /// <summary>
  /// The outcome of a continued map without properties shows the numeric seed; no text seed is known.
  /// </summary>
  [Fact]
  public void Update_ContinuedMapWithoutProps_ReportsNumericSeed()
  {
    // Arrange
    _transport.Step();
    _levelGen.CurrentRunInputs = new LevelGenRunInputs(null, CnfLevelGeneration.Default);
    _levelGen.CurrentStatus = _levelGen.CurrentStatus with { Result = EnGenResult.Paused, Seed = 123 };

    // Act
    _transport.Update();

    // Assert: The numeric seed, and no note about a time-based one.
    Assert.Contains("numeric seed 123", LastEntry.Text);
    Assert.DoesNotContain(LevelGenSeedFormat.TimeBasedNote, LastEntry.Text);
  }

  /// <summary>
  /// A map that holds the properties, configuration and catalog it was generated from.
  /// </summary>
  /// <param name="seed">Text seed.</param>
  /// <param name="difficulty">Difficulty.</param>
  /// <param name="phase">Phase of the world.</param>
  /// <param name="continueProblem">Why it can't be continued; null when it can.</param>
  /// <returns>Map.</returns>
  private ImportedMap GeneratedMap(string seed, int difficulty, EnPhase phase, string? continueProblem)
  {
    PropMain props = PropMain.Default with { TextSeed = seed, Difficulty = difficulty };
    ThmCatalog catalog = _levelGen.Catalog ?? TestCatalogs.Placeholder();
    var world = new LilWorld { Phase = phase, Meta = { Props = props, Config = LevelGenConfig.Execute(props, catalog), Catalog = catalog } };
    return new ImportedMap(@"C:\maps\a.lilmap", world, [], continueProblem);
  }

  /// <summary>
  /// While a command waits for its result or a loop runs, imports are refused without asking the service.
  /// </summary>
  /// <param name="looping">Whether a loop runs (otherwise a started run is awaited).</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Import_Busy_Refused(bool looping)
  {
    // Arrange
    if (looping) _transport.ToggleLoop();
    else _transport.Start();
    int entries = _log.Entries.Count;

    // Act
    bool imported = _transport.Import(GeneratedMap("mordor", 5, EnPhase.Map, null));

    // Assert: Refused, with nothing filled in, asked or logged.
    Assert.False(_transport.CanImport);
    Assert.Empty(_view.Shown);
    Assert.False(imported);
    Assert.DoesNotContain(nameof(ILevelGenService.Import), _levelGen.Calls);
    Assert.Equal(entries, _log.Entries.Count);
  }

  /// <summary>
  /// A refusal by the service is passed on without framing or logging.
  /// </summary>
  [Fact]
  public void Import_ServiceRefuses_NothingElse()
  {
    // Arrange
    _levelGen.ImportResult = false;

    // Act
    bool imported = _transport.Import(GeneratedMap("mordor", 5, EnPhase.Map, null));

    // Assert: Refused, with nothing filled in, framed or logged.
    Assert.False(imported);
    Assert.Empty(_view.Shown);
    Assert.Empty(_levelReal.Framings);
    Assert.Empty(_log.Entries);
  }

  /// <summary>
  /// An export is logged.
  /// </summary>
  [Fact]
  public void ReportExport_Logs()
  {
    // Act
    _transport.ReportExport(@"C:\maps\a.lilmap");

    // Assert: The message of an export.
    Assert.Equal(LevelGenStatusMessages.ForExport(@"C:\maps\a.lilmap"), LastEntry);
  }

  /// <summary>
  /// An export by a tool is logged like one of the user, after a line that tells who asked for it.
  /// </summary>
  [Fact]
  public void ReportToolExport_LogsWhoAsked()
  {
    // Act
    _transport.ReportToolExport(@"C:\maps\a.lilmap");

    // Assert: The tool's line first.
    Assert.Equal([LevelGenStatusMessages.ToolExport, LevelGenStatusMessages.ForExport(@"C:\maps\a.lilmap")], _log.Entries);
  }

  /// <summary>
  /// Options changed by a tool are logged with their new values, as nothing else shows them.
  /// </summary>
  [Fact]
  public void ReportToolOptions_LogsWhatChanged()
  {
    // Act
    _transport.ReportToolOptions("vSync = false");

    // Assert: A tool's line with the new values.
    Assert.Equal(EnStatusSeverity.Tool, LastEntry.Severity);
    Assert.Contains("options (vSync = false)", LastEntry.Text);
  }

  /// <summary>
  /// A file deleted by a tool is named in the log, as it cannot be brought back.
  /// </summary>
  [Fact]
  public void ReportToolDeletion_LogsTheFile()
  {
    // Act
    _transport.ReportToolDeletion(@"C:\clips\a.json");

    // Assert: A tool's line with the path.
    Assert.Equal(EnStatusSeverity.Tool, LastEntry.Severity);
    Assert.Contains("deleted \"C:\\clips\\a.json\"", LastEntry.Text);
  }

  #endregion
}
