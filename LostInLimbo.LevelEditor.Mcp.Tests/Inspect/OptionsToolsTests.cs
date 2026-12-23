using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="OptionsTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class OptionsToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly OptionsTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public OptionsToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new OptionsTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Reading the options changes nothing.
  /// </summary>
  [Fact]
  public async Task Options_Reads()
  {
    // Act
    string answer = await _tools.Options();

    // Assert: A plain GET; the editor's answer is passed on.
    Assert.Equal(_handler.Body, answer);
    Assert.Equal((HttpMethod.Get, "options"), (_handler.LastMethod!, _handler.LastPathAndQuery));
  }

  /// <summary>
  /// Changing options sends the given values, and only those, with numbers written the same on every computer.
  /// </summary>
  [Fact]
  public async Task SetOptions_PostsWhatIsGiven()
  {
    // Act + Assert: Every value under its own name, numbers with a point.
    await _tools.SetOptions(0.3f, 1.05f, "Windowed", "1280x720", 0, true, false, 150);
    Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
    Assert.Equal("set-options?mouseSensitivityX=0.3&mouseSensitivityY=1.05&windowMode=Windowed&resolution=1280x720&fpsCap=0" +
                 "&limitOnDefocus=true&vSync=false&uiScale=150", _handler.LastPathAndQuery);

    // Act + Assert: What is omitted is not sent.
    await _tools.SetOptions(vSync: true);
    Assert.Equal("set-options?vSync=true", _handler.LastPathAndQuery);
  }
}
