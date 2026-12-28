using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for the editor's generation forms.
/// </summary>
[McpServerToolType]
public sealed class FormsTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public FormsTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Tells what is in the forms.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "forms", ReadOnly = true), Description(
    "Values in the generation forms of the running editor, which the next new run uses: seed (randomSeed when the box is blank), " +
    "difficulty, manyThemes, catalog (the theme catalog), graphBuilder and what the map starts with (start...; 'auto' where the library decides; both count only while overrideActive), with the values to choose from, and whether the forms can be changed now " +
    "(canChange; not during a run, also a paused one). The values of the level on screen can differ: see run_inputs.")]
  public Task<string> Forms(CancellationToken cancellationToken = default) => _client.Get("forms", cancellationToken);

  /// <summary>Changes the forms.</summary>
  /// <param name="seed">Seed text.</param>
  /// <param name="difficulty">Difficulty.</param>
  /// <param name="manyThemes">Many themes.</param>
  /// <param name="graphBuilder">Graph builder.</param>
  /// <param name="catalog">Theme catalog.</param>
  /// <param name="randomSeed">Whether the seed box is left blank.</param>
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
  [McpServerTool(Name = "set_forms", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Changes the generation forms of the running editor without starting a run; the level stays as it is. To generate with " +
    "certain values right away, give them to generation_start instead. Give at least one value; what is omitted stays. Refused during " +
    "a run, also a paused one, and while the menu or a dialog is open, or a machinima plays. Picking a theme catalog whose files are wrong is possible, but then no level " +
    "is shown and none can be generated (catalogProblems in status). Answers with the same as forms.")]
  public Task<string> SetForms(
    [Description(GenerationTools.SeedNote)] string? seed = null,
    [Description(GenerationTools.DifficultyNote)] int? difficulty = null,
    [Description(GenerationTools.ManyThemesNote)] bool? manyThemes = null,
    [Description(GenerationTools.GraphBuilderNote)] string? graphBuilder = null,
    [Description(GenerationTools.CatalogNote)] string? catalog = null,
    [Description(GenerationTools.RandomSeedNote)] bool? randomSeed = null,
    [Description(GenerationTools.StartBuilderNote)] string? startBuilder = null,
    [Description(GenerationTools.StartSizeNote)] string? startSize = null,
    [Description(GenerationTools.StartThemeNote)] string? startTheme = null,
    [Description(GenerationTools.StartSubthemeNote)] string? startSubtheme = null,
    [Description(GenerationTools.StartZoneNote)] string? startZone = null,
    [Description(GenerationTools.StartTagsNote)] string? startTags = null,
    [Description(GenerationTools.StartGraphNote)] string? startGraph = null,
    [Description(GenerationTools.OverrideActiveNote)] bool? overrideActive = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("set-forms", cancellationToken, ("seed", seed), ("difficulty", Text(difficulty)), ("manyThemes", Text(manyThemes)),
                 ("graphBuilder", graphBuilder), ("catalog", catalog), ("randomSeed", Text(randomSeed)),
                 ("startBuilder", startBuilder), ("startSize", startSize), ("startTheme", startTheme), ("startSubtheme", startSubtheme),
                 ("startZone", startZone), ("startTags", startTags), ("startGraph", startGraph), ("overrideActive", Text(overrideActive)));
}
