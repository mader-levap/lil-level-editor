using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Answers inspection requests about the generated world: status, camera, issues, run inputs, graph, map objects, cells,
/// chunks and theme catalog (<see cref="CatalogInspector"/>). Engine- and transport-free (see <see cref="WorldInspectServer"/> for the HTTP shell).
/// Requests that operate the editor are carried out by <see cref="InspectActions"/>.
/// </summary>
/// <remarks>
/// Worlds are large, so nothing dumps a whole world: lists are paged (<c>offset</c>, <c>limit</c>) and cells are read
/// by box. The snapshot's world is shared and read-only; the inspector only reads it, so it may run on any thread.
/// </remarks>
public sealed class WorldInspector
{
  /// <summary>Items per page when <c>limit</c> is not given.</summary>
  public const int DefaultPageSize = 100;

  /// <summary>Most items per page.</summary>
  public const int MaxPageSize = 1000;

  /// <summary>Cells returned by a box query when <c>limit</c> is not given.</summary>
  public const int DefaultCellLimit = 500;

  /// <summary>Most cells returned by a box query.</summary>
  public const int MaxCellLimit = 5000;

  /// <summary>Largest box a cell query scans (64 × 64 × 64 cells).</summary>
  public const long MaxCellsScanned = 64 * 64 * 64;

  /// <summary>Message of requests that need a world when there is none.</summary>
  private const string NoWorldMessage = "No generated world. Generate a level first (or Step once).";

  /// <summary>Kinds accepted by <c>map/objects</c> and <c>map/object</c>. Declared before <see cref="Routes"/>, which uses it.</summary>
  private static readonly string[] MapKinds =
  [
    "spaces", "areas", "openings", "features", "passages", "portals", "entities", "objectLinks", "pieces", "strings",
    "boundaryTypes", "finishes", "entityTypes",
  ];

  /// <summary>Those of <see cref="MapKinds"/> whose objects lie in one space.</summary>
  private static readonly string[] KindsWithSpace = ["areas", "openings", "features", "entities", "pieces"];

  /// <summary>Routes answered here. Declared before <see cref="Routes"/>, which uses it.</summary>
  private static readonly InspectRoute[] OwnRoutes =
  [
    InspectRoute.Read("help", "This list."),
    InspectRoute.Read("status", "Generation status: result, seed, completion, error, issue counts, run id, file an imported map came from, loop, " +
                  "whether everything has settled, commands possible now."),
    InspectRoute.Read("camera", "Main camera pose: Stride frame (machinima waypoints) and LevelGen frame (map data), plus a waypoint line."),
    InspectRoute.Read("summary", "World overview: phase, steps, revisions, degeneration, wear, object counts, spaces."),
    InspectRoute.Read("issues", "Validation issues of the run (paged). 'severity' is error or warning.", "severity", "offset", "limit"),
    InspectRoute.Read("run-inputs", "Properties and generated configuration of the run, in the canonical LevelGen JSON format (an imported " +
                                    "map brings its own, if its file holds them)."),
    InspectRoute.Read("graph/nodes", "Graph nodes, short form (paged).", "offset", "limit"),
    InspectRoute.Read("graph/node", "One graph node with its edges and the map areas that realize it. 'id' is a GUID.", "id"),
    InspectRoute.Read("graph/edges", "Graph edges (paged).", "offset", "limit"),
    InspectRoute.Read("graph/edge", "One graph edge with the map passages that realize it. 'id' is a GUID.", "id"),
    InspectRoute.Read("map/objects", $"Map objects of one kind (paged; removed ones skipped unless asked). Kinds: {string.Join(", ", MapKinds)}. " +
                                     $"'space' only with {string.Join(", ", KindsWithSpace)}.",
                      "kind", "space", "includeRemoved", "offset", "limit"),
    InspectRoute.Read("map/object", "One map object by id (table index for tables and strings, list index + 1 for pieces).", "kind", "id"),
    InspectRoute.Read("map/cells", $"Cells of a 'box' x,y,z,sizeX,sizeY,sizeZ (non-empty unless asked; at most {MaxCellsScanned} cells scanned). " +
                                   "'offset' skips cells that match.",
                      "space", "box", "includeEmpty", "faces", "offset", "limit"),
    InspectRoute.Read("map/cell", "One 'cell' x,y,z with its six faces, owning area, feature and share of the sky's light.", "space", "cell"),
    InspectRoute.Read("map/chunks", "Chunks of a space with their revisions (paged).", "space", "offset", "limit"),
    InspectRoute.Read("catalog/entries", "Entries of one kind in the world's theme catalog, short form (paged). " +
                                         $"Kinds: {string.Join(", ", CatalogInspector.Kinds)}.", "kind", "offset", "limit"),
    InspectRoute.Read("catalog/entry", "One entry of the world's theme catalog, or a part of one. 'key' is its path, as catalog/entries and " +
                                       "the subjects of issues give it (assets/<key>, <theme>/zones/<key>, degeneration, ...).", "key"),
  ];

