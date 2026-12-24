using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="WorldInspectTools"/>: every tool calls the editor route it stands for, with the
/// editor's parameter names; omitted optional arguments are left out of the query.
/// </summary>
public sealed class WorldInspectToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly WorldInspectTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public WorldInspectToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new WorldInspectTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Calls a tool and returns the route and query it requested.
  /// </summary>
  /// <param name="call">Tool call.</param>
  /// <returns>Requested route and query, relative to the base address.</returns>
  private async Task<string> Requested(Func<WorldInspectTools, Task<string>> call)
  {
    await call(_tools);
    return _handler.LastPathAndQuery;
  }

  /// <summary>
  /// Each tool without arguments asks its own route.
  /// </summary>
  [Fact]
  public async Task ParameterlessTools_CallTheirRoutes()
  {
    // Act + Assert: Route per tool (run_inputs maps to the hyphenated route).
    Assert.Equal("status", await Requested(tools => tools.Status(CancellationToken.None)));
    Assert.Equal("camera", await Requested(tools => tools.Camera(CancellationToken.None)));
    Assert.Equal("summary", await Requested(tools => tools.Summary(CancellationToken.None)));
    Assert.Equal("run-inputs", await Requested(tools => tools.RunInputs(CancellationToken.None)));
  }

  /// <summary>
  /// Tools with pages leave out what is not given, so that the editor's defaults count, and pass on the rest.
  /// </summary>
  [Fact]
  public async Task PagedTools_OmitMissingArgumentsAndPassGivenOnes()
  {
    // Act + Assert: Defaults leave the query empty; given values are passed by the editor's names.
    Assert.Equal("issues", await Requested(tools => tools.Issues()));
    Assert.Equal("issues?severity=error&offset=10&limit=5", await Requested(tools => tools.Issues("error", 10, 5)));
    Assert.Equal("graph/nodes?limit=2", await Requested(tools => tools.GraphNodes(limit: 2)));
    Assert.Equal("graph/edges?offset=4", await Requested(tools => tools.GraphEdges(offset: 4)));
    Assert.Equal("map/chunks?space=1&limit=3", await Requested(tools => tools.MapChunks(1, limit: 3)));
  }

  /// <summary>
  /// The tools for one node or edge pass its id to the right route.
  /// </summary>
  [Fact]
  public async Task GraphDetailTools_PassId()
  {
    // Arrange: A node id.
    var id = Guid.NewGuid().ToString();

    // Act + Assert: Id passed to the node and edge routes.
    Assert.Equal($"graph/node?id={id}", await Requested(tools => tools.GraphNode(id)));
    Assert.Equal($"graph/edge?id={id}", await Requested(tools => tools.GraphEdge(id)));
  }

  /// <summary>
  /// The tools for map objects pass kind, id and filters by the editor's names.
  /// </summary>
  [Fact]
  public async Task MapObjectTools_PassKindFiltersAndBooleans()
  {
    // Act + Assert: Booleans as true/false; missing filters left out.
    Assert.Equal("map/objects?kind=areas", await Requested(tools => tools.MapObjects("areas")));
    Assert.Equal("map/objects?kind=pieces&space=2&includeRemoved=false&offset=0&limit=50",
      await Requested(tools => tools.MapObjects("pieces", 2, false, 0, 50)));
    Assert.Equal("map/object?kind=areas&id=3", await Requested(tools => tools.MapObject("areas", 3)));
  }

  /// <summary>
  /// The tools for cells pass space, box or cell and their options by the editor's names.
  /// </summary>
  [Fact]
  public async Task CellTools_PassSpaceBoxAndOptions()
  {
    // Act + Assert: Commas in box and cell are escaped; options by the editor's names.
    Assert.Equal("map/cells?space=1&box=0%2C0%2C0%2C4%2C4%2C4",
      await Requested(tools => tools.MapCells(1, "0,0,0,4,4,4")));
    Assert.Equal("map/cells?space=1&box=0%2C0%2C0%2C1%2C1%2C1&includeEmpty=true&faces=true&offset=18&limit=9",
      await Requested(tools => tools.MapCells(1, "0,0,0,1,1,1", includeEmpty: true, faces: true, offset: 18, limit: 9)));
    Assert.Equal("map/cell?space=1&cell=-4%2C-6%2C-1", await Requested(tools => tools.MapCell(1, "-4,-6,-1")));
  }

  /// <summary>
  /// The tools for the theme catalog pass kind, page and key; the slashes of a key are escaped.
  /// </summary>
  [Fact]
  public async Task CatalogTools_PassKindPageAndKey()
  {
    // Act + Assert: Missing page values left out, given ones by the editor's names.
    Assert.Equal("catalog/entries?kind=themes", await Requested(tools => tools.CatalogEntries("themes")));
    Assert.Equal("catalog/entries?kind=assets&offset=5&limit=2", await Requested(tools => tools.CatalogEntries("assets", 5, 2)));
    Assert.Equal("catalog/entry?key=home%2Fzones%2Fbath_room", await Requested(tools => tools.CatalogEntry("home/zones/bath_room")));
  }

  /// <summary>
  /// The export passes its path, and replaces a file only when asked to.
  /// </summary>
  [Fact]
  public async Task ExportWorld_PassesPath()
  {
    // Act: Export to a path with a space.
    string requested = await Requested(tools => tools.ExportWorld(@"C:\a b\w.lilmap"));

    // Assert: Export route with the escaped path.
    Assert.Equal("export?path=C%3A%5Ca%20b%5Cw.lilmap", requested);

    // Act + Assert: Replacing a file has to be asked for.
    Assert.Equal("export?path=C%3A%5Cw&overwrite=true", await Requested(tools => tools.ExportWorld(@"C:\w", true)));
  }

  /// <summary>
  /// The export is sent as a change, with the header the editor requires; reading is not.
  /// </summary>
  [Fact]
  public async Task OnlyExportWorld_PostsWithHeader()
  {
    // Act + Assert: The editor writes files only for a POST with this header.
    await _tools.ExportWorld(@"C:\w.lilmap");
    Assert.Equal(HttpMethod.Post, _handler.LastMethod);
    Assert.Equal("1", _handler.LastInspectHeader);

    // Act + Assert: Reading stays a plain GET.
    await _tools.Status(CancellationToken.None);
    Assert.Equal(HttpMethod.Get, _handler.LastMethod);
    Assert.Null(_handler.LastInspectHeader);
  }

  /// <summary>
  /// The editor's answer is passed on as it is.
  /// </summary>
  [Fact]
  public async Task Tools_ReturnEditorBody()
  {
    // Arrange: Editor answer.
    _handler.Body = "{\"total\":0}";

    // Act: Any tool.
    string answer = await _tools.Issues();

    // Assert: Answer passed through unchanged.
    Assert.Equal("{\"total\":0}", answer);
  }
}
