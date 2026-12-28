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
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Waiting times of <see cref="InspectCommands"/>; tests use shorter ones.
/// </summary>
/// <param name="Poll">Pause between two looks at whether a command is finished.</param>
/// <param name="Settle">Longest wait for a command to finish.</param>
public sealed record InspectCommandTiming(TimeSpan Poll, TimeSpan Settle)
{
  /// <summary>
  /// Gets the times used by the editor. Together with <see cref="InspectCommands.MaxFollowUpDelayMs"/> they must stay
  /// below the request timeout of the MCP server (<c>EditorInspectClient</c>).
  /// </summary>
  public static InspectCommandTiming Default { get; } =
    new(TimeSpan.FromMilliseconds(50), TimeSpan.FromSeconds(10));
}

/// <summary>
/// Carries out requests that operate level generation: start, step, pause, stop, clear, next seed, loop and map
/// import. Engine- and transport-free, like <see cref="WorldInspector"/>, which answers requests about the world.
/// </summary>
/// <remarks>
/// Runs on pool threads; everything that touches level generation goes through the <see cref="InspectGate"/>.
/// Commands go through <see cref="ILevelGenControl"/>, so the editor's UI follows them.
/// </remarks>
public sealed class InspectCommands : IInspectArea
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

  /// <summary>Route that generates a map with the next seed.</summary>
  public const string NextRoute = "generation/next";

  /// <summary>Route that switches the loop on or off.</summary>
  public const string LoopRoute = "generation/loop";

  /// <summary>Route that imports a map file.</summary>
  public const string ImportRoute = "import";

  /// <summary>Longest delay of a follow-up, in milliseconds.</summary>
  public const int MaxFollowUpDelayMs = 5000;

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    Command(StartRoute, "Generates a level, or continues a paused run to its end. Given values are written into the forms first " +
            $"(graphBuilder or 'start...' 'auto': left to the library; another value switches the configuration override on, " +
            $"unless '{InspectForms.OverrideActiveParameter}' is given). 'then' (pause or stop) follows after 'afterMs' (0 to {MaxFollowUpDelayMs}).",
            [.. InspectForms.Parameters, "then", "afterMs", "wait"]),
    Command(StepRoute, "Makes one generation step; a new run starts when none is paused.", [.. InspectForms.Parameters, "wait"]),
    Command(PauseRoute, "Pauses the running run.", "wait"),
    Command(StopRoute, "Stops the running run, or discards a paused one.", "wait"),
    Command(ClearRoute, "Clears the generated map."),
    Command(NextRoute, "Generates a level like F5: with the seed in the form if it was not generated yet, otherwise with the next one.", "wait"),
    // A loop counts up from its first seed, so a random one makes no sense; it starts at 0 when the form holds no number.
    Command(LoopRoute, "Switches the generation loop on or off ('on', required). It counts up from the seed, from 0 when that is no number.",
            ["on", .. InspectForms.Parameters.Where(name => name != InspectForms.RandomSeedParameter)]),
    Command(ImportRoute, "Shows a map file (absolute path) instead of the current level.", "path"),
  ];

  /// <summary>
  /// Describes a command. Like F5, commands are refused while a menu, a dialog or a machinima would keep the user from them.
  /// </summary>
  /// <param name="name">Route.</param>
  /// <param name="description">What it does.</param>
  /// <param name="parameters">Known parameters.</param>
  /// <returns>Route.</returns>
  private static InspectRoute Command(string name, string description, params string[] parameters) =>
    InspectRoute.Change(name, description, EnInspectBlock.Busy, parameters);

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  #endregion

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Takes a snapshot of the generation state (game thread).</summary>
  private readonly Func<InspectSnapshot> _takeSnapshot;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>Waiting times.</summary>
  private readonly InspectCommandTiming _timing;

  /// <summary>
  /// Creates the command handler.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="takeSnapshot">Takes a snapshot of the generation state (called on the game thread).</param>
  /// <param name="host">Editor parts.</param>
  /// <param name="timing">Waiting times; null for <see cref="InspectCommandTiming.Default"/>.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public InspectCommands(InspectGate gate, Func<InspectSnapshot> takeSnapshot, InspectHost host,
                         InspectCommandTiming? timing = null)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _takeSnapshot = takeSnapshot ?? throw new ArgumentNullException(nameof(takeSnapshot));
    _host = host ?? throw new ArgumentNullException(nameof(host));
    _timing = timing ?? InspectCommandTiming.Default;
  }

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    return await CarryOutAsync(Parse(request), route.BlockedBy, stopping).ConfigureAwait(false);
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
        return Simple(on ? EnLevelGenCommand.LoopOn : EnLevelGenCommand.LoopOff, InspectForms.Read(request), wait: !on);
      case StartRoute:
        return Simple(EnLevelGenCommand.Start, InspectForms.Read(request), request.Bool("wait", true)) with { FollowUp = ReadFollowUp(request) };
      case StepRoute:
        return Simple(EnLevelGenCommand.Step, InspectForms.Read(request), request.Bool("wait", true));
      case PauseRoute:
        return Simple(EnLevelGenCommand.Pause, null, request.Bool("wait", true));
      case StopRoute:
        return Simple(EnLevelGenCommand.Stop, null, request.Bool("wait", true));
      case NextRoute:
        return Simple(EnLevelGenCommand.Next, null, request.Bool("wait", true));
      default:
        return Simple(EnLevelGenCommand.Clear, null, wait: true);
    }

    static ParsedCommand Simple(EnLevelGenCommand command, LevelGenCommandInputs? inputs, bool wait) =>
      new(control => control.Execute(command, inputs), wait);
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
    string path = request.AbsolutePath("path");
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
  /// <param name="blockedBy">States of the editor in which it is refused.</param>
  /// <param name="stopping">Canceled on shutdown.</param>
  /// <returns>State reached.</returns>
  /// <exception cref="InspectException">The command is not possible now.</exception>
  private async Task<DatInspectCommand> CarryOutAsync(ParsedCommand command, EnInspectBlock blockedBy, CancellationToken stopping)
  {
    var log = new List<LevelGenLogLine>(); // touched on the game thread only
    EventHandler<LevelGenLogLine> addLine = (_, line) => log.Add(line);
    ILevelGenControl? control = null;
    DatInspectFollowUp? followUp = null;
    long version = 0;

    try
    {
      await _gate.RunAsync(blockedBy, () =>
      {
        control = InspectGate.Require(_host.FindLevelGen());
        control.LogLineAdded += addLine;
        LevelGenCommandResult result = command.Execute(control);
        if (result.Outcome != EnLevelGenCommandOutcome.Accepted) throw Refusal(result);

        version = _takeSnapshot().CommandVersion;
        // In the same frame, before the run had time to end.
        if (command.FollowUp is { } now && now.Delay == TimeSpan.Zero) followUp = GiveFollowUp(control, now, version);
        return true;
      }).ConfigureAwait(false);

      ILevelGenControl given = control!; // set above, or the call threw
      if (command.FollowUp is { } later && later.Delay > TimeSpan.Zero)
      {
        await Task.Delay(later.Delay, stopping).ConfigureAwait(false);
        // Announced with the start, so nothing opened meanwhile keeps it back.
        followUp = await GiveLateFollowUpAsync(given, later, version).ConfigureAwait(false);
      }

      if (command.Wait) await WaitUntilSettledAsync(given, stopping).ConfigureAwait(false);

      try
      {
        return await _gate.RunAsync(EnInspectBlock.None,
          () => new DatInspectCommand(WorldInspector.Status(_takeSnapshot()), given.IsSettled, followUp, log.ToArray()))
          .ConfigureAwait(false);
      }
      catch (TimeoutException)
      {
        throw new InspectException(
          "The command was accepted, but the editor does not answer now, so what became of it is not known. Do not give it again; " +
          "ask 'status' in a while.", InspectResponse.Unavailable);
      }
    }
    finally
    {
      if (control != null) control.LogLineAdded -= addLine;
    }
  }

  /// <summary>
  /// Gives a follow-up that had to wait. Pool thread.
  /// </summary>
  /// <param name="control">Control.</param>
  /// <param name="followUp">Follow-up.</param>
  /// <param name="version">Command version right after the start.</param>
  /// <returns>What became of it.</returns>
  private async Task<DatInspectFollowUp> GiveLateFollowUpAsync(ILevelGenControl control, FollowUp followUp, long version)
  {
    try
    {
      return await _gate.RunAsync(EnInspectBlock.None, () => GiveFollowUp(control, followUp, version)).ConfigureAwait(false);
    }
    catch (TimeoutException)
    {
      return new DatInspectFollowUp(followUp.Name, false, "The editor did not answer in time.");
    }
  }

  /// <summary>
  /// Turns a refused command into an error answer.
  /// </summary>
  /// <param name="result">Result of the command.</param>
  /// <returns>Exception to throw.</returns>
  internal static InspectException Refusal(LevelGenCommandResult result) => new(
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
  /// Waits until nothing is going on anymore, but not longer than <see cref="InspectCommandTiming.Settle"/>. A frame that takes
  /// long, for example because a big level is drawn, is part of the wait and no failure: the command was accepted.
  /// </summary>
  /// <param name="control">Control.</param>
  /// <param name="stopping">Canceled on shutdown.</param>
  /// <returns>Task that ends with the wait.</returns>
  private async Task WaitUntilSettledAsync(ILevelGenControl control, CancellationToken stopping)
  {
    var clock = Stopwatch.StartNew();
    while (true)
    {
      try
      {
        if (await _gate.RunAsync(EnInspectBlock.None, () => control.IsSettled).ConfigureAwait(false)) return;
      }
      catch (TimeoutException)
      {
        // Not settled as far as anyone knows.
      }
      if (clock.Elapsed >= _timing.Settle) return;
      await Task.Delay(_timing.Poll, stopping).ConfigureAwait(false);
    }
  }

  #endregion
}