  /// <summary>Routes of the endpoint, for the help answer; those of the areas included (see <see cref="InspectActions"/>).</summary>
  public static IReadOnlyList<DatInspectRoute> Routes { get; } =
  [
    .. OwnRoutes.Select(route => route.ToHelp()),
    .. InspectActions.Routes.Select(route => route.ToHelp()),
  ];

  /// <summary>
  /// HTTP method a route needs.
  /// </summary>
  /// <param name="route">Route, normalized (see <see cref="InspectRequest.Route"/>).</param>
  /// <returns>Method; the reading one for an unknown route, so that it gets as far as the "unknown route" answer.</returns>
  public static string MethodOf(string route) =>
    Routes.FirstOrDefault(known => known.Route == route)?.Method ?? InspectRequestGuard.ReadMethod;

  /// <summary>
  /// Answers a request.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="snapshot">Generation state to answer from.</param>
  /// <returns>Answer; an error answer for unknown routes, bad parameters, missing objects or a missing world.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectResponse Handle(InspectRequest request, InspectSnapshot snapshot)
  {
    ArgumentNullException.ThrowIfNull(request);
    ArgumentNullException.ThrowIfNull(snapshot);

    try
    {
      OwnRoutes.FirstOrDefault(route => route.Name == request.Route)?.CheckParameters(request);
      object result = request.Route switch
      {
        "" or "help" => Routes,
        "status" => Status(snapshot),
        "camera" => Camera(snapshot),
        "summary" => Summary(RequireWorld(snapshot)),
        "issues" => Issues(request, snapshot.Status),
        "run-inputs" => RunInputs(snapshot),
        "graph/nodes" => GraphNodes(request, RequireWorld(snapshot).Graph),
        "graph/node" => GraphNode(request, RequireWorld(snapshot)),
        "graph/edges" => Page(request, RequireWorld(snapshot).Graph.Edges, edge => edge),
        "graph/edge" => GraphEdge(request, RequireWorld(snapshot)),
        "map/objects" => MapObjects(request, RequireWorld(snapshot)),
        "map/object" => MapObject(request, RequireWorld(snapshot)),
        "map/cells" => Cells(request, RequireWorld(snapshot).Map),
        "map/cell" => Cell(request, RequireWorld(snapshot).Map),
        "map/chunks" => Chunks(request, RequireWorld(snapshot).Map),
        "catalog/entries" => CatalogInspector.Entries(request, RequireWorld(snapshot)),
        "catalog/entry" => CatalogInspector.Entry(request, RequireWorld(snapshot)),
        _ => throw new InspectException($"Unknown route '{request.Route}'. See 'help'.", InspectResponse.NotFound),
      };
      return InspectResponse.Success(result);
    }
    catch (InspectException exception)
    {
      return InspectResponse.Error(exception.StatusCode, exception.Message);
    }
  }

  #region Status

  /// <summary>
  /// Builds the status answer.
  /// </summary>
  /// <param name="snapshot">Snapshot.</param>
  /// <returns>Status.</returns>
  internal static DatInspectStatus Status(InspectSnapshot snapshot)
  {
    GenerationStatus status = snapshot.Status;
    int errors = status.ValidationIssues.Count(issue => issue.IsError);
    return new DatInspectStatus(
      status.Result.ToString(),
      status.Seed,
      snapshot.RunInputs?.Props?.TextSeed,
      status.Completion,
      status.Elapsed.TotalMilliseconds,
      status.Error?.ToString(),
      errors,
      status.ValidationIssues.Count - errors,
      snapshot.CommandVersion,
      snapshot.World != null,
      snapshot.World?.RunId,
      snapshot.World?.Phase.ToString(),
      snapshot.ImportedFrom,
      snapshot.Control?.IsLooping,
      snapshot.Control?.IsSettled,
      snapshot.Control?.PossibleCommands.Select(command => JsonNamingPolicy.CamelCase.ConvertName(command.ToString())).ToArray(),
      snapshot.CatalogProblems is { Count: > 0 } problems ? problems : null,
      snapshot.Ui is { } ui && ui.BlocksChanges() ? ui : null);
  }

  /// <summary>
  /// Builds the camera answer. Needs no world.
  /// </summary>
  /// <param name="snapshot">Snapshot.</param>
  /// <returns>Camera pose in both frames.</returns>
  /// <exception cref="InspectException">There is no main camera.</exception>
  internal static DatInspectCamera Camera(InspectSnapshot snapshot)
  {
    InspectCamera camera = RequireCamera(snapshot);
    Quaternion rotation = Quaternion.Normalize(camera.Rotation);
    Vector3 angles = rotation.YawPitchRoll;
    // Stride cameras look along their local −Z.
    Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
    return new DatInspectCamera(
      camera.Position,
      rotation,
      new Vector3(MathUtil.RadiansToDegrees(angles.X), MathUtil.RadiansToDegrees(angles.Y), MathUtil.RadiansToDegrees(angles.Z)),
      forward,
      LevelCoordinates.ToLevelPosition(camera.Position),
      LevelCoordinates.ToLevelPosition(forward),
      MchWaypointJsonFormatter.Format(camera.Position, rotation));
  }

