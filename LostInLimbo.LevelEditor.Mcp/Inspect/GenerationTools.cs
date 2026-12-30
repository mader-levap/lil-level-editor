using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools that operate level generation in the running editor: one tool per command route, answering with the
/// editor's JSON. The tools of <see cref="WorldInspectTools"/> look at the result.
/// </summary>
/// <remarks>The editor's UI follows: buttons, forms, camera and status log behave as if the user had clicked.</remarks>
[McpServerToolType]
public sealed class GenerationTools
{
  /// <summary>End of the description of every command: when it is refused, and what it answers.</summary>
  private const string AnswerNote =
    " Refused while the main menu or a dialog is open (see ui_state) or a machinima plays." +
    " Answers with the generation status, 'settled' (whether everything is finished and drawn) and the new lines of the " +
    "editor's status log. Fails with 409 and the reason when the command is not possible now.";

  /// <summary>Description of the wait parameter.</summary>
  private const string WaitNote =
    "Answer only when nothing runs anymore and the level is drawn, after 10 s at the latest (default true).";

  /// <summary>Description of the seed parameter.</summary>
  internal const string SeedNote = "Seed text. Omit to keep the one in the form.";

  /// <summary>Description of the random seed parameter.</summary>
  internal const string RandomSeedNote =
    "true leaves the seed box blank: a different level each time, which its seed cannot bring back (use export_world to keep " +
    "it). Not together with seed.";

  /// <summary>Description of the difficulty parameter.</summary>
  internal const string DifficultyNote = "Difficulty: 0, 5, 10, 15 or 20. Omit to keep the one in the form.";

  /// <summary>Description of the many themes parameter.</summary>
  internal const string ManyThemesNote = "Whether the map may use different themes. Omit to keep the form's value.";

  /// <summary>Description of the graph builder parameter.</summary>
  internal const string GraphBuilderNote =
    "Graph builder: OneNode, Simple, Linear, or auto to let the library choose. Omit to keep the form's value. " + OverrideNote;

  /// <summary>Description of the parameter that switches the configuration override.</summary>
  internal const string OverrideActiveNote =
    "Whether the configuration override (graphBuilder and start...) is on. While it is off, its values are kept but have no effect: the " +
    "library chooses the graph builder, and the map starts with the catalog's first builder. When omitted, any value other than 'auto' for " +
    "one of them switches it on, and with it the other values still in the form (see forms); otherwise it stays as it is.";

  /// <summary>Description of the theme catalog parameter.</summary>
  internal const string CatalogNote =
    "Id of the theme catalog to make the level from, one of 'catalogs' in forms. Omit to keep the one in the form.";

  /// <summary>Description of the start builder parameter.</summary>
  internal const string StartBuilderNote =
    "Map builder the map starts with, one of 'startBuilders' in forms, such as room.bathroom for a single bathroom. " + StartNote;

  /// <summary>Description of the start size parameter.</summary>
  internal const string StartSizeNote =
    "Size of the start area in cells, X x Y x Z, for example '4 x 7 x 3' (a cell is 1 m; Z is up). The placeholder builder ignores it. " + StartNote;

  /// <summary>Description of the start theme parameter.</summary>
  internal const string StartThemeNote = "Theme of the start area, one of 'startThemes' in forms. " + StartNote;

  /// <summary>Description of the start subtheme parameter.</summary>
  internal const string StartSubthemeNote = "Subtheme of the start area, one of the theme's; needs a theme. " + StartNote;

  /// <summary>Description of the start zone parameter.</summary>
  internal const string StartZoneNote = "Zone of the start area, one that theme and subtheme allow; needs a theme. " + StartNote;

  /// <summary>Description of the start tags parameter.</summary>
  internal const string StartTagsNote = "Tags of the start area, separated by commas, for example 'm.washing, m.grand'. " + StartNote;

  /// <summary>Description of the start graph parameter.</summary>
  internal const string StartGraphNote =
    "Whether the level graph decides about the map: yes or no. A single room ignores the graph unless this is yes, which needs a graph " +
    "of one node (graphBuilder OneNode). " + StartNote;

  /// <summary>End of the description of every start parameter.</summary>
  private const string StartNote = "'auto' leaves it to the library. Omit to keep the form's value. " + OverrideNote;

