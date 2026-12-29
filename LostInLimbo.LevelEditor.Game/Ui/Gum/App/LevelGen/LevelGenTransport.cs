using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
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
  /// Builds the overrides of the Configuration form. What the map starts with is added from <see cref="CaptureSettings"/>.
  /// </summary>
  /// <returns>Overrides.</returns>
  LevelGenConfigOverrides BuildOverrides();

  /// <summary>
  /// Reads the current values of the forms.
  /// </summary>
  /// <returns>State of all forms; null when they do not exist yet.</returns>
  DatLevelGenSettings? CaptureSettings();

  /// <summary>
  /// Fills the forms with the given values.
  /// </summary>
  /// <param name="settings">State of all forms.</param>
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
  /// Moves the progress bar toward a completion.
  /// </summary>
  /// <param name="completion">Current completion, 0 to 1.</param>
  void SetProgressTarget(float completion);
}

/// <summary>
/// Transport logic of the level generation panel: Start/Step/Pause/Stop/Clear, loop generation and quick generation, and
/// the polling that reports a run's outcome. Engine- and Gum-free; the panel only forwards button clicks and frames.
/// Tools give the same commands through <see cref="ILevelGenControl"/>.
/// </summary>
/// <remarks>
/// A command the service accepts sets <see cref="IsAwaitingResult"/> (except clearing, which is done at once);
/// <see cref="Update"/> then polls until the run
/// leaves the running state, applies the real button state and logs the outcome (or, in a loop, starts the next
/// iteration once the realization shows the finished map).
/// </remarks>
public sealed class LevelGenTransport : IMapImportTarget, ILevelGenControl
{
  /// <summary>Level generation service.</summary>
  private readonly ILevelGenService _levelGenService;

  /// <summary>Level realization service; null: loops do not wait for it and nothing is framed.</summary>
  private readonly ILevelRealService? _levelRealService;

  /// <summary>Status log that receives the messages.</summary>
  private readonly StatusLog _statusLog;

  /// <summary>Panel visuals.</summary>
  private readonly ILevelGenTransportView _view;

  /// <summary>Ids of the theme catalogs whose problems were reported, or that have none.</summary>
  private readonly HashSet<string> _reportedCatalogs = [];

  /// <summary>Loop generation state.</summary>
  private readonly LevelGenLoop _loop = new();

