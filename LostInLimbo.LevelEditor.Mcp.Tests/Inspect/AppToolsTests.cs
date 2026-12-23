using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="AppTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class AppToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly AppTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public AppToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new AppTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// The tools that only read ask their routes, with the arguments given.
  /// </summary>
  [Fact]
  public async Task Reading_GetsItsRoute()
  {
    // Arrange: Each tool with the request expected from it.
    (Func<Task<string>> Call, string Expected)[] cases =
    [
      (() => _tools.Info(), "app-info"),
      (() => _tools.MapFiles(), "map-files"),
      (() => _tools.MapFiles(@"C:\my maps", 5, 10), "map-files?folder=C%3A%5Cmy%20maps&offset=5&limit=10"),
    ];
    foreach ((Func<Task<string>> call, string expected) in cases)
    {
      // Act
      string answer = await call();

      // Assert: A plain GET; the editor's answer is passed on.
      Assert.Equal(_handler.Body, answer);
      Assert.Equal((HttpMethod.Get, expected), (_handler.LastMethod!, _handler.LastPathAndQuery));
    }
  }

  /// <summary>
  /// Restoring the window is sent as a change.
  /// </summary>
  [Fact]
  public async Task RestoreWindow_PostsWithHeader()
  {
    // Act
    await _tools.RestoreWindow();

    // Assert: A POST to its route, with the header.
    Assert.Equal((HttpMethod.Post, "window/restore", "1"),
                 (_handler.LastMethod!, _handler.LastPathAndQuery, _handler.LastInspectHeader));
  }

  /// <summary>
  /// Quitting is sent as a change.
  /// </summary>
  [Fact]
  public async Task Quit_PostsWithHeader()
  {
    // Act
    await _tools.Quit();

    // Assert: A POST to its route, with the header.
    Assert.Equal((HttpMethod.Post, "editor/quit", "1"),
                 (_handler.LastMethod!, _handler.LastPathAndQuery, _handler.LastInspectHeader));
  }
}
