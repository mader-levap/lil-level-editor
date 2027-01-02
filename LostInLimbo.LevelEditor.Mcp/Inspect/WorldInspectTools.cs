using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools that look at the generated world, its theme catalog, the status and the camera, and export the world to a file:
/// one tool per route, answering with the editor's JSON.
/// </summary>
/// <remarks>
/// Lists are paged (<c>offset</c>, <c>limit</c>; answers carry <c>total</c>). Geometry in answers: points are
/// <c>[x, y, z]</c>, boxes <c>{ min: [x, y, z], size: [x, y, z] }</c> in cells. A cell owns its −X, −Y and −Z faces.
/// </remarks>
[McpServerToolType]
public sealed class WorldInspectTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public WorldInspectTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Generation status.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "status", ReadOnly = true), Description(
    "Generation status of the running Lost in Limbo level editor: result (None/Running/Paused/Finished/...), seed, " +
    "completion, error, validation issue counts, whether a world exists, its run id and phase, and the file of an imported map (importedFrom; " +
    "gone once the map is continued). Also whether a generation loop runs (looping), whether everything is finished and drawn " +
    "(settled), and which generation commands are possible now (possibleCommands: start, step, next, pause, stop, clear, loopOn, loopOff); " +
    "an open menu or dialog, or a machinima, blocks them all the same. blockedBy is there only then and tells what is open, like ui_state: dialog_answer, " +
    "menu_close or machinima_stop lead out. After a start of the editor it may be a notice that the last map could not be loaded. catalogProblems is there only when the files of the theme catalog picked in " +
    "the forms are missing or wrong: it lists why. Until another one is picked (set_forms), or the files are corrected and the editor is " +
    "restarted, no level is shown and only paused runs can be generated further. " +
    "Start here.")]
  public Task<string> Status(CancellationToken cancellationToken) => _client.Get("status", cancellationToken);

  /// <summary>Main camera pose.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "camera", ReadOnly = true), Description(
    "Pose of the editor's main camera. Stride frame (Y up, -Z forward; what machinima waypoints use): position, " +
    "rotation quaternion, yaw/pitch/roll in degrees, forward. LevelGen frame (Z up; comparable with map cells, entities " +
    "and pieces): levelPosition, levelForward. Also a ready-to-paste JSON waypoint line for machinima files. Needs no generated world.")]
  public Task<string> Camera(CancellationToken cancellationToken) => _client.Get("camera", cancellationToken);

  /// <summary>World overview.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "summary", ReadOnly = true), Description(
    "Overview of the generated world (LilWorld): phase, steps, revisions, degeneration and wear (0 new to 1) of areas that neither set nor inherit one, " +
    "object counts by list, live spaces with bounds.")]
  public Task<string> Summary(CancellationToken cancellationToken) => _client.Get("summary", cancellationToken);

  /// <summary>Validation issues.</summary>
  /// <param name="severity">Severity filter.</param>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "issues", ReadOnly = true), Description(
    "Validation issues of the last run or the imported map (paged), each with code, message and subjects (graph ids, map ids, " +
    "cell boxes, face rects, or the key of a catalog entry, which catalog_entry takes as it is). The catalog is checked only when a map is imported.")]
  public Task<string> Issues(
    [Description("Only 'error' or 'warning'; omit for both.")] string? severity = null,
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("issues", cancellationToken, ("severity", severity), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Run inputs.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "run_inputs", ReadOnly = true), Description(
    "Properties (PropMain) and generated configuration (CnfLevelGeneration) of the current or last run, in the " +
    "canonical LevelGen JSON format, plus the seed text. For a map imported from a file: those it was generated from, if the file holds them.")]
  public Task<string> RunInputs(CancellationToken cancellationToken) => _client.Get("run-inputs", cancellationToken);

  /// <summary>Graph nodes.</summary>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_nodes", ReadOnly = true), Description(
    "Nodes of the abstract level graph, short form (paged): id, build order, relative size, max edges, degree, secret, group, POI count.")]
  public Task<string> GraphNodes(
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("graph/nodes", cancellationToken, ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>One graph node.</summary>
  /// <param name="id">Node id.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_node", ReadOnly = true), Description(
    "One graph node in full (POIs, reach, style) with the edges that touch it and the ids of the map areas that realize it.")]
  public Task<string> GraphNode(
    [Description("Node id (GUID).")] string id,
    CancellationToken cancellationToken = default) =>
    _client.Get("graph/node", cancellationToken, ("id", id));

  /// <summary>Graph edges.</summary>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_edges", ReadOnly = true), Description(
    "Edges of the level graph (paged): id, from, to, direction, chokepoint, secret, conditions.")]
  public Task<string> GraphEdges(
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("graph/edges", cancellationToken, ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>One graph edge.</summary>
  /// <param name="id">Edge id.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_edge", ReadOnly = true), Description(
    "One graph edge with the ids of the map passages that realize it.")]
  public Task<string> GraphEdge(
    [Description("Edge id (GUID).")] string id,
    CancellationToken cancellationToken = default) =>
    _client.Get("graph/edge", cancellationToken, ("id", id));

  /// <summary>Map objects of one kind.</summary>
  /// <param name="kind">Object kind.</param>
  /// <param name="space">Space filter.</param>
  /// <param name="includeRemoved">Whether removed objects are listed.</param>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_objects", ReadOnly = true), Description(
    "Objects of one map list (paged). Areas come with theme/subtheme/zone/builder/tag strings resolved and the degeneration and wear that count " +
    "for them (effectiveDegeneration, effectiveWear; the area's own only when it sets one), and with poiIds (ids of the graph node's points of interest it realizes) and " +
    "facades (outer walls that are designed as one), openings with the keys of their asset and dressings (no assetName: " +
    "the theme's default; passableFrom None: a door that never opens; frame: how far its frame reaches past the clear area; " +
    "dressingFrontDepth and dressingBackDepth: how far its dressings stand off the wall, meters), entities with the key of their type (also that of their asset, except for reservations), pieces with their asset key, the keys of their materials 0 to 2 " +
    "(materialNames), the colors they got from color sets of the catalog (colors, by material slot; left out without any) and the pictures, such as labels, from texture sets (textures, likewise; index counts from 0), and the sides others cover (hiddenSides, along the piece's own axes), table entries with their key; entity types with box (as drawn, relative to the pivot) and " +
    "mapCollisions (what counts when things are placed; clear: space kept free; empty: the box). Look up keys of " +
    "assets, entity types and materials with catalog_entry. Removed objects (tombstones) are skipped unless asked.")]
  public Task<string> MapObjects(
    [Description("spaces, areas, openings, features, passages, portals, entities, objectLinks, pieces, strings, boundaryTypes, " +
                 "finishes or entityTypes.")] string kind,
    [Description("Only objects in this space. Possible only with areas, openings, features, entities and pieces.")] int? space = null,
    [Description("Also list removed objects.")] bool? includeRemoved = null,
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("map/objects", cancellationToken, ("kind", kind), ("space", Text(space)), ("includeRemoved", Text(includeRemoved)),
        ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>One map object.</summary>
  /// <param name="kind">Object kind.</param>
  /// <param name="id">Object id.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_object", ReadOnly = true), Description(
    "One map object by id, removed ones included. Ids: object id for map objects, table index for tables and strings, list index + 1 for pieces.")]
  public Task<string> MapObject(
    [Description("Same kinds as map_objects.")] string kind,
    [Description("Object id.")] int id,
    CancellationToken cancellationToken = default) =>
    _client.Get("map/object", cancellationToken, ("kind", kind), ("id", Text(id)));

  /// <summary>Cells of a box.</summary>
  /// <param name="space">Space id.</param>
  /// <param name="box">Box.</param>
  /// <param name="includeEmpty">Whether empty cells are returned.</param>
  /// <param name="faces">Whether faces are returned.</param>
  /// <param name="offset">First matching cell.</param>
  /// <param name="limit">Most cells returned.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_cells", ReadOnly = true), Description(
    "Cells of a box in one space: fill, shape, material, feature and owning area per cell, in z, y, x order. " +
    "Empty cells (none of these set and, with 'faces', no face of their own) are skipped unless asked. The box may hold at most " +
    "262144 cells and must lie within -8192 to 8192 on every axis. 'matching' counts all cells found; 'truncated' tells that more follow: " +
    "ask again with a higher offset.")]
  public Task<string> MapCells(
    [Description("Space id (see summary).")] int space,
    [Description("Box as 'x,y,z,sizeX,sizeY,sizeZ' in cells.")] string box,
    [Description("Also return empty cells.")] bool? includeEmpty = null,
    [Description("Also return each cell's own non-empty -X, -Y, -Z faces (boundary type, finishes, opening; dominant: the side whose theme " +
                 "decides the look, only when set).")] bool? faces = null,
    [Description("Matching cells to skip (default 0).")] int? offset = null,
    [Description("Most cells returned (default 500, max 5000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("map/cells", cancellationToken, ("space", Text(space)), ("box", box), ("includeEmpty", Text(includeEmpty)),
        ("faces", Text(faces)), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>One cell.</summary>
  /// <param name="space">Space id.</param>
  /// <param name="cell">Cell coordinates.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_cell", ReadOnly = true), Description(
    "One cell with those of its six faces that are not empty (see 'faces' of map_cells), its owning area as in map_objects, its feature, " +
    "and 'skyLight': how much of the sky's light reaches it, 0 to 1 (1 under the open sky; nothing blocks it but walls, floors and the frames of " +
    "openings, and doors let a tenth through). It is missing when the level is too large or broken.")]
  public Task<string> MapCell(
    [Description("Space id.")] int space,
    [Description("Cell as 'x,y,z'.")] string cell,
    CancellationToken cancellationToken = default) =>
    _client.Get("map/cell", cancellationToken, ("space", Text(space)), ("cell", cell));

  /// <summary>Chunks of a space.</summary>
  /// <param name="space">Space id.</param>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_chunks", ReadOnly = true), Description(
    "Chunks of a space (paged, in key order) with their cell box and the revision of their last change.")]
  public Task<string> MapChunks(
    [Description("Space id.")] int space,
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("map/chunks", cancellationToken, ("space", Text(space)), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Entries of the theme catalog.</summary>
  /// <param name="kind">Kind of entries.</param>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "catalog_entries", ReadOnly = true), Description(
    "Entries of the theme catalog the world was generated with and is drawn by (paged, in key order), short form: key (a path, as " +
    "catalog_entry takes it), kind of an asset or boundary type, tags, name of a theme. An imported map brings its own catalog; a world made by hand may have none.")]
  public Task<string> CatalogEntries(
    [Description("assets, materials, boundaryTypes, colorSets, textureSets, wearSets or themes.")] string kind,
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("catalog/entries", cancellationToken, ("kind", kind), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>One entry of the theme catalog.</summary>
  /// <param name="key">Path of the entry.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "catalog_entry", ReadOnly = true), Description(
    "One entry of the world's theme catalog in full, in the canonical LevelGen JSON format; empty lists and unset fields are left out. " +
    "Assets and materials may have a description of how they look, for whoever makes them. " +
    "A material whose color (in its params) doesn't start with # names a color set: each room, or each thing, gets one of its colors, drawn by weight. " +
    "textureSet (in its params) names a texture set in the same way: pictures in one image, such as labels, with their places in pixels. " +
    "wear names a wear set, which says how the material looks when it is worn: what is lost, what settles on it, how it ages.")]
  public Task<string> CatalogEntry(
    [Description("Path of the entry: 'assets/<key>', 'materials/<key>', 'boundaryTypes/<key>', 'colorSets/<key>', 'textureSets/<key>', 'wearSets/<key>', 'degeneration', '<theme>', 'description' (style of all assets and materials), or a part of one " +
                 "such as '<theme>/zones/<key>', '<theme>/subthemes/<key>', '<theme>/knobs/<knob>/<value>' or '<theme>/assets/0' (first include). " +
                 "The key of an issue's subject is such a path. Upper and lower case make no difference in keys.")] string key,
    CancellationToken cancellationToken = default) =>
    _client.Get("catalog/entry", cancellationToken, ("key", key));

  /// <summary>Exports the world.</summary>
  /// <param name="path">Target file.</param>
  /// <param name="overwrite">Whether to replace an existing file.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "export_world", ReadOnly = false, Destructive = true), Description(
    "Writes the whole world as a map file (.lilmap, binary LevelGenWorldSerializer format), like the editor's Maps panel. The " +
    "extension is added to a name without it; the answer holds the final path. Fails when the file exists, unless 'overwrite' " +
    "is true. The user sees the export in the editor's status log. Works at any time, also while the menu or a dialog is open, or a machinima plays.")]
  public Task<string> ExportWorld(
    [Description("Absolute path of the file to write.")] string path,
    [Description("Replace the file when it exists (default false).")] bool? overwrite = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("export", cancellationToken, ("path", path), ("overwrite", Text(overwrite)));
}
