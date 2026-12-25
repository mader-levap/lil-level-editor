using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="CameraTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class CameraToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly CameraTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public CameraToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new CameraTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Placing the camera sends the given values, and only those.
  /// </summary>
  [Fact]
  public async Task SetCamera_PostsWhatIsGiven()
  {
    // Act + Assert: Every value under its own name (commas are compared unescaped).
    await _tools.SetCamera("1,2,3.5", "4,5,6", 90.5f, -35, "stride");
    Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
    Assert.Equal("set-camera?position=1,2,3.5&lookAt=4,5,6&yaw=90.5&pitch=-35&coordinates=stride", Uri.UnescapeDataString(_handler.LastPathAndQuery!));

    // Act + Assert: What is omitted is not sent.
    await _tools.SetCamera(yaw: 0);
    Assert.Equal("set-camera?yaw=0", _handler.LastPathAndQuery);
  }

  /// <summary>
  /// Asking for views only reads, and sends the given values, and only those.
  /// </summary>
  [Fact]
  public async Task Views_GetsWhatIsGiven()
  {
    // Act + Assert: Every value under its own name, without the header for changes.
    await _tools.Views("openings", 12, 5);
    Assert.Equal((HttpMethod.Get, null), (_handler.LastMethod!, _handler.LastInspectHeader));
    Assert.Equal("camera/views?kind=openings&id=12&limit=5", _handler.LastPathAndQuery);

    // Act + Assert: What is omitted is not sent.
    await _tools.Views("entities", 3);
    Assert.Equal("camera/views?kind=entities&id=3", _handler.LastPathAndQuery);
  }

  /// <summary>
  /// Framing sends the given values, and only those.
  /// </summary>
  [Fact]
  public async Task Frame_PostsWhatIsGiven()
  {
    // Act + Assert: Every value under its own name (commas are compared unescaped).
    await _tools.Frame("areas", 3, "1,2,3,4,5,6", 45, -90);
    Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
    Assert.Equal("camera/frame?kind=areas&id=3&box=1,2,3,4,5,6&yaw=45&pitch=-90", Uri.UnescapeDataString(_handler.LastPathAndQuery!));

    // Act + Assert: Without anything: the whole level.
    await _tools.Frame();
    Assert.Equal("camera/frame", _handler.LastPathAndQuery);
  }
}
