using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Ui.Gum.Components.GraphVisualizer;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectGraphView"/> over a fake graph view of two nodes and an edge.
/// </summary>
public sealed class InspectGraphViewTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectGraphViewTests()
  {
    _actions = new InspectActions(new InspectGraphView(_editor.Gate, _editor.Host));
  }

  /// <summary>Graph view of the fake editor.</summary>
  private FakeGraphView View => _editor.Ui.GraphView ?? throw new InvalidOperationException("The overlay is not shown.");

  /// <summary>
  /// Turns a query into parameters.
  /// </summary>
  /// <param name="query">Parameters as <c>name=value</c>, separated by <c>&amp;</c>; N0, N1 and E stand for the ids of nodes and edge.</param>
  /// <returns>Parameters.</returns>
  private static (string, string)[] Parse(string query) => query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair =>
  {
    string[] parts = pair.Split('=');
    string value = parts[1] switch
    {
      "N0" => FakeGraphView.FirstNode.ToString(),
      "N1" => FakeGraphView.SecondNode.ToString().ToUpperInvariant(), // as good as the one in lower case
      "E" => FakeGraphView.Edge.ToString(),
      var other => other,
    };
    return (parts[0], value);
  }).ToArray();

  /// <summary>
  /// Sends a request that must succeed.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <param name="query">Parameters.</param>
  /// <returns>Answer.</returns>
  private async Task<JsonElement> Ok(string route, string query = "")
  {
    InspectResponse answer = await _editor.Send(_actions, route, Parse(query));
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    return JsonDocument.Parse(answer.Json).RootElement;
  }

  /// <summary>
  /// The graph view is described with its layout, selection and a page of nodes; reading changes nothing.
  /// </summary>
  [Fact]
  public async Task View_DescribesGraph()
  {
    // Arrange
    View.State = View.State! with { Selection = GraphVisHit.ForEdge(0) };

    // Act
    JsonElement json = await Ok("graph-view", "offset=1");

    // Assert: How it is shown, what is selected, and one page of nodes.
    Assert.Equal("Stress", json.GetProperty("layout").GetString());
    Assert.Equal(["Stress", "Layered", "Ring"], json.GetProperty("layouts").EnumerateArray().Select(layout => layout.GetString()));
    Assert.Equal("[50,25]", json.GetProperty("center").GetRawText());
    Assert.Equal(("Edge", FakeGraphView.Edge.ToString()),
                 (json.GetProperty("selection").GetProperty("kind").GetString(), json.GetProperty("selection").GetProperty("id").GetString()));
    Assert.Equal(2, json.GetProperty("nodes").GetProperty("total").GetInt32());
    JsonElement node = Assert.Single(json.GetProperty("nodes").GetProperty("items").EnumerateArray());
    Assert.Equal((FakeGraphView.SecondNode.ToString(), "[100,50]", 30f),
                 (node.GetProperty("id").GetString(), node.GetProperty("position").GetRawText(), node.GetProperty("radius").GetSingle()));
    Assert.Empty(View.Calls);
  }

  /// <summary>
  /// A request does only what is needed for the values it gives, in an order in which nothing undoes another.
  /// </summary>
  [Theory]
  [InlineData("layout=ring", "layout Ring")]
  [InlineData("layout=Stress&edgePull=0.3", "pull 0.3")] // that layout is in use already
  [InlineData("layout=Ring&resetLayout=true", "layout Ring")] // a new layout starts afresh anyway
  [InlineData("layout=Stress&resetLayout=true", "reset")]
  [InlineData("resetLayout=true&edgePull=0&selectNode=N1", "reset;pull 0;select Node 1")] // a reset would undo the others
  [InlineData("selectEdge=E&fit=true", "select Edge 0;fit")]
  [InlineData("deselect=true", "select None -1")]
  [InlineData("zoom=2", "view 2 50 25")]
  [InlineData("center=-10,7.5", "view 1 -10 7.5")]
  [InlineData("zoom=0.5&center=1,2", "view 0.5 1 2")]
  [InlineData("zoom=4&fit=false", "view 4 50 25")]
  public async Task SetView_DoesWhatIsGiven(string query, string expected)
  {
    // Act
    JsonElement json = await Ok("set-graph-view", query);

    // Assert: In this order, and nothing else.
    Assert.Equal(expected, string.Join(';', View.Calls));
    Assert.False(json.TryGetProperty("nodes", out _), "The nodes are only in the answer to a read.");
  }

  /// <summary>
  /// The answer to a change is the new state.
  /// </summary>
  [Fact]
  public async Task SetView_AnswersWithNewState()
  {
    // Act
    JsonElement json = await Ok("set-graph-view", "selectNode=N0&zoom=2");

    // Assert: Zoom and selection as they are now.
    Assert.Equal(2f, json.GetProperty("zoom").GetSingle());
    Assert.Equal(FakeGraphView.FirstNode.ToString(), json.GetProperty("selection").GetProperty("id").GetString());
  }

  /// <summary>
  /// Parameters that are missing, wrong or contradict each other are refused as a whole.
  /// </summary>
  [Theory]
  [InlineData("")]
  [InlineData("fit=false&deselect=false&resetLayout=false")] // nothing to change
  [InlineData("layout=")]
  [InlineData("layout=1")]
  [InlineData("layout=Circle")]
  [InlineData("edgePull=-0.01")]
  [InlineData("edgePull=0.31")]
  [InlineData("selectNode=1")]
  [InlineData("selectNode=N0&selectEdge=E")]
  [InlineData("selectNode=N0&deselect=true")]
  [InlineData("fit=true&zoom=1")]
  [InlineData("fit=true&center=1,2")]
  [InlineData("layout=Ring&zoom=1")]
  [InlineData("resetLayout=true&center=1,2")]
  [InlineData("center=1")]
  [InlineData("center=1,x")]
  [InlineData("edgePull=0.2&zoom=0.49")] // outside the limits, found out on the game thread
  [InlineData("edgePull=0.2&zoom=4.01")]
  public async Task SetView_BadParameters_NothingChanged(string query)
  {
    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-graph-view", Parse(query));

    // Assert: Refused, and also the good ones were not applied.
    Assert.True(answer.StatusCode == InspectResponse.BadRequest, answer.Json);
    Assert.Empty(View.Calls);
  }

  /// <summary>
  /// An id that is unknown, or belongs to the other kind of element, is not found.
  /// </summary>
  [Theory]
  [InlineData("set-graph-view", "edgePull=0.2&selectNode=E")] // an edge is no node
  [InlineData("set-graph-view", "edgePull=0.2&selectEdge=N0")]
  [InlineData("graph-view/move-node", "id=E&position=1,2")]
  public async Task UnknownElement_IsNotFound_NothingChanged(string route, string query)
  {
    // Act + Assert: Also the good parameter was not applied.
    Assert.Equal(InspectResponse.NotFound, (await _editor.Send(_actions, route, Parse(query))).StatusCode);
    Assert.Empty(View.Calls);
  }

  /// <summary>
  /// A node can be moved; the answer has it at its new place, with the layout in motion again.
  /// </summary>
  [Fact]
  public async Task MoveNode_AnswersWithTheNode()
  {
    // Act
    JsonElement json = await Ok("graph-view/move-node", "id=N1&position=-5,7");

    // Assert: Moved once, and told with its id and position.
    Assert.Equal(["place 1 -5 7"], View.Calls);
    Assert.Equal((FakeGraphView.SecondNode.ToString(), "[-5,7]"),
                 (json.GetProperty("moved").GetProperty("id").GetString(), json.GetProperty("moved").GetProperty("position").GetRawText()));
    Assert.False(json.GetProperty("settled").GetBoolean());
  }

  /// <summary>
  /// A node can be moved to the edge of what the fitted view shows at the smallest zoom.
  /// </summary>
  [Theory]
  [InlineData("855,430")]
  [InlineData("-745,-370")]
  public async Task MoveNode_AsFarAsTheFittedViewReaches(string position)
  {
    // Act + Assert: 800 x 400 pixels at the smallest zoom, 0.5, around the center of the graph, (55, 30).
    await Ok("graph-view/move-node", $"id=N1&position={position}");
    Assert.Single(View.Calls);
  }

  /// <summary>
  /// A node cannot be moved without a place, or out of reach of the view.
  /// </summary>
  [Theory]
  [InlineData("id=N1")]
  [InlineData("position=1,2")]
  [InlineData("id=N1&position=1")]
  [InlineData("id=N1&position=856,0")] // a bit outside of what the fitted view shows, on each side
  [InlineData("id=N1&position=-746,0")]
  [InlineData("id=N1&position=0,431")]
  [InlineData("id=N1&position=0,-371")]
  public async Task MoveNode_BadParameters_NothingChanged(string query)
  {
    // Act + Assert: Refused, nothing moved.
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "graph-view/move-node", Parse(query))).StatusCode);
    Assert.Empty(View.Calls);
  }

  /// <summary>
  /// When no graph is shown, the answer tells why: not drawn yet, no level, or the overlay is closed.
  /// </summary>
  [Theory]
  [InlineData("graph-view", "")]
  [InlineData("set-graph-view", "fit=true")]
  [InlineData("graph-view/move-node", "id=N0&position=1,2")]
  public async Task NothingShown_SaysWhy(string route, string query)
  {
    // Act + Assert: Not drawn yet.
    View.State = null;
    InspectResponse notDrawn = await _editor.Send(_actions, route, Parse(query));
    Assert.Equal(InspectResponse.Unavailable, notDrawn.StatusCode);
    Assert.Empty(View.Calls);

    // Act + Assert: No level.
    View.Graph = null;
    InspectResponse noGraph = await _editor.Send(_actions, route, Parse(query));
    Assert.Equal(InspectResponse.Conflict, noGraph.StatusCode);
    Assert.Contains("no level", noGraph.Json);

    // Act + Assert: The overlay is closed; the way to open it is named.
    _editor.Ui.GraphView = null;
    InspectResponse closed = await _editor.Send(_actions, route, Parse(query));
    Assert.Equal(InspectResponse.Conflict, closed.StatusCode);
    Assert.Contains("show-overlay", closed.Json);
  }
}
