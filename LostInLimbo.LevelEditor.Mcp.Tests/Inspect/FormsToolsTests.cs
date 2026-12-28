using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="FormsTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class FormsToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly FormsTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public FormsToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new FormsTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Reading the forms changes nothing.
  /// </summary>
  [Fact]
  public async Task Forms_Reads()
  {
    // Act
    string answer = await _tools.Forms();

    // Assert: A plain GET; the editor's answer is passed on.
    Assert.Equal(_handler.Body, answer);
    Assert.Equal((HttpMethod.Get, "forms"), (_handler.LastMethod!, _handler.LastPathAndQuery));
  }

  /// <summary>
  /// Changing the forms sends the given values, and only those.
  /// </summary>
  [Fact]
  public async Task SetForms_PostsWhatIsGiven()
  {
    // Act + Assert: Every value under its own name.
    await _tools.SetForms("a b", 10, true, "Linear", "two", false, "b", "4 x 7 x 3", "t", "s", "z", "m.a, m.b", "yes", true);
    Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
    Assert.Equal("set-forms?seed=a%20b&difficulty=10&manyThemes=true&graphBuilder=Linear&catalog=two&randomSeed=false" +
                 "&startBuilder=b&startSize=4%20x%207%20x%203&startTheme=t&startSubtheme=s&startZone=z&startTags=m.a%2C%20m.b&startGraph=yes&overrideActive=true", _handler.LastPathAndQuery);

    // Act + Assert: What is omitted is not sent.
    await _tools.SetForms(randomSeed: true);
    Assert.Equal("set-forms?randomSeed=true", _handler.LastPathAndQuery);
  }
}
