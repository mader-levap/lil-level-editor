using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// What <see cref="InspectCommands"/> needs from the editor.
/// </summary>
/// <param name="FindControl">Finds the control of level generation (game thread); returns null while there is no UI.</param>
/// <param name="IsMachinimaPlaying">Tells whether a machinima plays (game thread).</param>
/// <param name="ReadMap">
/// Reads a map file (pool thread); throws <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/> or
/// <see cref="InvalidDataException"/> when it cannot.
/// </param>
public sealed record InspectCommandHost(
  Func<ILevelGenControl?> FindControl, Func<bool> IsMachinimaPlaying, Func<string, ImportedMap> ReadMap);

/// <summary>
/// Waiting times of <see cref="InspectCommands"/>; tests use shorter ones.
/// </summary>
/// <param name="GameThread">Longest wait for the game thread to begin.</param>
/// <param name="Poll">Pause between two looks at whether a command is finished.</param>
/// <param name="Settle">Longest wait for a command to finish.</param>
public sealed record InspectCommandTiming(TimeSpan GameThread, TimeSpan Poll, TimeSpan Settle)
{
  /// <summary>
  /// Gets the times used by the editor. Together with <see cref="InspectCommands.MaxFollowUpDelayMs"/> they must stay
  /// below the request timeout of the MCP server (<c>EditorInspectClient</c>).
  /// </summary>
  public static InspectCommandTiming Default { get; } =
    new(TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(50), TimeSpan.FromSeconds(10));
}

/// <summary>
/// Carries out requests that operate level generation: start, step, pause, stop, clear, loop and map import. Engine- and
/// transport-free, like <see cref="WorldInspector"/>, which answers the requests that only read.
/// </summary>
/// <remarks>
/// Runs on pool threads; everything that touches level generation goes through the <see cref="GameThreadQueue"/>.
/// Commands go through <see cref="ILevelGenControl"/>, so the editor's UI follows them.
/// </remarks>
public sealed class InspectCommands
{
  #region Routes

  /// <summary>Route that starts or continues a run.</summary>
  public const string StartRoute = "generation/start";

  /// <summary>Route that makes one step.</summary>
  public const string StepRoute = "generation/step";

  /// <summary>Route that pauses the run.</summary>
  public const string PauseRoute = "generation/pause";

  /// <summary>Route that stops the run.</summary>
  public const string StopRoute = "generation/stop";

  /// <summary>Route that clears the map.</summary>
  public const string ClearRoute = "generation/clear";

  /// <summary>Route that switches the loop on or off.</summary>
  public const string LoopRoute = "generation/loop";

  /// <summary>Route that imports a map file.</summary>
  public const string ImportRoute = "import";

  /// <summary>Longest delay of a follow-up, in milliseconds.</summary>
  public const int MaxFollowUpDelayMs = 5000;

  /// <summary>Value of <c>graphBuilder</c> that leaves the choice to the library.</summary>
  private const string AutoGraphBuilder = "auto";

  /// <summary>Parameters that change form values.</summary>
  private static readonly string[] InputParameters = ["seed", "difficulty", "manyThemes", "graphBuilder"];

  /// <summary>Known parameters by route. Others are refused: a misspelled one must not start something else than asked.</summary>
  private static readonly Dictionary<string, string[]> Parameters = new()
  {
    [StartRoute] = [.. InputParameters, "then", "afterMs", "wait"],
    [StepRoute] = [.. InputParameters, "wait"],
    [PauseRoute] = ["wait"],
    [StopRoute] = ["wait"],
    [ClearRoute] = [],
    [LoopRoute] = ["on", .. InputParameters],
    [ImportRoute] = ["path"],
  };

  /// <summary>
  /// Tells whether a route is a command.
  /// </summary>
  /// <param name="route">Route, normalized (see <see cref="InspectRequest.Route"/>).</param>
  /// <returns>True for a route that <see cref="HandleAsync"/> answers.</returns>
  public static bool Handles(string route) => Parameters.ContainsKey(route);

  /// <summary>
  /// Lists the parameters of a command, for the help answer.
  /// </summary>
  /// <param name="route">Command route.</param>
  /// <returns>Parameter names; null when it has none.</returns>
  internal static string? ParametersOf(string route) => Parameters[route] is { Length: > 0 } names ? string.Join(", ", names) : null;

  #endregion

  /// <summary>Work for the game thread.</summary>
  private readonly GameThreadQueue _gameThread;

  /// <summary>Takes a snapshot of the generation state (game thread).</summary>
  private readonly Func<InspectSnapshot> _takeSnapshot;