  /// <summary>End of the description of every parameter of the configuration override.</summary>
  private const string OverrideNote = "Part of the override, see overrideActive.";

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
  /// <param name="catalog">Theme catalog.</param>
  /// <param name="randomSeed">Whether the seed box is left blank.</param>
  /// <param name="then">Follow-up command.</param>
  /// <param name="afterMs">Delay of the follow-up.</param>
  /// <param name="wait">Whether to wait for the end.</param>
  /// <param name="startBuilder">Start: map builder.</param>
  /// <param name="startSize">Start: size.</param>
  /// <param name="startTheme">Start: theme.</param>
  /// <param name="startSubtheme">Start: subtheme.</param>
  /// <param name="startZone">Start: zone.</param>
  /// <param name="startTags">Start: tags.</param>
  /// <param name="startGraph">Start: whether the graph decides.</param>
  /// <param name="overrideActive">Whether the configuration override is on.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_start", ReadOnly = false, Destructive = true), Description(
    "Generates a level in the running editor, or continues a paused run to its end. Replaces the level the user sees, and moves the camera: " +
    "before a door that leads outside if there is one, or above the level while a height limit is set (set_view), at most 50 m from the origin. " +
    "Given values are written into the editor's forms; a paused run keeps its own, so they are refused then. A run takes " +
    "well under a second: to pause or stop one, use 'then', which the editor carries out itself ('followUp' in the answer " +
    "tells whether it came in time)." + AnswerNote)]
  public Task<string> Start(
    [Description(SeedNote)] string? seed = null,
    [Description(DifficultyNote)] int? difficulty = null,
    [Description(ManyThemesNote)] bool? manyThemes = null,
    [Description(GraphBuilderNote)] string? graphBuilder = null,
    [Description(CatalogNote)] string? catalog = null,
    [Description(RandomSeedNote)] bool? randomSeed = null,
    [Description("Command to give after the start: pause or stop.")] string? then = null,
    [Description("Delay of 'then' in milliseconds, 0 to 5000 (default 0: in the same frame).")] int? afterMs = null,
    [Description(WaitNote)] bool? wait = null,
    [Description(StartBuilderNote)] string? startBuilder = null,
    [Description(StartSizeNote)] string? startSize = null,
    [Description(StartThemeNote)] string? startTheme = null,
    [Description(StartSubthemeNote)] string? startSubtheme = null,
    [Description(StartZoneNote)] string? startZone = null,
    [Description(StartTagsNote)] string? startTags = null,
    [Description(StartGraphNote)] string? startGraph = null,
    [Description(OverrideActiveNote)] bool? overrideActive = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("generation/start", cancellationToken, ("seed", seed), ("difficulty", Text(difficulty)), ("manyThemes", Text(manyThemes)),
         ("graphBuilder", graphBuilder), ("catalog", catalog), ("randomSeed", Text(randomSeed)), ("then", then), ("afterMs", Text(afterMs)), ("wait", Text(wait)),
         ("startBuilder", startBuilder), ("startSize", startSize), ("startTheme", startTheme), ("startSubtheme", startSubtheme),
         ("startZone", startZone), ("startTags", startTags), ("startGraph", startGraph), ("overrideActive", Text(overrideActive)));

  /// <summary>Makes one step.</summary>
  /// <param name="seed">Seed text.</param>
  /// <param name="difficulty">Difficulty.</param>
  /// <param name="manyThemes">Many themes.</param>
  /// <param name="graphBuilder">Graph builder.</param>
  /// <param name="catalog">Theme catalog.</param>
  /// <param name="randomSeed">Whether the seed box is left blank.</param>
  /// <param name="wait">Whether to wait for the end of the step.</param>
  /// <param name="startBuilder">Start: map builder.</param>
  /// <param name="startSize">Start: size.</param>
  /// <param name="startTheme">Start: theme.</param>
  /// <param name="startSubtheme">Start: subtheme.</param>
  /// <param name="startZone">Start: zone.</param>
  /// <param name="startTags">Start: tags.</param>
  /// <param name="startGraph">Start: whether the graph decides.</param>
  /// <param name="overrideActive">Whether the configuration override is on.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_step", ReadOnly = false, Destructive = true), Description(
    "Makes one generation step in the running editor. The run is paused afterward, or finished after the last step. " +
    "Without a paused run it starts a new one, which replaces the level the user sees; only then may form values be given." + AnswerNote)]
  public Task<string> Step(
    [Description(SeedNote)] string? seed = null,
    [Description(DifficultyNote)] int? difficulty = null,
    [Description(ManyThemesNote)] bool? manyThemes = null,
    [Description(GraphBuilderNote)] string? graphBuilder = null,
    [Description(CatalogNote)] string? catalog = null,
    [Description(RandomSeedNote)] bool? randomSeed = null,
    [Description(WaitNote)] bool? wait = null,
    [Description(StartBuilderNote)] string? startBuilder = null,
    [Description(StartSizeNote)] string? startSize = null,
    [Description(StartThemeNote)] string? startTheme = null,
    [Description(StartSubthemeNote)] string? startSubtheme = null,
    [Description(StartZoneNote)] string? startZone = null,
    [Description(StartTagsNote)] string? startTags = null,
    [Description(StartGraphNote)] string? startGraph = null,
    [Description(OverrideActiveNote)] bool? overrideActive = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("generation/step", cancellationToken, ("seed", seed), ("difficulty", Text(difficulty)), ("manyThemes", Text(manyThemes)),
         ("graphBuilder", graphBuilder), ("catalog", catalog), ("randomSeed", Text(randomSeed)), ("wait", Text(wait)),
         ("startBuilder", startBuilder), ("startSize", startSize), ("startTheme", startTheme), ("startSubtheme", startSubtheme),
         ("startZone", startZone), ("startTags", startTags), ("startGraph", startGraph), ("overrideActive", Text(overrideActive)));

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
    _client.Post("generation/pause", cancellationToken, ("wait", Text(wait)));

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
    _client.Post("generation/stop", cancellationToken, ("wait", Text(wait)));

  /// <summary>Clears the map.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_clear", ReadOnly = false, Destructive = true), Description(
    "Clears the generated or imported map (also a paused run), so there is no level, as before the first run. The forms keep " +
    "their values." + AnswerNote)]
  public Task<string> Clear(CancellationToken cancellationToken = default) => _client.Post("generation/clear", cancellationToken);

  /// <summary>Generates a map with the next seed.</summary>
  /// <param name="wait">Whether to wait for the end.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_next", ReadOnly = false, Destructive = true), Description(
    "Generates a level in the running editor like the F5 key: with the seed in the form if it was not generated yet, otherwise with " +
    "the next one (7 after 6; 0 after a blank seed or one that is not a number), which the form then shows. Good for looking " +
    "through levels one by one. Replaces the level the user sees. Refused while a run is paused, and after a failed run, whose " +
    "seed stays in the form." + AnswerNote)]
  public Task<string> Next(
    [Description(WaitNote)] bool? wait = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("generation/next", cancellationToken, ("wait", Text(wait)));

  /// <summary>Switches the loop.</summary>
  /// <param name="on">Whether the loop runs.</param>
  /// <param name="seed">Seed text.</param>
  /// <param name="difficulty">Difficulty.</param>
  /// <param name="manyThemes">Many themes.</param>
  /// <param name="graphBuilder">Graph builder.</param>
  /// <param name="catalog">Theme catalog.</param>
  /// <param name="startBuilder">Start: map builder.</param>
  /// <param name="startSize">Start: size.</param>
  /// <param name="startTheme">Start: theme.</param>
  /// <param name="startSubtheme">Start: subtheme.</param>
  /// <param name="startZone">Start: zone.</param>
  /// <param name="startTags">Start: tags.</param>
  /// <param name="startGraph">Start: whether the graph decides.</param>
  /// <param name="overrideActive">Whether the configuration override is on.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "generation_loop", ReadOnly = false, Destructive = true), Description(
    "Switches the generation loop on or off. The loop generates one level after another with the next seed each time and ends " +
    "by itself at the first failure. It counts up from the seed in the form, or from 0 when that is blank or not a number. " +
    "While it runs every other command is refused, so switch it off when done. Switching on answers at once; form values may be " +
    "given only then." + AnswerNote)]
  public Task<string> Loop(
    [Description("true to start the loop, false to stop it.")] bool on,
    [Description(SeedNote)] string? seed = null,
    [Description(DifficultyNote)] int? difficulty = null,
    [Description(ManyThemesNote)] bool? manyThemes = null,
    [Description(GraphBuilderNote)] string? graphBuilder = null,
    [Description(CatalogNote)] string? catalog = null,
    [Description(StartBuilderNote)] string? startBuilder = null,
    [Description(StartSizeNote)] string? startSize = null,
    [Description(StartThemeNote)] string? startTheme = null,
    [Description(StartSubthemeNote)] string? startSubtheme = null,
    [Description(StartZoneNote)] string? startZone = null,
    [Description(StartTagsNote)] string? startTags = null,
    [Description(StartGraphNote)] string? startGraph = null,
    [Description(OverrideActiveNote)] bool? overrideActive = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("generation/loop", cancellationToken, ("on", Text(on)), ("seed", seed), ("difficulty", Text(difficulty)),
         ("manyThemes", Text(manyThemes)), ("graphBuilder", graphBuilder), ("catalog", catalog),
         ("startBuilder", startBuilder), ("startSize", startSize), ("startTheme", startTheme), ("startSubtheme", startSubtheme),
         ("startZone", startZone), ("startTags", startTags), ("startGraph", startGraph), ("overrideActive", Text(overrideActive)));

  /// <summary>Imports a map file.</summary>
  /// <param name="path">Map file.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "import_world", ReadOnly = false, Destructive = true), Description(
    "Shows a map file (.lilmap, for example one written by export_world) in the running editor instead of the current level. " +
    "The forms get the values it was generated with, if the file holds them, and its theme catalog, if the editor has it. A map that is not complete becomes a paused run if " +
    "it can be continued and has no validation errors; otherwise it is only shown. " +
    "As after an import by the user, the editor remembers the file and loads it at its next start (lastImported in map_files)." + AnswerNote)]
  public Task<string> ImportWorld(
    [Description("Absolute path of the file to read.")] string path,
    CancellationToken cancellationToken = default) =>
    _client.Post("import", cancellationToken, ("path", path));
}
