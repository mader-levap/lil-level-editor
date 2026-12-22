using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools that operate level generation in the running editor: one tool per command route, answering with the
/// editor's JSON. The tools of <see cref="WorldInspectTools"/> only look at the result.
/// </summary>
/// <remarks>The editor's UI follows: buttons, forms, camera and status log behave as if the user had clicked.</remarks>
[McpServerToolType]
public sealed class GenerationTools
{
  /// <summary>What every command answers.</summary>
  private const string AnswerNote =
    " Answers with the generation status, 'settled' (whether everything is finished and drawn) and the new lines of the " +
    "editor's status log. Fails with 409 and the reason when the command is not possible now.";

  /// <summary>Description of the wait parameter.</summary>
  private const string WaitNote =
    "Answer only when the run has ended and the level is drawn, after 10 s at the latest (default true).";

  /// <summary>Description of the seed parameter.</summary>
  private const string SeedNote = "Seed text. Omit to keep the one in the form.";

  /// <summary>Description of the difficulty parameter.</summary>
  private const string DifficultyNote = "Difficulty: 0, 5, 10, 15 or 20. Omit to keep the one in the form.";

  /// <summary>Description of the many themes parameter.</summary>
  private const string ManyThemesNote = "Whether the map may use different themes. Omit to keep the form's value.";

