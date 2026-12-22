using System;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using EnCameraFraming = LostInLimbo.LevelEditor.Services.LevelReal.Conversion.EnCameraFraming;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;

/// <summary>
/// What <see cref="LevelGenTransport"/> needs from the level generation panel: the forms, the buttons and the progress
/// bar. Implemented by <see cref="GumLevelGenPanel"/>.
/// </summary>
public interface ILevelGenTransportView
{
  /// <summary>Seed text in the seed box; written by loop iterations and quick generation.</summary>
  string? Seed { get; set; }

  /// <summary>
  /// Builds generation properties from the forms.
  /// </summary>
  /// <returns>Properties.</returns>
  PropMain BuildProps();

  /// <summary>
  /// Builds configuration overrides from the forms.
  /// </summary>
  /// <returns>Overrides.</returns>
  LevelGenConfigOverrides BuildOverrides();

  /// <summary>
  /// Fills the forms with the given values.
  /// </summary>
  /// <param name="settings">State of both forms.</param>
  void ShowSettings(DatLevelGenSettings settings);

  /// <summary>
  /// Applies button enable states and form visibility.
  /// </summary>
  /// <param name="state">UI state.</param>
  void ApplyUiState(LevelGenUiState state);

  /// <summary>
  /// Shows whether a loop runs (the loop button's icon).
  /// </summary>
  /// <param name="looping">Whether a loop runs.</param>
  void ShowLooping(bool looping);

  /// <summary>
  /// Starts the progress bar afresh for a new run (no easing from the previous value).
  /// </summary>
  /// <param name="completion">Current completion, 0 to 1.</param>
  void ResetProgress(float completion);

  /// <summary>
  /// Moves the progress bar towards a completion.
  /// </summary>
  /// <param name="completion">Current completion, 0 to 1.</param>
  void SetProgressTarget(float completion);
}

/// <summary>
/// Transport logic of the level generation panel: Start/Step/Pause/Stop/Clear, loop generation and quick generation, and
/// the polling that reports a run's outcome. Engine- and Gum-free; the panel only forwards button clicks and frames.
/// </summary>
/// <remarks>
/// A command the service accepts sets <see cref="IsAwaitingResult"/>; <see cref="Update"/> then polls until the run
/// leaves the running state, applies the real button state and logs the outcome (or, in a loop, starts the next
/// iteration once the realization shows the finished map).
/// </remarks>
public sealed class LevelGenTransport : IMapImportTarget
{
  /// <summary>Level generation service.</summary>
  private readonly ILevelGenService _levelGenService;

  /// <summary>Level realization service; null: loops do not wait for it and nothing is framed.</summary>
  private readonly ILevelRealService? _levelRealService;

  /// <summary>Status log that receives the messages.</summary>
  private readonly StatusLog _statusLog;

  /// <summary>Panel visuals.</summary>
  private readonly ILevelGenTransportView _view;

  /// <summary>Loop generation state.</summary>
  private readonly LevelGenLoop _loop = new();

