using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="StatusLogTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class StatusLogToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly StatusLogTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public StatusLogToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new StatusLogTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Reading the log changes nothing, and a page can be chosen.
  /// </summary>
  [Fact]
  public async Task Read_ReadsAPage()
  {
    // Act + Assert: A plain GET; the editor's answer is passed on.
    Assert.Equal(_handler.Body, await _tools.Read());
    Assert.Equal((HttpMethod.Get, "status-log"), (_handler.LastMethod!, _handler.LastPathAndQuery));

    // Act + Assert: The given page is asked for.
    await _tools.Read(20, 10);
    Assert.Equal("status-log?offset=20&limit=10", _handler.LastPathAndQuery);
  }

  /// <summary>
  /// Clearing the log is sent as a change.
  /// </summary>
  [Fact]
  public async Task Clear_Posts()
  {
    // Act
    await _tools.Clear();

    // Assert: A POST to its route, with the header.
    Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
    Assert.Equal("status-log/clear", _handler.LastPathAndQuery);
  }
}
