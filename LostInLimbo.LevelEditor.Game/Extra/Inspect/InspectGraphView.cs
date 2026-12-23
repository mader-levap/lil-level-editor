using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer.Layouts;
using LostInLimbo.LevelEditor.Ui.Main;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Tells and changes how the level information overlay shows the level graph, as mouse and controls there do. Possible only
/// while it is shown.
/// </summary>
public sealed class InspectGraphView : IInspectArea
{
  /// <summary>Route that tells how the graph is shown.</summary>
  public const string ViewRoute = "graph-view";

  /// <summary>Route that changes how the graph is shown.</summary>
  public const string SetViewRoute = "set-graph-view";

  /// <summary>Route that moves a node.</summary>
  public const string MoveNodeRoute = "graph-view/move-node";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(ViewRoute, "How the level information overlay shows the level graph: layout, edge pull, selection, zoom, " +
                                 "center, node positions (paged).", "offset", "limit"),
    InspectRoute.Change(SetViewRoute, "Changes how the level graph is shown. What isn't given stays. Another layout, or " +
                                      "'resetLayout', places the nodes anew, fits the view and clears the selection.",
                        EnInspectBlock.Busy, "layout", "resetLayout", "edgePull", "selectNode", "selectEdge", "deselect", "zoom",
                        "center", "fit"),
    InspectRoute.Change(MoveNodeRoute, "Moves a node of the level graph as if dragged there: the others make room, and it is " +
                                       $"selected. 'position' is x,y as in '{ViewRoute}'.", EnInspectBlock.Busy, "id", "position"),
  ];

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="host">Editor parts.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectGraphView(InspectGate gate, InspectHost host)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _host = host ?? throw new ArgumentNullException(nameof(host));
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    Func<ShownGraph, DatInspectGraphView> work = request.Route switch
    {
      SetViewRoute => ParseChange(request),
      MoveNodeRoute => ParseMove(request),
      _ => shown => Describe(shown) with { Nodes = WorldInspector.Page(request, DescribeNodes(shown), node => node) },
    };
    return await _gate.RunAsync(route.BlockedBy, () => work(FindShown())).ConfigureAwait(false);
  }

  /// <summary>The graph shown.</summary>
  /// <param name="Control">Its control.</param>
  /// <param name="Graph">Nodes and edges.</param>
  /// <param name="State">How it is shown.</param>
  private sealed record ShownGraph(IGraphViewControl Control, GraphVisData Graph, GraphViewState State)
  {
    /// <summary>
    /// Reads again how the graph is shown.
    /// </summary>
    /// <returns>The graph as it is shown now.</returns>
    /// <exception cref="InspectException">It is not drawn.</exception>
    public ShownGraph Reread() => this with { State = RequireState(Control) };
  }

  /// <summary>
  /// Finds the graph shown. Game thread.
  /// </summary>
  /// <returns>Graph.</returns>
  /// <exception cref="InspectException">The overlay is not shown, or shows no graph.</exception>
  private ShownGraph FindShown()
  {
    IEditorUiControl ui = InspectGate.Require(_host.FindUi());
    IGraphViewControl control = ui.FindGraphView() ?? throw new InspectException(
      $"The level information overlay is not shown. '{InspectUi.OverlayRoute}' with 'overlay={EnOverlay.LevelInfo}' shows it.",
      InspectResponse.Conflict);
    GraphVisData graph = control.Graph ?? throw new InspectException(
      "The level information overlay shows no graph: there is no level.", InspectResponse.Conflict);
    return new ShownGraph(control, graph, RequireState(control));
  }

  /// <summary>
  /// Reads how the graph is shown. Game thread.
  /// </summary>
  /// <param name="control">Control of the graph view.</param>
  /// <returns>State.</returns>
  /// <exception cref="InspectException">It is not drawn.</exception>
  private static GraphViewState RequireState(IGraphViewControl control) =>
    control.ReadState() ?? throw new InspectException(
      "The graph is not drawn yet, or there is no room for it in the window. Try again in a moment.", InspectResponse.Unavailable);

  #region Changing

  /// <summary>
  /// Reads what to change.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Work on the game thread; throws <see cref="InspectException"/>, before anything was changed, when it is not possible.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private static Func<ShownGraph, DatInspectGraphView> ParseChange(InspectRequest request)
  {
    request.RequireValues();
    EnGraphLayoutBuilder? layout = request.Choice<EnGraphLayoutBuilder>("layout");
    bool reset = request.Bool("resetLayout", false);
    float? edgePull = ReadEdgePull(request);
    Func<GraphVisData, GraphVisHit>? selection = ReadSelection(request);
    bool fit = request.Bool("fit", false);
    float? zoom = request.Text("zoom") == null ? null : request.Float("zoom", 0);
    Vector2? center = ReadPoint(request, "center");

    bool moveView = zoom != null || center != null;
    if (moveView && fit) throw new InspectException("Give either 'fit' or 'zoom' and 'center', not both.");
    // The caller cannot know where the nodes will be, nor which zooms there will be.
    if (moveView && (layout != null || reset))
      throw new InspectException("A new layout is always shown as a whole. Give 'zoom' and 'center' in a request of their own afterwards.");
    if (layout == null && !reset && edgePull == null && selection == null && !fit && !moveView)
      throw new InspectException("Nothing to change.");

    return shown =>
    {
      // All checks first, so that a refused request changes nothing.
      GraphVisHit? selected = selection?.Invoke(shown.Graph);
      if (zoom is { } wanted && !(wanted >= shown.State.MinZoom && wanted <= shown.State.MaxZoom))
      {
        throw new InspectException(string.Create(CultureInfo.InvariantCulture,
          $"Parameter 'zoom' must be from {shown.State.MinZoom} to {shown.State.MaxZoom} now, got {wanted}."));
      }

      IGraphViewControl control = shown.Control;
      if (layout is { } picked && picked != shown.State.Layout) control.SetLayout(picked); // starts afresh anyway
      else if (reset) control.ResetLayout();
      if (edgePull is { } strength) control.SetEdgePull(strength);
      if (selected is { } element) control.Select(element);
      if (fit) control.FitView();
      if (moveView) control.SetView(zoom ?? shown.State.Zoom, center ?? shown.State.Center);
      return Describe(shown.Reread());
    };
  }

  /// <summary>
  /// Reads the edge pull.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Strength; null when missing.</returns>
  /// <exception cref="InspectException">Not a number, or not offered by the slider.</exception>
  private static float? ReadEdgePull(InspectRequest request)
  {
    if (request.Text("edgePull") == null) return null;
    float strength = request.Float("edgePull", 0);
    return strength >= 0 && strength <= GumGraphControlPanel.MaxEdgePullStrength
      ? strength
      : throw new InspectException(string.Create(CultureInfo.InvariantCulture,
          $"Parameter 'edgePull' must be from 0 to {GumGraphControlPanel.MaxEdgePullStrength}, got {strength}."));
  }

  /// <summary>
  /// Reads what to select.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Finds the element in a graph, <see cref="GraphVisHit.None"/> to clear the selection; null to leave it.</returns>
  /// <exception cref="InspectException">Not a GUID, or more than one element.</exception>
  private static Func<GraphVisData, GraphVisHit>? ReadSelection(InspectRequest request)
  {
    bool node = request.Text("selectNode") != null;
    bool edge = request.Text("selectEdge") != null;
    bool none = request.Bool("deselect", false);
    if ((node && edge) || (none && (node || edge))) throw new InspectException("Give only one of 'selectNode', 'selectEdge' and 'deselect'.");
    if (none) return _ => GraphVisHit.None;
    if (node)
    {
      Guid nodeId = request.RequiredGuid("selectNode");
      return graph => GraphVisHit.ForNode(FindNode(graph, nodeId));
    }
    if (!edge) return null;

    string edgeId = request.RequiredGuid("selectEdge").ToString();
    return graph =>
    {
      int index = graph.Edges.ToList().FindIndex(candidate => candidate.Id == edgeId);
      return index >= 0 ? GraphVisHit.ForEdge(index) : throw new InspectException($"No graph edge {edgeId}.", InspectResponse.NotFound);
    };
  }

  /// <summary>
  /// Reads which node to move where.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Work on the game thread; throws <see cref="InspectException"/> when there is no such node.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private static Func<ShownGraph, DatInspectGraphView> ParseMove(InspectRequest request)
  {
    Guid id = request.RequiredGuid("id");
    Vector2 position = ReadPoint(request, "position") ?? throw new InspectException("Parameter 'position' is required.");
    return shown =>
    {
      int node = FindNode(shown.Graph, id);
      RequireReachable(position, shown.State);
      shown.Control.PlaceNode(node, position);
      ShownGraph now = shown.Reread();
      return Describe(now) with { Moved = DescribeNodes(now)[node] };
    };
  }

  /// <summary>
  /// Refuses a place to which the user could not drag a node: one outside the drawing area while the whole graph is shown.
  /// A node far away would stretch the graph, which then takes long to come to rest and does not fit into the view.
  /// </summary>
  /// <param name="position">Place.</param>
  /// <param name="state">How the graph is shown.</param>
  /// <exception cref="InspectException">It is outside.</exception>
  private static void RequireReachable(Vector2 position, GraphViewState state)
  {
    Vector2 reach = state.ViewportSize / (2f * state.MinZoom);
    Vector2 min = state.Bounds.Center - reach;
    Vector2 max = state.Bounds.Center + reach;
    if (position.X >= min.X && position.X <= max.X && position.Y >= min.Y && position.Y <= max.Y) return;
    throw new InspectException(string.Create(CultureInfo.InvariantCulture,
      $"Parameter 'position' must be inside the drawing area as it is with the whole graph in view: x from {min.X:0} to {max.X:0}, " +
      $"y from {min.Y:0} to {max.Y:0} now."));
  }

  /// <summary>
  /// Reads an optional point.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="name">Parameter name.</param>
  /// <returns>Point; null when missing.</returns>
  /// <exception cref="InspectException">Not a point.</exception>
  private static Vector2? ReadPoint(InspectRequest request, string name) =>
    request.Floats(name, 2) is { } values ? new Vector2(values[0], values[1]) : null;

  /// <summary>
  /// Finds a node.
  /// </summary>
  /// <param name="graph">Graph.</param>
  /// <param name="id">GUID.</param>
  /// <returns>Index.</returns>
  /// <exception cref="InspectException">There is none.</exception>
  private static int FindNode(GraphVisData graph, Guid id)
  {
    string text = id.ToString();
    int index = graph.Nodes.ToList().FindIndex(candidate => candidate.Id == text);
    return index >= 0 ? index : throw new InspectException($"No graph node {id}.", InspectResponse.NotFound);
  }

  #endregion

  #region Describing

  /// <summary>
  /// Describes how the graph is shown.
  /// </summary>
  /// <param name="shown">Graph.</param>
  /// <returns>Answer without node positions.</returns>
  private static DatInspectGraphView Describe(ShownGraph shown)
  {
    GraphViewState state = shown.State;
    DatInspectGraphSelection? selection = state.Selection.Kind switch
    {
      EnGraphVisHitKind.Node => new(EnGraphVisHitKind.Node, shown.Graph.Nodes[state.Selection.Index].Id),
      EnGraphVisHitKind.Edge => new(EnGraphVisHitKind.Edge, shown.Graph.Edges[state.Selection.Index].Id),
      _ => null,
    };
    return new DatInspectGraphView(
      state.Layout, GraphLayoutBuilderPicker.All, state.EdgePull, GumGraphControlPanel.MaxEdgePullStrength, selection, state.Zoom,
      state.MinZoom, state.MaxZoom, state.Center, state.IsFitted, state.ViewportSize, state.Bounds.Min, state.Bounds.Max,
      state.IsSettled, null, null);
  }

  /// <summary>
  /// Describes where the nodes are.
  /// </summary>
  /// <param name="shown">Graph.</param>
  /// <returns>Nodes, in graph order.</returns>
  private static IReadOnlyList<DatInspectGraphViewNode> DescribeNodes(ShownGraph shown) =>
    shown.Graph.Nodes.Select((node, index) => new DatInspectGraphViewNode(node.Id, shown.State.Positions[index], shown.State.Radii[index]))
      .ToArray();

  #endregion
}