  /// <summary>
  /// Builds the world overview.
  /// </summary>
  /// <param name="world">World.</param>
  /// <returns>Overview.</returns>
  private static DatInspectSummary Summary(LilWorld world)
  {
    LilMap map = world.Map;
    var counts = new Dictionary<string, int>
    {
      ["graphNodes"] = world.Graph.Nodes.Count,
      ["graphEdges"] = world.Graph.Edges.Count,
      ["spaces"] = LiveCount(map.Spaces),
      ["areas"] = LiveCount(map.Areas),
      ["openings"] = LiveCount(map.Openings),
      ["features"] = LiveCount(map.Features),
      ["passages"] = LiveCount(map.Passages),
      ["portals"] = LiveCount(map.Portals),
      ["entities"] = LiveCount(map.Entities),
      ["objectLinks"] = LiveCount(map.ObjectLinks),
      ["pieces"] = map.Pieces.Count,
      ["strings"] = map.Strings.Count,
      ["boundaryTypes"] = map.BoundaryTypes.Count,
      ["finishes"] = map.Finishes.Count,
      ["entityTypes"] = map.EntityTypes.Count,
    };
    List<DatInspectSpace> spaces = map.Spaces.Where(space => !space.Removed).Select(SpaceDto).ToList();
    return new DatInspectSummary(world.Phase.ToString(), world.Stats.Steps, world.RunId, map.Revision,
                                 map.RealizedRevision, map.Degeneration, map.Wear, counts, spaces);
  }

  /// <summary>
  /// Lists validation issues.
  /// </summary>
  /// <param name="request">Request (<c>severity</c>, paging).</param>
  /// <param name="status">Status.</param>
  /// <returns>Page of issues.</returns>
  /// <exception cref="InspectException">Unknown severity.</exception>
  private static DatInspectPage Issues(InspectRequest request, GenerationStatus status)
  {
    string? severity = request.Text("severity")?.ToLowerInvariant();
    Func<LilIssue, bool> filter = severity switch
    {
      null => _ => true,
      "error" => issue => issue.IsError,
      "warning" => issue => !issue.IsError,
      _ => throw new InspectException($"Parameter 'severity' must be 'error' or 'warning', got '{severity}'."),
    };

    var issues = new List<DatInspectIssue>();
    for (int index = 0; index < status.ValidationIssues.Count; index++)
    {
      LilIssue issue = status.ValidationIssues[index];
      if (filter(issue)) issues.Add(IssueDto(index, issue));
    }
    return Page(request, issues, issue => issue);
  }

  /// <summary>
  /// Builds the run inputs answer.
  /// </summary>
  /// <param name="snapshot">Snapshot.</param>
  /// <returns>Run inputs.</returns>
  /// <exception cref="InspectException">
  /// No run was started, the generation was cleared, or the imported map file holds no configuration.
  /// </exception>
  private static DatInspectRunInputs RunInputs(InspectSnapshot snapshot)
  {
    if (snapshot.RunInputs is not { } inputs)
      throw new InspectException("No run inputs: no run was started, the generation was cleared, or the imported map file holds no configuration.", InspectResponse.Conflict);

    var errors = new List<string>();
    JsonNode? props = inputs.Props is { } known ? ToJsonNode(() => LevelGenSerializer.SerializeProperties(known), "props", errors) : null;
    JsonNode? config = ToJsonNode(() => LevelGenSerializer.SerializeConfig(inputs.Config), "config", errors);
    return new DatInspectRunInputs(inputs.Props?.TextSeed, props, config, errors.Count == 0 ? null : string.Join(" ", errors));
  }

  /// <summary>
  /// Writes a LevelGen data object with its canonical serializer and parses it back as a JSON tree.
  /// </summary>
  /// <param name="serialize">Serializer call; it validates and may throw <see cref="ArgumentException"/>.</param>
  /// <param name="name">Name for the error message.</param>
  /// <param name="errors">Receives the error message when writing fails.</param>
  /// <returns>JSON tree, or null when writing failed.</returns>
  private static JsonNode? ToJsonNode(Func<string> serialize, string name, List<string> errors)
  {
    try
    {
      return JsonNode.Parse(serialize());
    }
    catch (Exception exception) when (exception is ArgumentException or JsonException)
    {
      // Invalid data is reported to the caller, which is what an inspection is for.
      errors.Add($"Could not write {name}: {exception.Message}");
      return null;
    }
  }

  #endregion

  #region Graph

  /// <summary>
  /// Lists graph nodes in short form.
  /// </summary>
  /// <param name="request">Request (paging).</param>
  /// <param name="graph">Graph.</param>
  /// <returns>Page of nodes.</returns>
  private static DatInspectPage GraphNodes(InspectRequest request, LilGraph graph)
  {
    var degrees = new Dictionary<Guid, int>();
    foreach (LilEdge edge in graph.Edges)
    {
      degrees[edge.From] = degrees.GetValueOrDefault(edge.From) + 1;
      if (edge.To != edge.From) degrees[edge.To] = degrees.GetValueOrDefault(edge.To) + 1;
    }

    return Page(request, graph.Nodes, node => new DatInspectNodeSummary(
      node.Id, node.BuildOrder, node.RelSize, node.MaxEdges, degrees.GetValueOrDefault(node.Id), node.Secret,
      node.Style.Group, node.Pois.Count));
  }

