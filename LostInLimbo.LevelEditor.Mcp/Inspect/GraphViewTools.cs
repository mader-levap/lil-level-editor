using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for the picture of the level graph in the editor's level information overlay.
/// </summary>
[McpServerToolType]
public sealed class GraphViewTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public GraphViewTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Describes the graph view.</summary>
  /// <param name="offset">Nodes to skip.</param>
  /// <param name="limit">Most nodes to return.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_view", ReadOnly = true), Description(
    "How the running editor draws the level graph: layout and those to choose from, edge pull, selected node or edge, zoom with its " +
    "limits, center, whether the view is fitted to the whole graph, extent of the graph (min, max), whether the nodes came to rest " +
    "(settled), and where each node is (paged). " +
    "Positions are [x, y] in graph units: pixels at zoom 1, y points down. For what the graph means use graph_nodes and " +
    "graph_edges, with the same ids. Possible only while the LevelInfo overlay is shown (show_overlay) and there is a level.")]
  public Task<string> View(
    [Description("First node (default 0).")] int? offset = null,
    [Description("Most nodes to return (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("graph-view", cancellationToken, ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Changes the graph view.</summary>
  /// <param name="layout">Layout.</param>
  /// <param name="resetLayout">Whether to start the layout afresh.</param>
  /// <param name="edgePull">Edge pull.</param>
  /// <param name="selectNode">Node to select.</param>
  /// <param name="selectEdge">Edge to select.</param>
  /// <param name="deselect">Whether to clear the selection.</param>
  /// <param name="zoom">Zoom.</param>
  /// <param name="center">Center.</param>
  /// <param name="fit">Whether to show the whole graph.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "set_graph_view", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Changes how the running editor draws the level graph, like the mouse and the controls of the LevelInfo overlay, which must be " +
    "shown (show_overlay). What isn't given stays. One bad value refuses the whole request, and nothing changes. " +
    "The level itself does not change. A selected node or edge is highlighted, and " +
    "its data is shown beside the graph; screenshot shows both. Refused while the menu or a dialog is open, or a machinima plays. " +
    "Answers with the same as graph_view, without the nodes.")]
  public Task<string> SetView(
    [Description("Layout: Stress, Layered or Ring. Another one places the nodes anew, with its own edge pull, shows the whole graph " +
                 "and clears the selection.")] string? layout = null,
    [Description("true to start the current layout afresh, which undoes moved nodes and a changed edge pull, shows the whole graph " +
                 "and clears the selection.")] bool? resetLayout = null,
    [Description("How strongly edges pull their nodes together, 0 to 0.3. The nodes move over the next moments.")] float? edgePull = null,
    [Description("GUID of the node to select. Give only one of selectNode, selectEdge and deselect.")] string? selectNode = null,
    [Description("GUID of the edge to select.")] string? selectEdge = null,
    [Description("true to clear the selection.")] bool? deselect = null,
    [Description("Zoom, within minZoom and maxZoom of graph_view. Not together with layout or resetLayout.")] float? zoom = null,
    [Description("Point x,y to show in the middle, for example 120,-40. The graph cannot leave the view, so the center may end up " +
                 "elsewhere; the answer tells where. Not together with layout or resetLayout.")] string? center = null,
    [Description("true to show the whole graph; instead of zoom and center.")] bool? fit = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("set-graph-view", cancellationToken, ("layout", layout), ("resetLayout", Text(resetLayout)),
                 ("edgePull", Text(edgePull)), ("selectNode", selectNode), ("selectEdge", selectEdge), ("deselect", Text(deselect)),
                 ("zoom", Text(zoom)), ("center", center), ("fit", Text(fit)));

  /// <summary>Moves a node.</summary>
  /// <param name="id">Node.</param>
  /// <param name="position">New place.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "graph_view_move_node", ReadOnly = false, Destructive = false), Description(
    "Moves a node in the running editor's picture of the level graph, as if the user dragged it there: the others make room or are " +
    "pulled along, and it is selected. Only the picture changes, not the level. Once released it may drift for some seconds until all " +
    "nodes are at rest (settled). The LevelInfo overlay must be shown (show_overlay). Refused while the menu or a dialog is open, " +
    "or a machinima plays. Answers with the same as graph_view, with the moved node instead of all.")]
  public Task<string> MoveNode(
    [Description("Node id (GUID), from graph_view or graph_nodes.")] string id,
    [Description("New center x,y in graph units, for example 120,-40. Not farther out than the drawing area reaches with the whole " +
                 "graph in view; a refusal names the range.")] string position,
    CancellationToken cancellationToken = default) =>
    _client.Post("graph-view/move-node", cancellationToken, ("id", id), ("position", position));
}