  /// <summary>
  /// Creates the transport.
  /// </summary>
  /// <param name="levelGenService">Level generation service.</param>
  /// <param name="levelRealService">Level realization service; null when there is none.</param>
  /// <param name="statusLog">Status log that receives the messages.</param>
  /// <param name="view">Panel visuals.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public LevelGenTransport(ILevelGenService levelGenService, ILevelRealService? levelRealService, StatusLog statusLog,
                           ILevelGenTransportView view)
  {
    _levelGenService = levelGenService ?? throw new ArgumentNullException(nameof(levelGenService));
    _levelRealService = levelRealService;
    _statusLog = statusLog ?? throw new ArgumentNullException(nameof(statusLog));
    _view = view ?? throw new ArgumentNullException(nameof(view));
  }

  /// <summary>
  /// Whether a request was accepted and its outcome is not reported yet. After Step/Pause/Stop the buttons stay
  /// disabled until polling sees a non-running state; then the actual state is applied.
  /// </summary>
  public bool IsAwaitingResult { get; private set; }

  /// <summary>Whether a generation loop runs.</summary>
  public bool IsLooping => _loop.IsActive;

  /// <summary>
  /// Applies the button state of the current generation result (on build).
  /// </summary>
  public void ApplyCurrentState() => _view.ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));

  /// <summary>
  /// Polls generation status and reports outcomes; in a loop, starts the next iteration when it may. Call every frame;
  /// cheap when idle.
  /// </summary>
  public void Update()
  {
    // Loop: the finished map must be shown before the next run starts.
    if (_loop.IsAwaitingRealization && _loop.TryAdvance(IsRealizationInSync))
    {
      StartLoopIteration();
    }

    if (!IsAwaitingResult) return; // no request in flight
    GenerationStatus status = _levelGenService.Status();
    _view.SetProgressTarget(status.Completion);
    if (status.Result == EnGenResult.Running) return; // still running

    IsAwaitingResult = false;
    if (_loop.IsActive)
    {
      OnLoopRunEnded(status);
      return;
    }

    // Run reached a non-running state: hand the buttons back and report the outcome.
    _view.ApplyUiState(LevelGenUiState.For(status.Result));

    LilWorld? world = _levelGenService.World();
    LevelGenRunInputs? inputs = _levelGenService.RunInputs();
    (int errorCount, int warningCount) = CountIssues(status);
    _statusLog.Add(LevelGenStatusMessages.ForOutcome(
      status.Result,
      inputs?.Props?.TextSeed,
      world?.Graph.Nodes.Count ?? 0,
      world?.Graph.Edges.Count ?? 0,
      world?.Stats.Steps ?? 0,
      LevelMapCounts.Of(world?.Map),
      status.Error?.ToString(),
      status.Elapsed,
      errorCount,
      warningCount,
      numericSeed: inputs is { Props: null } ? status.Seed : null));
  }

  /// <summary>
  /// Counts the validation errors and warnings of a run.
  /// </summary>
  /// <param name="status">Status of the run.</param>
  /// <returns>Number of error and warning issues.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="status"/> is null.</exception>
  public static (int Errors, int Warnings) CountIssues(GenerationStatus status)
  {
    ArgumentNullException.ThrowIfNull(status);

    int errors = 0;
    foreach (LilIssue issue in status.ValidationIssues)
    {
      if (issue.IsError) errors++;
    }

    return (errors, status.ValidationIssues.Count - errors);
  }

  #region Transport

  /// <summary>
  /// Starts generation in one go, or resumes a paused run.
  /// </summary>
  public void Start()
  {
    bool wasPaused = _levelGenService.Status().Result == EnGenResult.Paused;
    bool started = _levelGenService.Start(_view.BuildProps(), _view.BuildOverrides());
    _statusLog.Add(LevelGenStatusMessages.ForStart(wasPaused, started, _view.Seed, ResumeError()));
    if (!started) return;

    // Generating in one go (also a resumed run): frame the level when its world is drawn.
    _levelRealService?.RequestFraming(EnCameraFraming.Always);
    _view.ApplyUiState(LevelGenUiState.For(EnGenResult.Running));
    IsAwaitingResult = true;
  }

  /// <summary>
  /// Advances generation by one step.
  /// </summary>
  public void Step()
  {
    bool stepped = _levelGenService.Step(_view.BuildProps(), _view.BuildOverrides());
    _statusLog.Add(LevelGenStatusMessages.ForStep(stepped, ResumeError()));
    if (!stepped) return;

    // The step runs on the worker; keep everything disabled until Update sees it finish.
    _view.ApplyUiState(LevelGenUiState.AllDisabled);
    IsAwaitingResult = true;
  }

  /// <summary>
  /// Why the paused run could not be resumed. The error of any other result belongs to an earlier run, so it is
  /// not the reason why a command was refused.
  /// </summary>
  /// <returns>Error message; null when the run is not paused or was not refused with an error.</returns>
  private string? ResumeError()
  {
    GenerationStatus status = _levelGenService.Status();
    return status.Result == EnGenResult.Paused ? status.Error?.Message : null;
  }

  /// <summary>
  /// Pauses generation.
  /// </summary>
  public void Pause()
  {
    if (!_levelGenService.Pause())
    {
      _statusLog.Add(LevelGenStatusMessages.PauseFailed);
      return;
    }

    // Pause is only requested; the worker finishes its current step first. Keep everything
    // disabled until Update sees a non-running state and applies the real one.
    _view.ApplyUiState(LevelGenUiState.AllDisabled);
    IsAwaitingResult = true;
  }

  /// <summary>
  /// Stops generation: cancels a running run, or clears a paused one (paused runs can't be cancelled).
  /// </summary>
  public void Stop()
  {
    if (_levelGenService.Status().Result == EnGenResult.Paused)
    {
      ClearPausedRun();
      return;
    }

    if (!_levelGenService.Cancel())
    {
      _statusLog.Add(LevelGenStatusMessages.StopFailed);
      return;
    }

    // Cancel is only requested; the worker finishes its current step first. Keep everything
    // disabled until Update sees a non-running state and applies the real one.
    _view.ApplyUiState(LevelGenUiState.AllDisabled);
    IsAwaitingResult = true;
  }

  /// <summary>
  /// Clears the generated map (any non-running generation), returning to the never-ran state. Does nothing when no
  /// generation exists, while a run is running or a request is in flight, or during a loop. Clearing is synchronous,
  /// so the new state is applied right away; the realized level is removed by the level realization's next sync.
  /// </summary>
  public void Clear()
  {
    if (IsAwaitingResult || _loop.IsActive) return; // a request is in flight or a loop drives generation
    EnGenResult result = _levelGenService.Status().Result;
    if (result is EnGenResult.None or EnGenResult.Running) return; // nothing to clear, or stopped instead

    if (!_levelGenService.Clear())
    {
      _statusLog.Add(LevelGenStatusMessages.ClearFailed);
      return;
    }

    _statusLog.Add(LevelGenStatusMessages.MapCleared);
    _view.ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
  }

  /// <summary>
  /// Discards a paused run. Clearing is synchronous, so the new state is applied right away (no polling).
  /// </summary>
  private void ClearPausedRun()
  {
    if (!_levelGenService.Clear())
    {
      _statusLog.Add(LevelGenStatusMessages.StopFailed);
      return;
    }

    _statusLog.Add(LevelGenStatusMessages.Cleared);
    _view.ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
  }

  #endregion

  #region Maps

  /// <inheritdoc />
  public bool CanImport => !IsAwaitingResult && !_loop.IsActive && _levelGenService.Status().Result != EnGenResult.Running;

  /// <inheritdoc />
  public bool Import(ImportedMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (!CanImport || !_levelGenService.Import(map)) return false;

    _levelRealService?.RequestFraming(EnCameraFraming.Always);
    // Filled for a paused map too: its forms are hidden, but show again when the run ends or is discarded.
    ImportedFormSettings? form = ImportedFormSettings.For(_levelGenService.RunInputs());
    if (form != null) _view.ShowSettings(form.Settings);

    GenerationStatus status = _levelGenService.Status();
    _view.ApplyUiState(LevelGenUiState.For(status.Result));
    (int errorCount, int warningCount) = CountIssues(status);
    _statusLog.Add(LevelGenStatusMessages.ForImport(
      map.FilePath, status.Result, map.World.Phase, map.World.Graph.Nodes.Count, map.World.Graph.Edges.Count, map.World.Stats.Steps,
      LevelMapCounts.Of(map.World.Map), errorCount, warningCount, map.ContinueProblem));
    if (form is { GivesOtherMap: true }) _statusLog.Add(LevelGenStatusMessages.ImportedFormDiffers);
    return true;
  }

  /// <inheritdoc />
  public void ReportExport(string filePath) => _statusLog.Add(LevelGenStatusMessages.ForExport(filePath));

  #endregion

  #region Loop

  /// <summary>
  /// Starts or stops generation in loop.
  /// </summary>
  public void ToggleLoop()
  {
    if (_loop.IsActive) StopLoop();
    else StartLoop();
  }

  /// <summary>Whether the realization shows the latest world; true without a realization service.</summary>
  private bool IsRealizationInSync => _levelRealService?.IsInSync ?? true;

  /// <summary>
  /// Starts a generation loop from the form seed (see <see cref="LevelGenLoop"/>).
  /// </summary>
  private void StartLoop()
  {
    _loop.Begin(_view.Seed);
    _view.ShowLooping(true);
    _statusLog.Add(LevelGenStatusMessages.ForLoopStart(_loop.CurrentSeed));
    StartLoopIteration();
  }

  /// <summary>
  /// Starts generation of the current loop iteration. Its seed is written to the seed box first,
  /// so the form always holds the seed of the latest run (a failure is reproducible with Start).
  /// </summary>
  private void StartLoopIteration()
  {
    _view.Seed = _loop.CurrentSeed;
    if (!_levelGenService.Start(_view.BuildProps(), _view.BuildOverrides()))
    {
      _statusLog.Add(LevelGenStatusMessages.ForLoopStartFailed(_loop.CurrentSeed));
      EndLoop();
      return;
    }

    // Each loop map is framed only when that zooms out, so the view settles on the biggest map seen.
    _levelRealService?.RequestFraming(EnCameraFraming.ZoomOutOnly);
    _view.ApplyUiState(LevelGenUiState.Looping);
    _view.ResetProgress(_levelGenService.Status().Completion); // new run: no easing from the previous one
    IsAwaitingResult = true;
  }

  /// <summary>
  /// Handles the end of a loop iteration's run: starts the next iteration, or ends the loop on failure.
  /// </summary>
  /// <param name="status">Non-running status the run reached.</param>
  private void OnLoopRunEnded(GenerationStatus status)
  {
    string seed = _loop.CurrentSeed; // seed of the run that just ended (advanced on success)
    LilWorld? world = _levelGenService.World();
    (int errorCount, int warningCount) = CountIssues(status);

    switch (_loop.OnRunEnded(status.Result))
    {
      case EnLoopDecision.Continue:
        _statusLog.Add(LevelGenStatusMessages.ForLoopIteration(
          seed,
          world?.Graph.Nodes.Count ?? 0,
          world?.Graph.Edges.Count ?? 0,
          world?.Stats.Steps ?? 0,
          LevelMapCounts.Of(world?.Map),
          status.Elapsed,
          errorCount,
          warningCount));
        // The next run starts once the realization shows this map (see Update).
        if (_loop.TryAdvance(IsRealizationInSync)) StartLoopIteration();
        break;
      case EnLoopDecision.Failed:
        _statusLog.Add(LevelGenStatusMessages.ForLoopFailure(
          seed, status.Result, status.Error?.ToString(), status.Elapsed, errorCount, warningCount));
        EndLoop();
        break;
    }
  }

  /// <summary>
  /// Stops the loop on user request: cancels the current run. The run's outcome is reported by
  /// <see cref="Update"/> as for a normal run.
  /// </summary>
  private void StopLoop()
  {
    _loop.End();
    _view.ShowLooping(false);
    _statusLog.Add(LevelGenStatusMessages.LoopStopped);

    if (_levelGenService.Cancel())
    {
      // Cancel is only requested; keep everything disabled until Update sees it end.
      _view.ApplyUiState(LevelGenUiState.AllDisabled);
      IsAwaitingResult = true;
      return;
    }

    // The run is not running anymore (it ended this frame); its result is polled as usual.
    if (!IsAwaitingResult) _view.ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
  }

  /// <summary>
  /// Ends the loop (failure) and restores the loop button and the state of the other buttons.
  /// </summary>
  private void EndLoop()
  {
    _loop.End();
    _view.ShowLooping(false);
    _view.ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
  }

  #endregion

  #region Quick generate

  /// <summary>
  /// Generates one map (F5): with the seed in the box if it was not generated yet, otherwise with
  /// the next seed (see <see cref="LevelGenQuickGenerate.SeedFor"/>). The outcome is reported by <see cref="Update"/>.
  /// Does nothing when blocked (see <see cref="LevelGenQuickGenerate.CanStart"/>).
  /// </summary>
  public void QuickGenerate()
  {
    if (!LevelGenQuickGenerate.CanStart(_levelGenService.Status().Result, _loop.IsActive, IsAwaitingResult)) return;

    // The box holds the seed before the run starts, so a failure is reproducible with Start.
    string seed = LevelGenQuickGenerate.SeedFor(_view.Seed, _levelGenService.RunInputs()?.Props?.TextSeed);
    _view.Seed = seed;
    if (!_levelGenService.Start(_view.BuildProps(), _view.BuildOverrides()))
    {
      _statusLog.Add(LevelGenStatusMessages.ForQuickGenerateStartFailed(seed));
      return;
    }

    _levelRealService?.RequestFraming(EnCameraFraming.Always);
    _statusLog.Add(LevelGenStatusMessages.ForQuickGenerateStart(seed));
    _view.ApplyUiState(LevelGenUiState.For(EnGenResult.Running));
    _view.ResetProgress(_levelGenService.Status().Completion); // new run: no easing from the previous one
    IsAwaitingResult = true;
  }

  #endregion
}
