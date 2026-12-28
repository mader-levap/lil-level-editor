using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="GenerationTools"/>: every tool sends its command as a POST with the editor's header and
/// parameter names; omitted optional arguments are left out.
/// </summary>
public sealed class GenerationToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly GenerationTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public GenerationToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new GenerationTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Calls a tool, checks that it sent a POST with the header, and returns the requested route and query.
  /// </summary>
  /// <param name="call">Tool call.</param>
  /// <returns>Requested route and query, relative to the base address.</returns>
  private async Task<string> Posted(Func<GenerationTools, Task<string>> call)
  {
    Assert.Equal(_handler.Body, await call(_tools));
    Assert.Equal(HttpMethod.Post, _handler.LastMethod);
    Assert.Equal("1", _handler.LastInspectHeader);
    return _handler.LastPathAndQuery;
  }

  /// <summary>
  /// Each command has its own route, and sends nothing that is not given.
  /// </summary>
  [Fact]
  public async Task WithoutArguments_OnlyTheRoute()
  {
    // Act + Assert: Nothing given means the editor's forms and defaults.
    Assert.Equal("generation/start", await Posted(tools => tools.Start()));
    Assert.Equal("generation/step", await Posted(tools => tools.Step()));
    Assert.Equal("generation/pause", await Posted(tools => tools.Pause()));
    Assert.Equal("generation/stop", await Posted(tools => tools.Stop()));
    Assert.Equal("generation/clear", await Posted(tools => tools.Clear()));
    Assert.Equal("generation/next", await Posted(tools => tools.Next()));
    Assert.Equal("generation/loop?on=false", await Posted(tools => tools.Loop(false)));
  }

  /// <summary>
  /// Every argument reaches the editor under the editor's name for it.
  /// </summary>
  [Fact]
  public async Task AllArguments_ByTheEditorsNames()
  {
    // Arrange: What the map starts with, the same in all.
    const string StartQuery =
      "&startBuilder=b&startSize=4%20x%207%20x%203&startTheme=t&startSubtheme=s&startZone=z&startTags=m.a%2C%20m.b&startGraph=yes&overrideActive=true";

    // Act + Assert: Route and query as the editor reads them, with values escaped.
    Assert.Equal("generation/start?seed=a%20b&difficulty=10&manyThemes=true&graphBuilder=Linear&catalog=two&randomSeed=false&then=pause&afterMs=20&wait=false" + StartQuery,
      await Posted(tools => tools.Start("a b", 10, true, "Linear", "two", false, "pause", 20, false, "b", "4 x 7 x 3", "t", "s", "z", "m.a, m.b", "yes", true)));
    Assert.Equal("generation/step?seed=7&difficulty=0&manyThemes=false&graphBuilder=auto&catalog=one&randomSeed=false&wait=true" + StartQuery,
      await Posted(tools => tools.Step("7", 0, false, "auto", "one", false, true, "b", "4 x 7 x 3", "t", "s", "z", "m.a, m.b", "yes", true)));
    Assert.Equal("generation/start?randomSeed=true", await Posted(tools => tools.Start(randomSeed: true)));
    Assert.Equal("generation/next?wait=false", await Posted(tools => tools.Next(false)));
    Assert.Equal("generation/pause?wait=false", await Posted(tools => tools.Pause(false)));
    Assert.Equal("generation/stop?wait=true", await Posted(tools => tools.Stop(true)));
    Assert.Equal("generation/loop?on=true&seed=1&difficulty=5&manyThemes=true&graphBuilder=Simple&catalog=two" + StartQuery,
      await Posted(tools => tools.Loop(true, "1", 5, true, "Simple", "two", "b", "4 x 7 x 3", "t", "s", "z", "m.a, m.b", "yes", true)));
    Assert.Equal("import?path=C%3A%5Ca%20b%5Cw.lilmap", await Posted(tools => tools.ImportWorld(@"C:\a b\w.lilmap")));
  }
}