  /// <summary>
  /// Describes one graph node.
  /// </summary>
  /// <param name="request">Request (<c>id</c>).</param>
  /// <param name="world">World.</param>
  /// <returns>Node with its edges and areas.</returns>
  /// <exception cref="InspectException">Bad id, or no such node.</exception>
  private static DatInspectNodeDetail GraphNode(InspectRequest request, LilWorld world)
  {
    Guid id = request.RequiredGuid("id");
    LilNode node = world.Graph.Nodes.FirstOrDefault(candidate => candidate.Id == id)
      ?? throw new InspectException($"No graph node {id}.", InspectResponse.NotFound);
    List<LilEdge> edges = world.Graph.Edges.Where(edge => edge.From == id || edge.To == id).ToList();
    List<int> areaIds = world.Map.Areas.Where(area => !area.Removed && area.GraphNodeIds.Contains(id))
      .Select(area => area.Id).ToList();
    return new DatInspectNodeDetail(node, edges, areaIds);
  }

  /// <summary>
  /// Describes one graph edge.
  /// </summary>
  /// <param name="request">Request (<c>id</c>).</param>
  /// <param name="world">World.</param>
  /// <returns>Edge with its passages.</returns>
  /// <exception cref="InspectException">Bad id, or no such edge.</exception>
  private static DatInspectEdgeDetail GraphEdge(InspectRequest request, LilWorld world)
  {
    Guid id = request.RequiredGuid("id");
    LilEdge edge = world.Graph.Edges.FirstOrDefault(candidate => candidate.Id == id)
      ?? throw new InspectException($"No graph edge {id}.", InspectResponse.NotFound);
    List<int> passageIds = world.Map.Passages.Where(passage => !passage.Removed && passage.GraphEdgeId == id)
      .Select(passage => passage.Id).ToList();
    return new DatInspectEdgeDetail(edge, passageIds);
  }

  #endregion

  #region Map objects

  /// <summary>
  /// One object of a map list, prepared for listing and filtering.
  /// </summary>
  /// <param name="Id">Id (object id, table index or list index + 1, depending on the kind).</param>
  /// <param name="Removed">Whether it is a tombstone.</param>
  /// <param name="SpaceId">Space it lies in; null when the kind has none.</param>
  /// <param name="Value">Value to write.</param>
  private readonly record struct MapItem(int Id, bool Removed, int? SpaceId, object Value);

  /// <summary>
  /// Lists map objects of one kind.
  /// </summary>
  /// <param name="request">Request (<c>kind</c>, <c>space</c>, <c>includeRemoved</c>, paging).</param>
  /// <param name="world">World.</param>
  /// <returns>Page of objects.</returns>
  /// <exception cref="InspectException">Bad parameter, no such space, or a kind whose objects lie in none.</exception>
  private static DatInspectPage MapObjects(InspectRequest request, LilWorld world)
  {
    LilMap map = world.Map;
    IReadOnlyList<MapItem> items = MapItems(request, world);
    bool includeRemoved = request.Bool("includeRemoved", false);
    int? spaceId = null;
    if (request.Text("space") != null)
    {
      // An empty list would look as if there were no such objects.
      string kind = NormalizeKind(request.Text("kind")!); // MapItems checked that it is given
      if (!KindsWithSpace.Contains(kind))
        throw new InspectException($"Parameter 'space' is possible only with {string.Join(", ", KindsWithSpace)}, not with '{request.Text("kind")}'.");
      spaceId = RequireSpace(request, map).Id;
    }
    List<MapItem> matching = items
      .Where(item => (includeRemoved || !item.Removed) && (spaceId == null || item.SpaceId == spaceId))
      .ToList();
    return Page(request, matching, item => item.Value);
  }

  /// <summary>
  /// Finds one map object by id.
  /// </summary>
  /// <param name="request">Request (<c>kind</c>, <c>id</c>).</param>
  /// <param name="world">World.</param>
  /// <returns>Object (removed ones included).</returns>
  /// <exception cref="InspectException">Bad parameter, or no such object.</exception>
  private static object MapObject(InspectRequest request, LilWorld world)
  {
    IReadOnlyList<MapItem> items = MapItems(request, world);
    int id = request.RequiredInt("id");
    foreach (MapItem item in items)
    {
      if (item.Id == id) return item.Value;
    }
    throw new InspectException($"No {request.Text("kind")} object with id {id}.", InspectResponse.NotFound);
  }

