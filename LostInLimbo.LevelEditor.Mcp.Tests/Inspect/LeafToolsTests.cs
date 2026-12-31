using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="LeafTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class LeafToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly LeafTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public LeafToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new LeafTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Listing the leaves only reads.
  /// </summary>
  [Fact]
  public async Task Leaves_Reads()
  {
    // Act
    string answer = await _tools.Leaves(opening: 4, limit: 10);

    // Assert
    Assert.Equal(_handler.Body, answer);
    Assert.Equal((HttpMethod.Get, "leaves?opening=4&limit=10"), (_handler.LastMethod!, _handler.LastPathAndQuery));
    await _tools.Leaves(entity: 9);
    Assert.Equal("leaves?entity=9", _handler.LastPathAndQuery);
  }

  /// <summary>
  /// Opening sends the given values, and only those.
  /// </summary>
  [Fact]
  public async Task SetLeaves_PostsWhatIsGiven()
  {
    // Act + Assert
    await _tools.SetLeaves(0.5f);
    Assert.Equal((HttpMethod.Post, "1", "set-leaves?open=0.5"), (_handler.LastMethod!, _handler.LastInspectHeader, _handler.LastPathAndQuery));
    await _tools.SetLeaves(0, 7, leaf: 2);
    Assert.Equal("set-leaves?open=0&opening=7&leaf=2", _handler.LastPathAndQuery);
    await _tools.SetLeaves(1, entity: 9, leaf: 1);
    Assert.Equal("set-leaves?open=1&entity=9&leaf=1", _handler.LastPathAndQuery);
  }
}