  /// <summary>
  /// State last applied to the buttons; <see cref="Execute"/> accepts what they accept. Everything is disabled until
  /// the panel is built.
  /// </summary>
  private LevelGenUiState _uiState = LevelGenUiState.AllDisabled;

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
    _statusLog.Added += (_, entry) => LogLineAdded?.Invoke(this, LineOf(entry));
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
  public void ApplyCurrentState() => ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));

  /// <summary>
  /// Tells the user why no level can be made from the picked theme catalog, if so. Once for each catalog: afterward the notice in
  /// the 3D view tells it.
  /// </summary>
  private void ReportCatalogProblems()
  {
    ThemeCatalogSource catalog = _levelGenService.Catalogs.Selected;
    if (!_reportedCatalogs.Add(catalog.Id)) return;
    foreach (StatusEntry entry in LevelGenStatusMessages.ForCatalogProblems(catalog.Name, _levelGenService.CatalogProblems)) _statusLog.Add(entry);
  }

  /// <summary>
  /// Fills the forms and picks their theme catalog.
  /// </summary>
  /// <param name="settings">
  /// State of the forms. A catalog the editor doesn't have changes nothing; what the map can't start with in the picked one goes back
  /// to automatic.
  /// </param>
  private void ShowSettings(DatLevelGenSettings settings)
  {
    ICatalogLibrary catalogs = _levelGenService.Catalogs;
    if (catalogs.Find(settings.Catalog) is { } catalog) catalogs.Select(catalog.Id);
    _view.ShowSettings(settings with { Start = StartForm.Fit(settings.Start, catalogs.Selected, catalogs.Get(catalogs.Selected.Id).Catalog) });
  }

  /// <summary>
  /// Reads what a new map starts with from the forms: the defaults while the Configuration form is off.
  /// </summary>
  /// <param name="inputs">Values that will be put into the forms before; null for none.</param>
  /// <param name="start">The start; null when it can't be read.</param>
  /// <param name="problem">Why it can't be read, as a sentence; otherwise null.</param>
  /// <returns>True when it was read.</returns>
  private bool TryReadStart(LevelGenCommandInputs? inputs, [NotNullWhen(true)] out CnfMapStart? start, [NotNullWhen(false)] out string? problem)
  {
    ICatalogLibrary catalogs = _levelGenService.Catalogs;
    ThemeCatalogSource source = catalogs.Find(inputs?.Catalog) ?? catalogs.Selected;
    DatLevelGenSettings settings = _view.CaptureSettings() ?? DatLevelGenSettings.Default;
    DatStartFormSettings state = (inputs?.ApplyTo(settings) ?? settings).EffectiveStart;
    return StartForm.TryRead(StartForm.Fit(state, source, catalogs.Get(source.Id).Catalog), source, out start, out problem);
  }

  /// <summary>
  /// Builds the overrides from the forms.
  /// </summary>
  /// <returns>
  /// Overrides. Without a start when it can't be read: only a paused run gets that far then, and it keeps its own.
  /// </returns>
  private LevelGenConfigOverrides BuildOverrides() =>
    _view.BuildOverrides() with { Start = TryReadStart(null, out CnfMapStart? start, out _) ? start : null };

  /// <summary>
  /// Applies button enable states and form visibility, and remembers them.
  /// </summary>
  /// <param name="state">UI state.</param>
  private void ApplyUiState(LevelGenUiState state)
  {
    _uiState = state;
    _view.ApplyUiState(state);
  }

  /// <summary>
  /// Polls generation status and reports outcomes; in a loop, starts the next iteration when it may. Call every frame;
  /// cheap when idle.
  /// </summary>
  public void Update()
  {
    ReportCatalogProblems();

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
    ApplyUiState(LevelGenUiState.For(status.Result));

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
  /// <returns>True when accepted; false when the service refused (the reason is logged).</returns>
  public bool Start()
  {
    bool wasPaused = _levelGenService.Status().Result == EnGenResult.Paused;
    bool started = NewRunProblem() == null && _levelGenService.Start(_view.BuildProps(), BuildOverrides());
    _statusLog.Add(LevelGenStatusMessages.ForStart(wasPaused, started, _view.Seed, StartProblem()));
    if (!started) return false;

    // Generating in one go (also a resumed run): frame the level when its world is drawn.
    _levelRealService?.RequestFraming(EnCameraFraming.Always);
    ApplyUiState(LevelGenUiState.For(EnGenResult.Running));
    IsAwaitingResult = true;
    return true;
  }

  /// <summary>
  /// Advances generation by one step.
  /// </summary>
  /// <returns>True when accepted; false when the service refused (the reason is logged).</returns>
  public bool Step()
  {
    bool stepped = NewRunProblem() == null && _levelGenService.Step(_view.BuildProps(), BuildOverrides());
    _statusLog.Add(LevelGenStatusMessages.ForStep(stepped, StartProblem()));
    if (!stepped) return false;

    // The step runs on the worker; keep everything disabled until Update sees it finish.
    ApplyUiState(LevelGenUiState.AllDisabled);
    IsAwaitingResult = true;
    return true;
  }

  /// <summary>
  /// Why the service refused the last start or step. The error in its status is no reason: it may belong to an earlier run.
  /// </summary>
  /// <returns>
  /// Reason, as a sentence; the problems of the theme catalog when it can't be used. Null when unknown or not refused.
  /// </returns>
  private string? StartProblem() => NewRunProblem() ?? _levelGenService.StartProblem;

  /// <summary>
  /// Why no run can be started from scratch: the theme catalog can't be used, or the "Map" part of the Configuration form holds something that can't. A
  /// paused run has its own, so continuing it is no problem.
  /// </summary>
  /// <param name="inputs">Usable values that will be put into the forms before; null for none.</param>
  /// <returns>Reason, as a sentence; null when a run can be started, or a paused one would be continued.</returns>
  private string? NewRunProblem(LevelGenCommandInputs? inputs = null)
  {
    if (_levelGenService.Status().Result == EnGenResult.Paused) return null;
    IReadOnlyList<string> catalogProblems =
      inputs?.Catalog is { } catalogId ? _levelGenService.Catalogs.Get(catalogId).Problems : _levelGenService.CatalogProblems;
    if (LevelGenStatusMessages.CatalogReason(catalogProblems) is { } catalogReason) return catalogReason;
    return TryReadStart(inputs, out _, out string? startProblem) ? null : startProblem;
  }

  /// <summary>
  /// Pauses generation.
  /// </summary>
  /// <returns>True when accepted; false when the service refused (the reason is logged).</returns>
  public bool Pause()
  {
    if (!_levelGenService.Pause())
    {
      _statusLog.Add(LevelGenStatusMessages.PauseFailed);
      return false;
    }

    // Pause is only requested; the worker finishes its current step first. Keep everything
    // disabled until Update sees a non-running state and applies the real one.
    ApplyUiState(LevelGenUiState.AllDisabled);
    IsAwaitingResult = true;
    return true;
  }

  /// <summary>
  /// Stops generation: cancels a running run, or clears a paused one (paused runs can't be canceled).
  /// </summary>
  /// <returns>True when accepted; false when the service refused (the reason is logged).</returns>
  public bool Stop()
  {
    if (_levelGenService.Status().Result == EnGenResult.Paused) return ClearPausedRun();

    if (!_levelGenService.Cancel())
    {
      _statusLog.Add(LevelGenStatusMessages.StopFailed);
      return false;
    }

    // Cancel is only requested; the worker finishes its current step first. Keep everything
    // disabled until Update sees a non-running state and applies the real one.
    ApplyUiState(LevelGenUiState.AllDisabled);
    IsAwaitingResult = true;
    return true;
  }

  /// <summary>
  /// Clears the generated map (any non-running generation), returning to the never-ran state. Does nothing when no
  /// generation exists, while a run is running or a request is in flight, or during a loop. Clearing is synchronous,
  /// so the new state is applied right away; the realized level is removed by the level realization's next sync.
  /// </summary>
  /// <returns>True when cleared.</returns>
  public bool Clear()
  {
    if (IsAwaitingResult || _loop.IsActive) return false; // a request is in flight or a loop drives generation
    EnGenResult result = _levelGenService.Status().Result;
    if (result is EnGenResult.None or EnGenResult.Running) return false; // nothing to clear, or stopped instead

    if (!_levelGenService.Clear())
    {
      _statusLog.Add(LevelGenStatusMessages.ClearFailed);
      return false;
    }

    _statusLog.Add(LevelGenStatusMessages.MapCleared);
    ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
    return true;
  }

  /// <summary>
  /// Discards a paused run. Clearing is synchronous, so the new state is applied right away (no polling).
  /// </summary>
  /// <returns>True when discarded; false when the service refused (logged).</returns>
  private bool ClearPausedRun()
  {
    if (!_levelGenService.Clear())
    {
      _statusLog.Add(LevelGenStatusMessages.StopFailed);
      return false;
    }

    _statusLog.Add(LevelGenStatusMessages.Cleared);
    ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
    return true;
  }

  #endregion

  #region Tools

  /// <inheritdoc />
  public event EventHandler<LevelGenLogLine>? LogLineAdded;

  /// <inheritdoc />
  public bool IsSettled => !IsAwaitingResult && !_loop.IsActive && IsRealizationInSync;

  /// <inheritdoc />
  public LevelGenControlState State => new(
    _loop.IsActive, IsSettled, Enum.GetValues<EnLevelGenCommand>().Where(command => RefusalOf(command) == null).ToArray());

  /// <inheritdoc />
  public LevelGenForms? Forms => _view.CaptureSettings() is { } settings
    ? new LevelGenForms(settings, _uiState.PropsVisible, _levelGenService.Catalogs.Sources, StartChoicesOf(settings))
    : null;

  /// <summary>
  /// Tells what the "Map" part of the Configuration form offers.
  /// </summary>
  /// <param name="settings">State of the forms.</param>
  /// <returns>Choices for the picked theme catalog.</returns>
  private StartFormChoices StartChoicesOf(DatLevelGenSettings settings)
  {
    ICatalogLibrary catalogs = _levelGenService.Catalogs;
    return StartForm.ChoicesOf(settings.Start, catalogs.Selected, catalogs.Get(catalogs.Selected.Id).Catalog);
  }

  /// <inheritdoc />
  public LevelGenCommandResult SetForms(LevelGenCommandInputs inputs)
  {
    ArgumentNullException.ThrowIfNull(inputs);
    if (inputs.IsEmpty) return LevelGenCommandResult.InvalidInputs("No form value is given.");
    if (UnusableInputsOf(inputs) is { } unusable) return LevelGenCommandResult.InvalidInputs(unusable);
    if (!_uiState.PropsVisible || _view.CaptureSettings() is not { } settings)
      return LevelGenCommandResult.Refused($"The forms cannot be changed during a run. {BusyReason()}");

    _statusLog.Add(LevelGenStatusMessages.ToolForms);
    ShowSettings(inputs.ApplyTo(settings));
    return LevelGenCommandResult.Accepted;
  }

  /// <summary>
  /// Tells what is wrong with form values in every state.
  /// </summary>
  /// <param name="inputs">Values to change; null for none.</param>
  /// <returns>Reason, as a sentence; null when they are usable.</returns>
  private string? UnusableInputsOf(LevelGenCommandInputs? inputs)
  {
    ICatalogLibrary catalogs = _levelGenService.Catalogs;
    if (inputs?.Catalog is { } catalog && catalogs.Find(catalog) == null)
      return $"There is no theme catalog \"{catalog}\", only {string.Join(", ", catalogs.Sources.Select(source => source.Id))}.";

    // The form would silently show another value.
    if (inputs?.Difficulty is { } difficulty && DifficultyPresets.All.All(preset => preset.Value != difficulty))
    {
      string offered = string.Join(", ", DifficultyPresets.All.Select(preset => preset.Value));
      return $"The form offers no difficulty {difficulty}, only {offered}.";
    }
    if (inputs?.Start is not { } start) return null;
    ThemeCatalogSource source = catalogs.Find(inputs.Catalog) ?? catalogs.Selected;
    DatLevelGenSettings settings = _view.CaptureSettings() ?? DatLevelGenSettings.Default;
    return StartForm.FindProblem(start, start.ApplyTo(settings.Start), source, catalogs.Get(source.Id).Catalog);
  }

  /// <inheritdoc />
  public LevelGenCommandResult Execute(EnLevelGenCommand command, LevelGenCommandInputs? inputs = null)
  {
    bool hasInputs = inputs is { IsEmpty: false };
    if (hasInputs && command is not (EnLevelGenCommand.Start or EnLevelGenCommand.Step or EnLevelGenCommand.LoopOn))
      return LevelGenCommandResult.InvalidInputs("This command takes no seed or other form values.");
    if (UnusableInputsOf(inputs) is { } unusable) return LevelGenCommandResult.InvalidInputs(unusable);

    if (RefusalOf(command, inputs) is { } refusal) return LevelGenCommandResult.Refused(refusal);
    if (hasInputs && _levelGenService.Status().Result == EnGenResult.Paused)
    {
      return LevelGenCommandResult.Refused(
        "The paused run keeps its seed and configuration. Continue it without form values, or stop it first.");
    }

    // Before the command's own messages, so the user reads why the run started.
    _statusLog.Add(LevelGenStatusMessages.ForToolCommand(command));
    if (hasInputs && _view.CaptureSettings() is { } settings) ShowSettings(inputs!.ApplyTo(settings));

    bool accepted;
    switch (command)
    {
      case EnLevelGenCommand.Start:
        accepted = Start();
        break;
      case EnLevelGenCommand.Step:
        accepted = Step();
        break;
      case EnLevelGenCommand.Pause:
        accepted = Pause();
        break;
      case EnLevelGenCommand.Stop:
        accepted = Stop();
        break;
      case EnLevelGenCommand.Clear:
        accepted = Clear();
        break;
      case EnLevelGenCommand.Next:
        accepted = QuickGenerate();
        break;
      default:
        ToggleLoop();
        accepted = _loop.IsActive == (command == EnLevelGenCommand.LoopOn);
        break;
    }

    // A command that fails logs the reason last.
    return accepted ? LevelGenCommandResult.Accepted : LevelGenCommandResult.Refused(_statusLog.Entries[^1].Text);
  }

  /// <inheritdoc />
  public LevelGenCommandResult ImportMap(ImportedMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (!CanImport) return LevelGenCommandResult.Refused(BusyReason());

    _statusLog.Add(LevelGenStatusMessages.ToolImport);
    return Import(map) ? LevelGenCommandResult.Accepted : LevelGenCommandResult.Refused("The map could not be imported.");
  }

  /// <summary>
  /// Tells why a command is not possible now: its button is disabled, or the loop is already in the wanted state.
  /// </summary>
  /// <param name="command">Command.</param>
  /// <param name="inputs">Usable form values given with it; null for none.</param>
  /// <returns>Reason; null when the command is possible.</returns>
  /// <exception cref="ArgumentOutOfRangeException">Unknown command.</exception>
  private string? RefusalOf(EnLevelGenCommand command, LevelGenCommandInputs? inputs = null)
  {
    if (command == EnLevelGenCommand.LoopOn && _loop.IsActive) return "A generation loop already runs.";
    if (command == EnLevelGenCommand.LoopOff && !_loop.IsActive) return "No generation loop runs.";
    if (command == EnLevelGenCommand.Next) return RefusalOfNext();

    bool enabled = command switch
    {
      EnLevelGenCommand.Start => _uiState.Start,
      EnLevelGenCommand.Step => _uiState.Step,
      EnLevelGenCommand.Pause => _uiState.Pause,
      EnLevelGenCommand.Stop => _uiState.Stop,
      EnLevelGenCommand.Clear => _uiState.Clear,
      EnLevelGenCommand.LoopOn or EnLevelGenCommand.LoopOff => _uiState.Loop,
      _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown command."),
    };
    if (!enabled) return BusyReason();
    return command is EnLevelGenCommand.Start or EnLevelGenCommand.Step or EnLevelGenCommand.LoopOn ? NewRunProblem(inputs) : null;
  }

  /// <summary>
  /// Tells why quick generation is not possible now. It has no button and is pickier than Start.
  /// </summary>
  /// <returns>Reason; null when it is possible.</returns>
  private string? RefusalOfNext()
  {
    if (!_uiState.Start) return BusyReason(); // also before the panel is built
    EnGenResult result = _levelGenService.Status().Result;
    if (LevelGenQuickGenerate.CanStart(result, _loop.IsActive, IsAwaitingResult)) return NewRunProblem();
    return result == EnGenResult.Paused
      ? "Not possible while a run is paused. Continue or stop it first."
      : $"Not possible after a failed run ({result}). Its seed stays in the form: use start to try it again, or to go on with another seed.";
  }

  /// <summary>
  /// Describes the state that makes a command impossible.
  /// </summary>
  /// <returns>Reason, as a sentence.</returns>
  private string BusyReason()
  {
    if (_loop.IsActive) return "Not possible while a generation loop runs. Switch the loop off first.";
    if (IsAwaitingResult && _uiState == LevelGenUiState.AllDisabled)
      return "Not possible while an earlier step, pause or stop is still being carried out.";
    return $"Not possible now: the generation result is {_levelGenService.Status().Result}.";
  }

  /// <inheritdoc />
  public IReadOnlyList<LevelGenLogLine> LogLines => _statusLog.Entries.Select(LineOf).ToArray();

  /// <inheritdoc />
  public int ClearLog()
  {
    int removed = _statusLog.Entries.Count;
    _statusLog.Clear();
    _statusLog.Add(LevelGenStatusMessages.ToolLogCleared); // otherwise the user would wonder where the lines went
    return removed;
  }

  /// <summary>
  /// Converts an entry of the status log.
  /// </summary>
  /// <param name="entry">Entry.</param>
  /// <returns>Line for tools.</returns>
  private static LevelGenLogLine LineOf(StatusEntry entry) => new(entry.Severity.ToString(), entry.Text);

  #endregion

  #region Maps

  /// <inheritdoc />
  public event EventHandler<ImportedMap>? Imported;

  /// <inheritdoc />
  public bool CanImport => !IsAwaitingResult && !_loop.IsActive && _levelGenService.Status().Result != EnGenResult.Running;

  /// <inheritdoc />
  public bool Import(ImportedMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (!CanImport || !_levelGenService.Import(map)) return false;

    _levelRealService?.RequestFraming(EnCameraFraming.Always);
    // Filled for a paused map too: its forms are hidden, but show again when the run ends or is discarded. The map's theme catalog
    // is picked if the editor has it, also for a map without properties.
    ICatalogLibrary catalogs = _levelGenService.Catalogs;
    ThmCatalog? mapCatalog = map.World.Meta.Catalog;
    ThemeCatalogSource pick = catalogs.Find(mapCatalog?.Assets.Id) ?? catalogs.Selected;
    bool pickChanged = pick != catalogs.Selected;
    catalogs.Select(pick.Id);
    ImportedFormSettings? form = ImportedFormSettings.For(_levelGenService.RunInputs(), mapCatalog, pick, _levelGenService.Catalog);
    DatLevelGenSettings? settings = form?.Settings ?? (pickChanged ? _view.CaptureSettings() : null);
    if (settings != null) ShowSettings(settings with { Catalog = pick.Id });

    ShowImported(map);
    if (form is { GivesOtherMap: true }) _statusLog.Add(LevelGenStatusMessages.ImportedFormDiffers);
    Imported?.Invoke(this, map);
    return true;
  }

  /// <inheritdoc />
  public bool Restore(ImportedMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (!CanImport || !_levelGenService.Import(map)) return false;
    ShowImported(map);
    return true;
  }

  /// <summary>
  /// Makes the buttons follow an imported map and logs it.
  /// </summary>
  /// <param name="map">Map the service has taken.</param>
  private void ShowImported(ImportedMap map)
  {
    GenerationStatus status = _levelGenService.Status();
    ApplyUiState(LevelGenUiState.For(status.Result));
    (int errorCount, int warningCount) = CountIssues(status);
    _statusLog.Add(LevelGenStatusMessages.ForImport(
      map.FilePath, status.Result, map.World.Phase, map.World.Graph.Nodes.Count, map.World.Graph.Edges.Count, map.World.Stats.Steps,
      LevelMapCounts.Of(map.World.Map), errorCount, warningCount, map.ContinueProblem));
  }

  /// <inheritdoc />
  public void ReportExport(string filePath) => _statusLog.Add(LevelGenStatusMessages.ForExport(filePath));

  /// <inheritdoc />
  public void ReportToolExport(string filePath)
  {
    _statusLog.Add(LevelGenStatusMessages.ToolExport);
    ReportExport(filePath);
  }

  /// <inheritdoc />
  public void ReportToolOptions(string changes) => _statusLog.Add(LevelGenStatusMessages.ForToolOptions(changes));

  /// <inheritdoc />
  public void ReportToolDeletion(string filePath) => _statusLog.Add(LevelGenStatusMessages.ForToolDeletion(filePath));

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
  /// Starts a generation loop from the form seed (see <see cref="LevelGenLoop"/>), unless no run can be started (logged).
  /// </summary>
  private void StartLoop()
  {
    if (NewRunProblem() is { } problem)
    {
      _statusLog.Add(LevelGenStatusMessages.ForLoopRefused(problem));
      return;
    }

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
    if (!_levelGenService.Start(_view.BuildProps(), BuildOverrides()))
    {
      _statusLog.Add(LevelGenStatusMessages.ForLoopStartFailed(_loop.CurrentSeed, StartProblem()));
      EndLoop();
      return;
    }

    // Each loop map is framed only when that zooms out, so the view settles on the biggest map seen.
    _levelRealService?.RequestFraming(EnCameraFraming.ZoomOutOnly);
    ApplyUiState(LevelGenUiState.Looping);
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
      ApplyUiState(LevelGenUiState.AllDisabled);
      IsAwaitingResult = true;
      return;
    }

    // The run is not running anymore (it ended this frame); its result is polled as usual.
    if (!IsAwaitingResult) ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
  }

  /// <summary>
  /// Ends the loop (failure) and restores the loop button and the state of the other buttons.
  /// </summary>
  private void EndLoop()
  {
    _loop.End();
    _view.ShowLooping(false);
    ApplyUiState(LevelGenUiState.For(_levelGenService.Status().Result));
  }

  #endregion

  #region Quick generate

  /// <summary>
  /// Generates one map (F5): with the seed in the box if it was not generated yet, otherwise with
  /// the next seed (see <see cref="LevelGenQuickGenerate.SeedFor"/>). The outcome is reported by <see cref="Update"/>.
  /// Does nothing when blocked (see <see cref="LevelGenQuickGenerate.CanStart"/>).
  /// </summary>
  /// <returns>True when a run was started; false when blocked, or when the service refused (the reason is logged).</returns>
  public bool QuickGenerate()
  {
    if (!LevelGenQuickGenerate.CanStart(_levelGenService.Status().Result, _loop.IsActive, IsAwaitingResult)) return false;

    // Before the seed is changed: a run that can't start must not use one up.
    if (NewRunProblem() is { } problem)
    {
      _statusLog.Add(LevelGenStatusMessages.ForQuickGenerateRefused(problem));
      return false;
    }

    // The box holds the seed before the run starts, so a failure is reproducible with Start.
    string seed = LevelGenQuickGenerate.SeedFor(_view.Seed, _levelGenService.RunInputs()?.Props?.TextSeed);
    _view.Seed = seed;
    if (!_levelGenService.Start(_view.BuildProps(), BuildOverrides()))
    {
      _statusLog.Add(LevelGenStatusMessages.ForQuickGenerateStartFailed(seed, StartProblem()));
      return false;
    }

    _levelRealService?.RequestFraming(EnCameraFraming.Always);
    _statusLog.Add(LevelGenStatusMessages.ForQuickGenerateStart(seed));
    ApplyUiState(LevelGenUiState.For(EnGenResult.Running));
    _view.ResetProgress(_levelGenService.Status().Completion); // new run: no easing from the previous one
    IsAwaitingResult = true;
    return true;
  }

  #endregion
}