  /// <summary>
  /// Prepares the objects of the requested kind.
  /// </summary>
  /// <param name="request">Request (<c>kind</c>).</param>
  /// <param name="world">World.</param>
  /// <returns>Objects in list order.</returns>
  /// <exception cref="InspectException">Missing or unknown kind.</exception>
  private static IReadOnlyList<MapItem> MapItems(InspectRequest request, LilWorld world)
  {
    LilMap map = world.Map;
    string kind = request.Text("kind") ?? throw new InspectException(
      $"Parameter 'kind' is required: {string.Join(", ", MapKinds)}.");
    return NormalizeKind(kind) switch
    {
      "spaces" => map.Spaces.Select(space => new MapItem(space.Id, space.Removed, null, SpaceDto(space))).ToList(),
      "areas" => map.Areas.Select(area => new MapItem(area.Id, area.Removed, area.SpaceId, AreaDto(map, area))).ToList(),
      "openings" => map.Openings.Select(opening => new MapItem(opening.Id, opening.Removed, opening.SpaceId, OpeningDto(map, opening))).ToList(),
      "features" => map.Features.Select(feature => new MapItem(feature.Id, feature.Removed, feature.SpaceId, feature)).ToList(),
      "passages" => map.Passages.Select(passage => new MapItem(passage.Id, passage.Removed, null, passage)).ToList(),
      "portals" => map.Portals.Select(portal => new MapItem(portal.Id, portal.Removed, null, portal)).ToList(),
      "entities" => map.Entities.Select(entity => new MapItem(entity.Id, entity.Removed, entity.SpaceId, EntityDto(map, entity))).ToList(),
      "objectlinks" => map.ObjectLinks.Select(link => new MapItem(link.Id, link.Removed, null, link)).ToList(),
      "pieces" => map.Pieces.Select((piece, index) => new MapItem(index + 1, false, piece.SpaceId, PieceDto(world, index + 1, piece))).ToList(),
      "strings" => map.Strings.Select((value, index) => new MapItem(index, false, null, new DatInspectString(index, value))).ToList(),
      "boundarytypes" => map.BoundaryTypes.Select((entry, index) => new MapItem(
        index, false, null, new DatInspectTableEntry(index, StringOf(map, entry.Key), entry))).ToList(),
      "finishes" => map.Finishes.Select((entry, index) => new MapItem(
        index, false, null, new DatInspectTableEntry(index, StringOf(map, entry.Key), entry))).ToList(),
      "entitytypes" => map.EntityTypes.Select((entry, index) => new MapItem(
        index, false, null, new DatInspectTableEntry(index, StringOf(map, entry.Key), entry))).ToList(),
      _ => throw new InspectException($"Unknown kind '{kind}'. Kinds: {string.Join(", ", MapKinds)}."),
    };
  }

  #endregion

  #region Cells and chunks

  /// <summary>
  /// Reads the cells of a box.
  /// </summary>
  /// <param name="request">Request (<c>space</c>, <c>box</c>, <c>includeEmpty</c>, <c>faces</c>, <c>offset</c>, <c>limit</c>).</param>
  /// <param name="map">Map.</param>
  /// <returns>Cells.</returns>
  /// <exception cref="InspectException">Bad parameter, box too large or outside the coordinate limits, or no such space.</exception>
  private static DatInspectCells Cells(InspectRequest request, LilMap map)
  {
    LilSpace space = RequireSpace(request, map);
    LilBox box = RequiredBox(request);
    if (box.Volume > MaxCellsScanned)
      throw new InspectException($"Box holds {box.Volume} cells; at most {MaxCellsScanned} are scanned. Use a smaller box.");

    bool includeEmpty = request.Bool("includeEmpty", false);
    bool faces = request.Bool("faces", false);
    int offset = request.Int("offset", 0);
    if (offset < 0) throw new InspectException("Parameter 'offset' must not be negative.");
    int limit = request.Int("limit", DefaultCellLimit);
    if (limit < 1 || limit > MaxCellLimit)
      throw new InspectException($"Parameter 'limit' must be between 1 and {MaxCellLimit}.");

    var cells = new List<DatInspectCell>();
    int matching = 0;
    LilPoint min = box.Min, max = box.Max;
    for (int z = min.Z; z < max.Z; z++)
    {
      for (int y = min.Y; y < max.Y; y++)
      {
        for (int x = min.X; x < max.X; x++)
        {
          var position = new LilPoint(x, y, z);
          DatInspectCell cell = CellDto(space, position, faces ? OwnFaces(space, position) : null);
          bool isEmpty = cell.Fill == default && cell.Shape == default && cell.Material == 0 && cell.Feature == 0 &&
                         cell.Owner == 0 && (cell.Faces == null || cell.Faces.Count == 0);
          if (isEmpty && !includeEmpty) continue;

          if (matching >= offset && cells.Count < limit) cells.Add(cell);
          matching++;
        }
      }
    }
    return new DatInspectCells(space.Id, box, matching, offset, matching > (long)offset + cells.Count, cells);
  }

