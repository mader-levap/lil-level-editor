using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools over the editor's world inspection endpoint: one tool per route, answering with the editor's JSON.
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
    "gone once the map is continued). Start here.")]
  public Task<string> Status(CancellationToken cancellationToken) => Get("status", cancellationToken);

  /// <summary>Main camera pose.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "camera", ReadOnly = true), Description(
    "Pose of the editor's main camera. Stride frame (Y up, -Z forward; what machinima waypoints use): position, " +
    "rotation quaternion, yaw/pitch/roll in degrees, forward. LevelGen frame (Z up; comparable with map cells, entities " +
    "and pieces): levelPosition, levelForward. Also a ready-to-paste JSON waypoint line for machinima files. Needs no generated world.")]
  public Task<string> Camera(CancellationToken cancellationToken) => Get("camera", cancellationToken);

  /// <summary>World overview.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "summary", ReadOnly = true), Description(
    "Overview of the generated world (LilWorld): phase, steps, revisions, object counts by list, live spaces with bounds.")]
  public Task<string> Summary(CancellationToken cancellationToken) => Get("summary", cancellationToken);

  /// <summary>Validation issues.</summary>
  /// <param name="severity">Severity filter.</param>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "issues", ReadOnly = true), Description(
    "Validation issues of the last run (paged), each with code, message and subjects (graph ids, map ids, cell boxes, face rects).")]
  public Task<string> Issues(
    [Description("Only 'error' or 'warning'; omit for both.")] string? severity = null,
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    Get("issues", cancellationToken, ("severity", severity), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Run inputs.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "run_inputs", ReadOnly = true), Description(
    "Properties (PropMain) and generated configuration (CnfLevelGeneration) of the current or last run, in the " +
    "canonical LevelGen JSON format, plus the seed text. For a map imported from a file: those it was generated from, if the file holds them.")]
  public Task<string> RunInputs(CancellationToken cancellationToken) => Get("run-inputs", cancellationToken);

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
    Get("graph/nodes", cancellationToken, ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>One graph node.</summary>
  /// <param name="id">Node id.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_node", ReadOnly = true), Description(
    "One graph node in full (POIs, reach, style) with the edges that touch it and the ids of the map areas that realize it.")]
  public Task<string> GraphNode(
    [Description("Node id (GUID).")] string id,
    CancellationToken cancellationToken = default) =>
    Get("graph/node", cancellationToken, ("id", id));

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
    Get("graph/edges", cancellationToken, ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>One graph edge.</summary>
  /// <param name="id">Edge id.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_edge", ReadOnly = true), Description(
    "One graph edge with the ids of the map passages that realize it.")]
  public Task<string> GraphEdge(
    [Description("Edge id (GUID).")] string id,
    CancellationToken cancellationToken = default) =>
    Get("graph/edge", cancellationToken, ("id", id));

  /// <summary>Map objects of one kind.</summary>
  /// <param name="kind">Object kind.</param>
  /// <param name="space">Space filter.</param>
  /// <param name="includeRemoved">Whether removed objects are listed.</param>
  /// <param name="offset">First item.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_objects", ReadOnly = true), Description(
    "Objects of one map list (paged). Areas come with theme/zone/builder/tag strings resolved, pieces with their asset " +
    "key and the sides others cover (hiddenSides, along the piece's own axes), table entries with their key. Removed objects (tombstones) are skipped unless asked.")]
  public Task<string> MapObjects(
    [Description("spaces, areas, openings, features, passages, portals, entities, objectLinks, pieces, strings, boundaryTypes, finishes or entityTypes.")] string kind,
    [Description("Only objects in this space (kinds with a space: areas, openings, features, entities, pieces).")] int? space = null,
    [Description("Also list removed objects.")] bool? includeRemoved = null,
    [Description("First item (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    Get("map/objects", cancellationToken, ("kind", kind), ("space", Text(space)), ("includeRemoved", Text(includeRemoved)),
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
    Get("map/object", cancellationToken, ("kind", kind), ("id", Text(id)));

  /// <summary>Cells of a box.</summary>
  /// <param name="space">Space id.</param>
  /// <param name="box">Box.</param>
  /// <param name="includeEmpty">Whether empty cells are returned.</param>
  /// <param name="faces">Whether faces are returned.</param>
  /// <param name="limit">Most cells returned.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_cells", ReadOnly = true), Description(
    "Cells of a box in one space: fill, shape, material, feature and owning area per cell, in z, y, x order. " +
    "Empty cells (no fill, no owner) are skipped unless asked. At most 262144 cells are scanned per call; " +
    "the box must lie within -8192 to 8192 on every axis.")]
  public Task<string> MapCells(
    [Description("Space id (see summary).")] int space,
    [Description("Box as 'x,y,z,sizeX,sizeY,sizeZ' in cells.")] string box,
    [Description("Also return empty cells.")] bool? includeEmpty = null,
    [Description("Also return each cell's own non-empty -X, -Y, -Z faces (boundary type, finishes, opening).")] bool? faces = null,
    [Description("Most cells returned (default 500, max 5000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    Get("map/cells", cancellationToken, ("space", Text(space)), ("box", box), ("includeEmpty", Text(includeEmpty)),
        ("faces", Text(faces)), ("limit", Text(limit)));

  /// <summary>One cell.</summary>
  /// <param name="space">Space id.</param>
  /// <param name="cell">Cell coordinates.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_cell", ReadOnly = true), Description(
    "One cell with all six non-empty faces around it, its owning area (strings resolved) and its feature.")]
  public Task<string> MapCell(
    [Description("Space id.")] int space,
    [Description("Cell as 'x,y,z'.")] string cell,
    CancellationToken cancellationToken = default) =>
    Get("map/cell", cancellationToken, ("space", Text(space)), ("cell", cell));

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
    Get("map/chunks", cancellationToken, ("space", Text(space)), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Exports the world.</summary>
  /// <param name="path">Target file.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "export_world", Destructive = true), Description(
    "Writes the whole world as a binary LevelGen world file (LevelGenWorldSerializer), for offline analysis. Overwrites the file.")]
  public Task<string> ExportWorld(
    [Description("Absolute path of the file to write.")] string path,
    CancellationToken cancellationToken = default) =>
    _client.PostAsync("export", [new KeyValuePair<string, string?>("path", path)], cancellationToken);

  #region Helpers

  /// <summary>
  /// Asks the editor.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <param name="parameters">Parameters as name, value pairs; null values are left out.</param>
  /// <returns>JSON answer.</returns>
  private Task<string> Get(string route, CancellationToken cancellationToken, params (string Name, string? Value)[] parameters)
  {
    var pairs = new List<KeyValuePair<string, string?>>(parameters.Length);
    foreach ((string name, string? value) in parameters) pairs.Add(new KeyValuePair<string, string?>(name, value));
    return _client.GetAsync(route, pairs, cancellationToken);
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
