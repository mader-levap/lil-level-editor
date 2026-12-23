using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="GraphViewTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class GraphViewToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly GraphViewTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public GraphViewToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new GraphViewTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Reading the graph view asks for the wanted page and changes nothing.
  /// </summary>
  [Fact]
  public async Task View_Reads()
  {
    // Act
    string answer = await _tools.View(5, 10);

    // Assert: A plain GET; the editor's answer is passed on.
    Assert.Equal(_handler.Body, answer);
    Assert.Equal((HttpMethod.Get, "graph-view?offset=5&limit=10"), (_handler.LastMethod!, _handler.LastPathAndQuery));
  }

  /// <summary>
  /// Changes of the graph view send the given values, and only those.
  /// </summary>
  [Fact]
  public async Task Changes_PostWhatIsGiven()
  {
    // Arrange: Each call with the request expected from it.
    (Func<Task<string>> Call, string Expected)[] cases =
    [
      (() => _tools.SetView(layout: "Ring", edgePull: 0.25f), "set-graph-view?layout=Ring&edgePull=0.25"),
      (() => _tools.SetView(resetLayout: true, selectNode: "a"), "set-graph-view?resetLayout=true&selectNode=a"),
      (() => _tools.SetView(selectEdge: "b", zoom: 1.5f, center: "1,-2"), "set-graph-view?selectEdge=b&zoom=1.5&center=1%2C-2"),
      (() => _tools.SetView(deselect: true, fit: true), "set-graph-view?deselect=true&fit=true"),
      (() => _tools.MoveNode("a", "3,4"), "graph-view/move-node?id=a&position=3%2C4"),
    ];
    foreach ((Func<Task<string>> call, string expected) in cases)
    {
      // Act
      await call();

      // Assert: A POST with the header; only the given values, under their own names.
      Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
      Assert.Equal(expected, _handler.LastPathAndQuery);
    }
  }
}