  /// <summary>
  /// Describes one cell.
  /// </summary>
  /// <param name="request">Request (<c>space</c>, <c>cell</c>).</param>
  /// <param name="map">Map.</param>
  /// <returns>Cell with its six faces, owning area, feature and light of the sky.</returns>
  /// <exception cref="InspectException">Bad parameter, or no such space.</exception>
  private static DatInspectCellDetail Cell(InspectRequest request, LilMap map)
  {
    LilSpace space = RequireSpace(request, map);
    int[] values = request.RequiredInts("cell", 3);
    var position = new LilPoint(values[0], values[1], values[2]);

    var faces = new List<DatInspectFace>(OwnFaces(space, position));
    foreach (EnDimension axis in Axes)
    {
      // The +side face belongs to the next cell along the axis.
      AddFace(faces, space, "+" + axis, new LilFaceRef(position.Move(axis, 1), axis));
    }
    DatInspectCell cell = CellDto(space, position, faces);

    LilMapArea? owner = FindById(map.Areas, cell.Owner);
    LilFeature? feature = FindById(map.Features, cell.Feature);
    return new DatInspectCellDetail(space.Id, cell, owner == null ? null : AreaDto(map, owner), feature,
                                    SkyLightCalculation.Calculate(map, space).Light?.GetCell(position));
  }

  /// <summary>
  /// Lists the chunks of a space.
  /// </summary>
  /// <param name="request">Request (<c>space</c>, paging).</param>
  /// <param name="map">Map.</param>
  /// <returns>Page of chunks, in key order.</returns>
  /// <exception cref="InspectException">Bad parameter, or no such space.</exception>
  private static DatInspectPage Chunks(InspectRequest request, LilMap map)
  {
    LilSpace space = RequireSpace(request, map);
    IReadOnlyList<LilPoint> keys = space.ChunksChangedSince(long.MinValue);
    return Page(request, keys, key => new DatInspectChunk(
      key, LilSpace.ChunkBox(key), space.TryGetChunkRevision(key, out long revision) ? revision : 0));
  }

  /// <summary>Face axes in order.</summary>
  private static readonly EnDimension[] Axes = [EnDimension.X, EnDimension.Y, EnDimension.Z];

  /// <summary>
  /// Builds a cell.
  /// </summary>
  /// <param name="space">Space.</param>
  /// <param name="position">Cell.</param>
  /// <param name="faces">Faces to attach; null for none.</param>
  /// <returns>Cell.</returns>
  private static DatInspectCell CellDto(LilSpace space, LilPoint position, IReadOnlyList<DatInspectFace>? faces)
  {
    LilCell cell = space.GetCell(position);
    return new DatInspectCell(position, cell.Fill, cell.Shape, cell.Material, cell.Feature, space.GetOwner(position), faces);
  }

  /// <summary>
  /// Reads the non-empty −X, −Y and −Z faces a cell owns.
  /// </summary>
  /// <param name="space">Space.</param>
  /// <param name="position">Cell.</param>
  /// <returns>Faces.</returns>
  private static List<DatInspectFace> OwnFaces(LilSpace space, LilPoint position)
  {
    var faces = new List<DatInspectFace>();
    foreach (EnDimension axis in Axes) AddFace(faces, space, "-" + axis, new LilFaceRef(position, axis));
    return faces;
  }

  /// <summary>
  /// Adds a face when it is not empty.
  /// </summary>
  /// <param name="faces">Receives the face.</param>
  /// <param name="space">Space.</param>
  /// <param name="side">Side of the queried cell.</param>
  /// <param name="face">Face.</param>
  private static void AddFace(List<DatInspectFace> faces, LilSpace space, string side, LilFaceRef face)
  {
    LilFace value = space.GetFace(face);
    if (value.IsEmpty) return;
    faces.Add(new DatInspectFace(side, face.Cell, face.Axis, value.BoundaryType, value.FinishA, value.FinishB, value.Opening,
                                 value.Dominant));
  }

  /// <summary>
  /// Finds the space named by the <c>space</c> parameter.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="map">Map.</param>
  /// <returns>Space (removed ones included).</returns>
  /// <exception cref="InspectException">Missing parameter, or no such space.</exception>
  private static LilSpace RequireSpace(InspectRequest request, LilMap map)
  {
    int id = request.RequiredInt("space");
    return FindById(map.Spaces, id) ?? throw new InspectException($"No space {id}.", InspectResponse.NotFound);
  }

  #endregion

  #region Helpers

  /// <summary>
  /// Gets the pose of the main camera, or fails when there is no camera.
  /// </summary>
  /// <param name="snapshot">Generation state.</param>
  /// <returns>Pose.</returns>
  /// <exception cref="InspectException">There is no camera.</exception>
  internal static InspectCamera RequireCamera(InspectSnapshot snapshot) => snapshot.Camera
    ?? throw new InspectException("No main camera (the scene may still be loading).", InspectResponse.Conflict);

  /// <summary>
  /// Reads the required parameter <c>box</c>: cells as <c>x,y,z,sizeX,sizeY,sizeZ</c>.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Valid box within the coordinate limits, so its volume does not overflow.</returns>
  /// <exception cref="InspectException">The parameter is missing or not such a box.</exception>
  internal static LilBox RequiredBox(InspectRequest request)
  {
    int[] values = request.RequiredInts("box", 6);
    var box = new LilBox(new LilPoint(values[0], values[1], values[2]), new LilPoint(values[3], values[4], values[5]));
    if (!box.IsValid) throw new InspectException("Parameter 'box' must have a positive size on every axis.");
    if (!box.IsWithinLimits)
      throw new InspectException(
        $"Box must lie within the coordinate limits, from -{CoordinateLimits.MaxCoordinate} to {CoordinateLimits.MaxCoordinate} on every axis.");
    return box;
  }

