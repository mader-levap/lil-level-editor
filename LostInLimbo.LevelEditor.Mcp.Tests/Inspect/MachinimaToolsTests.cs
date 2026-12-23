using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="MachinimaTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class MachinimaToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly MachinimaTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public MachinimaToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new MachinimaTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Listing the animations changes nothing.
  /// </summary>
  [Fact]
  public async Task List_Reads()
  {
    // Act
    string answer = await _tools.List();

    // Assert: A plain GET; the editor's answer is passed on.
    Assert.Equal(_handler.Body, answer);
    Assert.Equal((HttpMethod.Get, "machinima"), (_handler.LastMethod!, _handler.LastPathAndQuery));
  }

  /// <summary>
  /// Everything that changes the selection, the playback or the files is sent as a change to its own route.
  /// </summary>
  [Fact]
  public async Task Changes_PostTheirRoute()
  {
    // Arrange: Each tool with the request expected from it.
    (Func<Task<string>> Call, string Expected)[] cases =
    [
      (() => _tools.Refresh(), "machinima/refresh"),
      (() => _tools.Select("a b.json"), "machinima/select?file=a%20b.json"),
      (() => _tools.Select(deselect: true), "machinima/select?deselect=true"),
      (() => _tools.Play(), "machinima/play"),
      (() => _tools.Stop(), "machinima/stop"),
      (() => _tools.Delete("a.json"), "machinima/delete?file=a.json"),
    ];
    foreach ((Func<Task<string>> call, string expected) in cases)
    {
      // Act
      await call();

      // Assert: A POST with the header to the route expected.
      Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
      Assert.Equal(expected, _handler.LastPathAndQuery);
    }
  }
}