  /// <summary>Description of the graph builder parameter.</summary>
  private const string GraphBuilderNote =
    "Graph builder: OneNode, Simple, Linear, or auto to let the library choose. Omit to keep the form's value.";

  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public GenerationTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Starts or continues generation.</summary>
  /// <param name="seed">Seed text.</param>
  /// <param name="difficulty">Difficulty.</param>
  /// <param name="manyThemes">Many themes.</param>
  /// <param name="graphBuilder">Graph builder.</param>
  /// <param name="then">Follow-up command.</param>
  /// <param name="afterMs">Delay of the follow-up.</param>
  /// <param name="wait">Whether to wait for the end.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_start", ReadOnly = false, Destructive = true), Description(
    "Generates a level in the running editor, or continues a paused run to its end. Replaces the level the user sees. " +
    "Given values are written into the editor's forms; a paused run keeps its own, so they are refused then. A run takes " +
    "well under a second: to pause or stop one, use 'then', which the editor carries out itself ('followUp' in the answer " +
    "tells whether it came in time)." + AnswerNote)]
  public Task<string> Start(
    [Description(SeedNote)] string? seed = null,
    [Description(DifficultyNote)] int? difficulty = null,
    [Description(ManyThemesNote)] bool? manyThemes = null,
    [Description(GraphBuilderNote)] string? graphBuilder = null,
    [Description("Command to give after the start: pause or stop.")] string? then = null,
    [Description("Delay of 'then' in milliseconds, 0 to 5000 (default 0: in the same frame).")] int? afterMs = null,
    [Description(WaitNote)] bool? wait = null,
    CancellationToken cancellationToken = default) =>
    Post("generation/start", cancellationToken, ("seed", seed), ("difficulty", Text(difficulty)), ("manyThemes", Text(manyThemes)),
         ("graphBuilder", graphBuilder), ("then", then), ("afterMs", Text(afterMs)), ("wait", Text(wait)));

  /// <summary>Makes one step.</summary>
  /// <param name="seed">Seed text.</param>
  /// <param name="difficulty">Difficulty.</param>
  /// <param name="manyThemes">Many themes.</param>
  /// <param name="graphBuilder">Graph builder.</param>
  /// <param name="wait">Whether to wait for the end of the step.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_step", ReadOnly = false, Destructive = true), Description(
    "Makes one generation step in the running editor. The run is paused afterwards, or finished after the last step. " +
    "Without a paused run it starts a new one, which replaces the level the user sees; only then may form values be given." + AnswerNote)]
  public Task<string> Step(
    [Description(SeedNote)] string? seed = null,
    [Description(DifficultyNote)] int? difficulty = null,
    [Description(ManyThemesNote)] bool? manyThemes = null,
    [Description(GraphBuilderNote)] string? graphBuilder = null,
    [Description(WaitNote)] bool? wait = null,
    CancellationToken cancellationToken = default) =>
    Post("generation/step", cancellationToken, ("seed", seed), ("difficulty", Text(difficulty)), ("manyThemes", Text(manyThemes)),
         ("graphBuilder", graphBuilder), ("wait", Text(wait)));

  /// <summary>Pauses the run.</summary>
  /// <param name="wait">Whether to wait until it is paused.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_pause", ReadOnly = false, Destructive = false), Description(
    "Pauses the running run after its current step. Usually too late for a run started with a separate call; see 'then' of " +
    "generation_start. Continue with generation_start or generation_step." + AnswerNote)]
  public Task<string> Pause(
    [Description(WaitNote)] bool? wait = null,
    CancellationToken cancellationToken = default) =>
    Post("generation/pause", cancellationToken, ("wait", Text(wait)));

  /// <summary>Stops the run.</summary>
  /// <param name="wait">Whether to wait until it is stopped.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_stop", ReadOnly = false, Destructive = true), Description(
    "Stops the running run, or discards a paused one. Its map is lost. Usually too late for a run started with a separate " +
    "call; see 'then' of generation_start." + AnswerNote)]
  public Task<string> Stop(
    [Description(WaitNote)] bool? wait = null,
    CancellationToken cancellationToken = default) =>
    Post("generation/stop", cancellationToken, ("wait", Text(wait)));

  /// <summary>Clears the map.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_clear", ReadOnly = false, Destructive = true), Description(
    "Clears the generated or imported map (also a paused run), so the editor is as before the first run." + AnswerNote)]
  public Task<string> Clear(CancellationToken cancellationToken = default) => Post("generation/clear", cancellationToken);

  /// <summary>Switches the loop.</summary>
  /// <param name="on">Whether the loop runs.</param>
  /// <param name="seed">Seed text.</param>
  /// <param name="difficulty">Difficulty.</param>
  /// <param name="manyThemes">Many themes.</param>
  /// <param name="graphBuilder">Graph builder.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_loop", ReadOnly = false, Destructive = true), Description(
    "Switches the generation loop on or off. The loop generates one level after another with the next seed each time and ends " +
    "by itself at the first failure. While it runs every other command is refused, so switch it off when done. Switching on " +
    "answers at once; form values may be given only then." + AnswerNote)]
  public Task<string> Loop(
    [Description("true to start the loop, false to stop it.")] bool on,
    [Description(SeedNote)] string? seed = null,
    [Description(DifficultyNote)] int? difficulty = null,
    [Description(ManyThemesNote)] bool? manyThemes = null,
    [Description(GraphBuilderNote)] string? graphBuilder = null,
    CancellationToken cancellationToken = default) =>
    Post("generation/loop", cancellationToken, ("on", Text(on)), ("seed", seed), ("difficulty", Text(difficulty)),
         ("manyThemes", Text(manyThemes)), ("graphBuilder", graphBuilder));

  /// <summary>Imports a map file.</summary>
  /// <param name="path">Map file.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "import_world", ReadOnly = false, Destructive = true), Description(
    "Shows a map file (.lilmap, for example one written by export_world) in the running editor instead of the current level. " +
    "The forms get the values it was generated with. A map that is not complete becomes a paused run that can be continued." + AnswerNote)]
  public Task<string> ImportWorld(
    [Description("Absolute path of the file to read.")] string path,
    CancellationToken cancellationToken = default) =>
    Post("import", cancellationToken, ("path", path));

  #region Helpers

  /// <summary>
  /// Gives the editor a command.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <param name="parameters">Parameters as name, value pairs; null values are left out.</param>
  /// <returns>JSON answer.</returns>
  private Task<string> Post(string route, CancellationToken cancellationToken, params (string Name, string? Value)[] parameters)
  {
    var pairs = new List<KeyValuePair<string, string?>>(parameters.Length);
    foreach ((string name, string? value) in parameters) pairs.Add(new KeyValuePair<string, string?>(name, value));
    return _client.PostAsync(route, pairs, cancellationToken);
  }

  /// <summary>Formats an optional integer for a query.</summary>
  /// <param name="value">Value.</param>
  /// <returns>Text, or null.</returns>
  private static string? Text(int? value) => value?.ToString(CultureInfo.InvariantCulture);

  /// <summary>Formats an optional boolean for a query.</summary>
  /// <param name="value">Value.</param>
  /// <returns><c>true</c>, <c>false</c> or null.</returns>
  private static string? Text(bool? value) => value switch { true => "true", false => "false", null => null };

  #endregion
}