  /// <summary>
  /// Brings the name of a kind of map objects to one spelling.
  /// </summary>
  /// <param name="kind">Name as given, for example <c>object-links</c>.</param>
  /// <returns>Lower case, without separators.</returns>
  internal static string NormalizeKind(string kind) => kind.Replace("-", "").Replace("_", "").ToLowerInvariant();

  /// <summary>
  /// Returns the world or fails with a "no world" answer.
  /// </summary>
  /// <param name="snapshot">Snapshot.</param>
  /// <returns>World.</returns>
  /// <exception cref="InspectException">There is no world.</exception>
  internal static LilWorld RequireWorld(InspectSnapshot snapshot) =>
    snapshot.World ?? throw new InspectException(NoWorldMessage, InspectResponse.Conflict);

  /// <summary>
  /// Cuts one page out of a list.
  /// </summary>
  /// <typeparam name="T">Item type.</typeparam>
  /// <param name="request">Request (<c>offset</c>, <c>limit</c>).</param>
  /// <param name="items">All matching items.</param>
  /// <param name="select">Turns an item into the value to write.</param>
  /// <returns>Page.</returns>
  /// <exception cref="InspectException">Bad offset or limit.</exception>
  internal static DatInspectPage Page<T>(InspectRequest request, IReadOnlyList<T> items, Func<T, object> select)
  {
    int offset = request.Int("offset", 0);
    int limit = request.Int("limit", DefaultPageSize);
    if (offset < 0) throw new InspectException("Parameter 'offset' must not be negative.");
    if (limit < 1 || limit > MaxPageSize) throw new InspectException($"Parameter 'limit' must be between 1 and {MaxPageSize}.");

    var page = new List<object>();
    for (int index = offset; index < items.Count && page.Count < limit; index++) page.Add(select(items[index]));
    return new DatInspectPage(items.Count, offset, page.Count, page);
  }

  /// <summary>
  /// Counts live (not removed) objects.
  /// </summary>
  /// <typeparam name="T">Object type.</typeparam>
  /// <param name="objects">Objects.</param>
  /// <returns>Number of live objects.</returns>
  private static int LiveCount<T>(List<T> objects) where T : IMapObject => objects.Count(item => !item.Removed);

  /// <summary>
  /// Finds a map object by id.
  /// </summary>
  /// <typeparam name="T">Object type.</typeparam>
  /// <param name="objects">Objects.</param>
  /// <param name="id">Id; 0 finds nothing.</param>
  /// <returns>Object, or null.</returns>
  internal static T? FindById<T>(List<T> objects, int id) where T : class, IMapObject
  {
    if (id == 0) return null;
    // Ids are list index + 1; check the slot first, then fall back to a scan in case the invariant is broken.
    if (id > 0 && id <= objects.Count && objects[id - 1].Id == id) return objects[id - 1];
    return objects.FirstOrDefault(item => item.Id == id);
  }

  /// <summary>
  /// Resolves a string id.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="id">String id.</param>
  /// <returns>String; null for 0 or an id outside the table.</returns>
  private static string? StringOf(LilMap map, int id) => id > 0 && id < map.Strings.Count ? map.Strings[id] : null;

  /// <summary>
  /// Builds a space.
  /// </summary>
  /// <param name="space">Space.</param>
  /// <returns>Space.</returns>
  private static DatInspectSpace SpaceDto(LilSpace space) =>
    new(space.Id, space.Removed, space.Bounds, space.ChunksChangedSince(long.MinValue).Count);

  /// <summary>
  /// Builds an area with its string ids resolved.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="area">Area.</param>
  /// <returns>Area.</returns>
  private static DatInspectArea AreaDto(LilMap map, LilMapArea area) =>
    new(area, StringOf(map, area.Theme), StringOf(map, area.Subtheme), StringOf(map, area.Zone),
        StringOf(map, area.Builder), area.Tags.Select(tag => StringOf(map, tag) ?? $"#{tag}").ToList(),
        ValueOf(map, area, LevelMapQueries.ResolveDegeneration), ValueOf(map, area, LevelMapQueries.ResolveWear));

  /// <summary>
  /// Finds a value that counts for an area and may come from one above it.
  /// </summary>
  /// <param name="map">Map; may be broken, since such a map is worth inspecting most.</param>
  /// <param name="area">Area.</param>
  /// <param name="resolve">Finds the value by the id of the area.</param>
  /// <returns>The value; null when the area's id or parents are broken.</returns>
  private static float? ValueOf(LilMap map, LilMapArea area, Func<LilMap, int, float> resolve)
  {
    try
    {
      return resolve(map, area.Id);
    }
    catch (Exception exception) when (exception is InvalidOperationException or ArgumentOutOfRangeException)
    {
      return null; // The validation issues tell what is broken.
    }
  }