  /// <summary>Editor parts the commands need.</summary>
  private readonly InspectCommandHost _host;

  /// <summary>Waiting times.</summary>
  private readonly InspectCommandTiming _timing;

  /// <summary>
  /// Creates the command handler.
  /// </summary>
  /// <param name="gameThread">Work for the game thread.</param>
  /// <param name="takeSnapshot">Takes a snapshot of the generation state (called on the game thread).</param>
  /// <param name="host">Editor parts the commands need.</param>
  /// <param name="timing">Waiting times; null for <see cref="InspectCommandTiming.Default"/>.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public InspectCommands(GameThreadQueue gameThread, Func<InspectSnapshot> takeSnapshot, InspectCommandHost host,
                         InspectCommandTiming? timing = null)
  {
    _gameThread = gameThread ?? throw new ArgumentNullException(nameof(gameThread));
    _takeSnapshot = takeSnapshot ?? throw new ArgumentNullException(nameof(takeSnapshot));
    _host = host ?? throw new ArgumentNullException(nameof(host));
    _timing = timing ?? InspectCommandTiming.Default;
  }

  /// <summary>
  /// Carries out a command. Pool thread.
  /// </summary>
  /// <param name="request">Request; its route must be a command (see <see cref="Handles"/>).</param>
  /// <param name="stopping">Cancelled on shutdown.</param>
  /// <returns>
  /// Answer with the state reached (see <see cref="DatInspectCommand"/>); an error answer for bad parameters or a command
  /// that is not possible now.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
  /// <exception cref="TimeoutException">The game thread did not answer in time.</exception>
  /// <exception cref="OperationCanceledException">The editor is shutting down.</exception>
  /// <exception cref="ObjectDisposedException">The editor is shutting down.</exception>
  public async Task<InspectResponse> HandleAsync(InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(request);
    try
    {
      CheckParameterNames(request);
      return InspectResponse.Success(await CarryOutAsync(Parse(request), stopping).ConfigureAwait(false));
    }
    catch (InspectException exception)
    {
      return InspectResponse.Error(exception.StatusCode, exception.Message);
    }
  }

  #region Reading requests

  /// <summary>
  /// A command read from a request.
  /// </summary>
  /// <param name="Execute">Gives the command (game thread).</param>
  /// <param name="Wait">Whether to answer only when the command is finished.</param>
  /// <param name="FollowUp">Command to give after it; null for none.</param>
  private sealed record ParsedCommand(Func<ILevelGenControl, LevelGenCommandResult> Execute, bool Wait, FollowUp? FollowUp = null);

  /// <summary>
  /// A command that follows a start.
  /// </summary>
  /// <param name="Name">Name as given.</param>
  /// <param name="Command">Command.</param>
  /// <param name="Delay">Delay after the start; zero gives it in the same frame.</param>
  private sealed record FollowUp(string Name, EnLevelGenCommand Command, TimeSpan Delay);

  /// <summary>
  /// Refuses unknown parameters.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <exception cref="InspectException">Unknown route or parameter.</exception>
  private static void CheckParameterNames(InspectRequest request)
  {
    if (!Parameters.TryGetValue(request.Route, out string[]? known))
      throw new InspectException($"Unknown command '{request.Route}'. See 'help'.", InspectResponse.NotFound);

    foreach (string name in request.Query.Keys)
    {
      if (known.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
      throw new InspectException(
        $"Unknown parameter '{name}' for '{request.Route}'. It takes {ParametersOf(request.Route) ?? "no parameters"}.");
    }
  }

  /// <summary>
  /// Reads the command of a request; for an import this reads the file.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Command.</returns>
  /// <exception cref="InspectException">Bad parameter, or an unreadable map file.</exception>
  private ParsedCommand Parse(InspectRequest request)
  {
    switch (request.Route)
    {
      case ImportRoute:
        ImportedMap map = ReadMap(request);
        return new ParsedCommand(control => control.ImportMap(map), Wait: true);
      case LoopRoute:
        if (request.Text("on") == null) throw new InspectException("Parameter 'on' is required.");
        bool on = request.Bool("on", false);
        // A loop has no end to wait for.
        return Simple(on ? EnLevelGenCommand.LoopOn : EnLevelGenCommand.LoopOff, ReadInputs(request), wait: !on);
      case StartRoute:
        return Simple(EnLevelGenCommand.Start, ReadInputs(request), request.Bool("wait", true)) with { FollowUp = ReadFollowUp(request) };
      case StepRoute:
        return Simple(EnLevelGenCommand.Step, ReadInputs(request), request.Bool("wait", true));
      case PauseRoute:
        return Simple(EnLevelGenCommand.Pause, null, request.Bool("wait", true));
      case StopRoute:
        return Simple(EnLevelGenCommand.Stop, null, request.Bool("wait", true));
      default:
        return Simple(EnLevelGenCommand.Clear, null, wait: true);
    }

    static ParsedCommand Simple(EnLevelGenCommand command, LevelGenCommandInputs? inputs, bool wait) =>
      new(control => control.Execute(command, inputs), wait);
  }

  /// <summary>
  /// Reads the form values to change.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Values; empty when none is given.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private static LevelGenCommandInputs ReadInputs(InspectRequest request)
  {
    // Not trimmed like other texts: spaces are part of a seed.
    string? seed = request.Query.GetValueOrDefault("seed");
    if (string.IsNullOrWhiteSpace(seed)) seed = null;
    int? difficulty = request.Text("difficulty") == null ? null : request.Int("difficulty", 0);
    bool? manyThemes = request.Text("manyThemes") == null ? null : request.Bool("manyThemes", false);
    return new LevelGenCommandInputs(seed, difficulty, manyThemes, ReadOverrides(request));
  }

  /// <summary>
  /// Reads the graph builder.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Overrides; null when none is given.</returns>
  /// <exception cref="InspectException">Unknown graph builder.</exception>
  private static LevelGenConfigOverrides? ReadOverrides(InspectRequest request)
  {
    if (request.Text("graphBuilder") is not { } text) return null;
    if (text.Equals(AutoGraphBuilder, StringComparison.OrdinalIgnoreCase)) return LevelGenConfigOverrides.None;

    // By name only; Enum.Parse would take numbers too.
    foreach (EnGraphBuilder builder in Enum.GetValues<EnGraphBuilder>())
    {
      if (text.Equals(builder.ToString(), StringComparison.OrdinalIgnoreCase)) return new LevelGenConfigOverrides(builder);
    }
    throw new InspectException(
      $"Parameter 'graphBuilder' must be {string.Join(", ", Enum.GetNames<EnGraphBuilder>())} or {AutoGraphBuilder}, got '{text}'.");
  }

  /// <summary>
  /// Reads the follow-up of a start.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Follow-up; null when none is given.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private static FollowUp? ReadFollowUp(InspectRequest request)
  {
    string? name = request.Text("then")?.ToLowerInvariant();
    if (name == null)
    {
      if (request.Text("afterMs") != null) throw new InspectException("Parameter 'afterMs' needs 'then'.");
      return null;
    }

    EnLevelGenCommand command = name switch
    {
      "pause" => EnLevelGenCommand.Pause,
      "stop" => EnLevelGenCommand.Stop,
      _ => throw new InspectException($"Parameter 'then' must be 'pause' or 'stop', got '{name}'."),
    };
    int delay = request.Int("afterMs", 0);
    if (delay is < 0 or > MaxFollowUpDelayMs)
      throw new InspectException($"Parameter 'afterMs' must be between 0 and {MaxFollowUpDelayMs}.");
    return new FollowUp(name, command, TimeSpan.FromMilliseconds(delay));
  }

  /// <summary>
  /// Reads the map file of an import.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Map.</returns>
  /// <exception cref="InspectException">Missing or relative path, or the file could not be read.</exception>
  private ImportedMap ReadMap(InspectRequest request)
  {
    string path = request.Text("path") ?? throw new InspectException("Parameter 'path' is required.");
    if (!Path.IsPathFullyQualified(path)) throw new InspectException($"Parameter 'path' must be absolute, got '{path}'.");

    try
    {
      return _host.ReadMap(path);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
    {
      // A bad file is the caller's problem; tell it why.
      throw new InspectException($"Could not read '{path}': {exception.Message}");
    }
  }

  #endregion

  #region Carrying out

  /// <summary>
  /// Gives a command and its follow-up, and waits for them when asked.
  /// </summary>
  /// <param name="command">Command.</param>
  /// <param name="stopping">Cancelled on shutdown.</param>
  /// <returns>State reached.</returns>
  /// <exception cref="InspectException">The command is not possible now.</exception>
  private async Task<DatInspectCommand> CarryOutAsync(ParsedCommand command, CancellationToken stopping)
  {
    var log = new List<LevelGenLogLine>(); // touched on the game thread only
    EventHandler<LevelGenLogLine> addLine = (_, line) => log.Add(line);
    ILevelGenControl? control = null;
    DatInspectFollowUp? followUp = null;
    long version = 0;

    try
    {
      await _gameThread.Run(() =>
      {
        control = FindReadyControl();
        control.LogLineAdded += addLine;
        LevelGenCommandResult result = command.Execute(control);
        if (result.Outcome != EnLevelGenCommandOutcome.Accepted) throw Refusal(result);

        version = _takeSnapshot().CommandVersion;
        // In the same frame, before the run had time to end.
        if (command.FollowUp is { } now && now.Delay == TimeSpan.Zero) followUp = GiveFollowUp(control, now, version);
        return true;
      }, _timing.GameThread).ConfigureAwait(false);

      ILevelGenControl given = control!; // set above, or the call threw
      if (command.FollowUp is { } later && later.Delay > TimeSpan.Zero)
      {
        await Task.Delay(later.Delay, stopping).ConfigureAwait(false);
        followUp = await _gameThread.Run(() => GiveFollowUp(given, later, version), _timing.GameThread).ConfigureAwait(false);
      }

      if (command.Wait) await WaitUntilSettledAsync(given, stopping).ConfigureAwait(false);

      return await _gameThread.Run(
        () => new DatInspectCommand(WorldInspector.Status(_takeSnapshot()), given.IsSettled, followUp, log.ToArray()),
        _timing.GameThread).ConfigureAwait(false);
    }
    finally
    {
      if (control != null) control.LogLineAdded -= addLine;
    }
  }

  /// <summary>
  /// Finds the control of level generation. Game thread.
  /// </summary>
  /// <returns>Control.</returns>
  /// <exception cref="InspectException">There is no UI yet, or a machinima plays.</exception>
  private ILevelGenControl FindReadyControl()
  {
    ILevelGenControl control = _host.FindControl()
      ?? throw new InspectException("The editor is still loading. Try again in a few seconds.", InspectResponse.Unavailable);
    // Like F5: a new level would spoil the clip.
    if (_host.IsMachinimaPlaying()) throw new InspectException("Not possible while a machinima plays.", InspectResponse.Conflict);
    return control;
  }

  /// <summary>
  /// Turns a refused command into an error answer.
  /// </summary>
  /// <param name="result">Result of the command.</param>
  /// <returns>Exception to throw.</returns>
  private static InspectException Refusal(LevelGenCommandResult result) => new(
    result.Reason ?? "The command was refused.",
    result.Outcome == EnLevelGenCommandOutcome.InvalidInputs ? InspectResponse.BadRequest : InspectResponse.Conflict);

  /// <summary>
  /// Gives the follow-up of a start, unless its run is not running anymore. Game thread.
  /// </summary>
  /// <param name="control">Control.</param>
  /// <param name="followUp">Follow-up.</param>
  /// <param name="version">Command version right after the start.</param>
  /// <returns>What became of it.</returns>
  private DatInspectFollowUp GiveFollowUp(ILevelGenControl control, FollowUp followUp, long version)
  {
    InspectSnapshot before = _takeSnapshot();
    // Another run may have been started meanwhile, by the user for example; it must be left alone.
    if (before.CommandVersion != version) return NotDone("Another command was given meanwhile.");
    if (before.Status.Result != EnGenResult.Running) return NotDone(TooLate(before.Status.Result));

    LevelGenCommandResult result = control.Execute(followUp.Command);
    if (result.Outcome == EnLevelGenCommandOutcome.Accepted) return new DatInspectFollowUp(followUp.Name, true, null);

    // The run goes on in the background and may have ended right now.
    EnGenResult after = _takeSnapshot().Status.Result;
    return NotDone(after == EnGenResult.Running ? result.Reason : TooLate(after));

    DatInspectFollowUp NotDone(string? reason) => new(followUp.Name, false, reason);

    static string TooLate(EnGenResult result) => $"Too late: the run had already ended ({result}).";
  }

  /// <summary>
  /// Waits until nothing is going on anymore, but not longer than <see cref="InspectCommandTiming.Settle"/>.
  /// </summary>
  /// <param name="control">Control.</param>
  /// <param name="stopping">Cancelled on shutdown.</param>
  /// <returns>Task that ends with the wait.</returns>
  private async Task WaitUntilSettledAsync(ILevelGenControl control, CancellationToken stopping)
  {
    var clock = Stopwatch.StartNew();
    while (!await _gameThread.Run(() => control.IsSettled, _timing.GameThread).ConfigureAwait(false))
    {
      if (clock.Elapsed >= _timing.Settle) return;
      await Task.Delay(_timing.Poll, stopping).ConfigureAwait(false);
    }
  }

  #endregion
}