  /// <summary>
  /// Builds an opening with its assets resolved.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="opening">Opening.</param>
  /// <returns>Opening.</returns>
  private static DatInspectOpening OpeningDto(LilMap map, LilOpening opening) =>
    new(StringOf(map, opening.Asset), StringOf(map, opening.DressingFront), StringOf(map, opening.DressingBack), opening);

  /// <summary>
  /// Builds an entity with its type resolved.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="entity">Entity.</param>
  /// <returns>Entity.</returns>
  private static DatInspectEntity EntityDto(LilMap map, LilEntity entity) =>
    new(entity.Type < map.EntityTypes.Count ? StringOf(map, map.EntityTypes[entity.Type].Key) : null, entity);

  /// <summary>
  /// Builds a piece with its asset key, materials and colors resolved.
  /// </summary>
  /// <param name="world">World.</param>
  /// <param name="id">List index + 1.</param>
  /// <param name="piece">Piece.</param>
  /// <returns>Piece.</returns>
  private static DatInspectPiece PieceDto(LilWorld world, int id, LilPiece piece)
  {
    string? key = StringOf(world.Map, piece.AssetKey);
    (IReadOnlyList<DatInspectPieceColor>? colors, IReadOnlyList<DatInspectPieceTexture>? textures) = SetsOf(world, key, piece);
    return new DatInspectPiece(id, key, MaterialNames(world.Map, piece.Materials), colors, textures, piece);
  }

  /// <summary>
  /// Finds the colors and pictures that a piece got from color and texture sets.
  /// </summary>
  /// <param name="world">World.</param>
  /// <param name="key">Key of its asset; null when unknown.</param>
  /// <param name="piece">Piece.</param>
  /// <returns>Of each, one entry per slot whose material has such a set, in the order of the asset; null for none.</returns>
  private static (IReadOnlyList<DatInspectPieceColor>? Colors, IReadOnlyList<DatInspectPieceTexture>? Textures) SetsOf(LilWorld world, string? key, LilPiece piece)
  {
    if (key == null || world.Meta.Catalog is not { } catalog || catalog.Assets.ColorSets.Count + catalog.Assets.TextureSets.Count == 0
        || !catalog.Assets.Assets.TryGetValue(key, out ThmAsset? asset)) return (null, null);
    List<DatInspectPieceColor>? colors = null;
    List<DatInspectPieceTexture>? textures = null;
    foreach (ThmMaterialSlot slot in asset.MaterialSlots)
    {
      if (!SlotMaterials.TryResolveSlot(world.Map, piece, asset, slot, out string? name, out _) || !catalog.Assets.Materials.TryGetValue(name, out ThmMaterial? material)) continue;
      if (MaterialColorSets.SetOf(material) is { } colorSet)
        (colors ??= []).Add(new DatInspectPieceColor(slot.Slot, name, colorSet, MaterialColorSets.ColorOf(catalog.Assets, material, piece.SetSeed)));
      if (MaterialTextureSets.SetOf(material) is not { } textureSet) continue;
      (ThmTextureSet Set, ThmTexture Texture)? drawn = MaterialTextureSets.TextureOf(catalog.Assets, material, piece.SetSeed);
      int? index = drawn is { } found ? found.Set.Textures.TakeWhile(texture => !ReferenceEquals(texture, found.Texture)).Count() : null;
      (textures ??= []).Add(new DatInspectPieceTexture(slot.Slot, name, textureSet, index, drawn?.Texture.Description));
    }
    return (colors, textures);
  }

  /// <summary>
  /// Resolves the materials of a piece.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="materials">Materials.</param>
  /// <returns>Keys of the three materials, null for none or an index outside the table; null when all are none.</returns>
  private static IReadOnlyList<string?>? MaterialNames(LilMap map, LilPieceMaterials materials)
  {
    return materials == default ? null : [Name(materials.M0), Name(materials.M1), Name(materials.M2)];

    string? Name(ushort finish) => finish < map.Finishes.Count ? StringOf(map, map.Finishes[finish].Key) : null;
  }

  /// <summary>
  /// Builds an issue.
  /// </summary>
  /// <param name="index">Index in the issue list of the status.</param>
  /// <param name="issue">Issue.</param>
  /// <returns>Issue.</returns>
  private static DatInspectIssue IssueDto(int index, LilIssue issue) =>
    new(index, issue.Severity.ToString(), issue.Code.ToString(), issue.Message, issue.Subjects.Select(SubjectDto).ToList());

  /// <summary>
  /// Builds an issue subject, keeping only the fields of its kind.
  /// </summary>
  /// <param name="subject">Subject.</param>
  /// <returns>Subject.</returns>
  private static DatInspectIssueSubject SubjectDto(LilIssueSubject subject) => new(
    subject.Kind.ToString(),
    subject.GraphId == Guid.Empty ? null : subject.GraphId,
    subject.MapId == 0 ? null : subject.MapId,
    subject.SpaceId == 0 ? null : subject.SpaceId,
    subject.Box,
    subject.Rect,
    subject.Key);

  #endregion
}
