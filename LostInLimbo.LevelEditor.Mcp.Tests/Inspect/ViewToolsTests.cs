using LostInLimbo.LevelEditor.Mcp.Inspect;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="ViewTools"/>: route, parameter names and HTTP method of each tool.
/// </summary>
public sealed class ViewToolsTests : IDisposable
{
  /// <summary>Fake editor that records the requests.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly ViewTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public ViewToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new ViewTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Reading what the 3D view shows changes nothing.
  /// </summary>
  [Fact]
  public async Task View_Reads()
  {
    // Act
    string answer = await _tools.View();

    // Assert: A plain GET; the editor's answer is passed on.
    Assert.Equal(_handler.Body, answer);
    Assert.Equal((HttpMethod.Get, "view"), (_handler.LastMethod!, _handler.LastPathAndQuery));
  }

  /// <summary>
  /// Changing what the 3D view shows sends the given values, and only those.
  /// </summary>
  [Fact]
  public async Task SetView_PostsWhatIsGiven()
  {
    // Act + Assert: Every value under its own name.
    await _tools.SetView(true, false, true, false, true, false, "Boxes", true, false, false, true, false, "Bloodbox", "-2", false, 0.25f, 1.0f, "veins", "Wear", 0.5f, 3.0f, 2.0f);
    Assert.Equal((HttpMethod.Post, "1"), (_handler.LastMethod!, _handler.LastInspectHeader));
    Assert.Equal("set-view?debugOverlay=true&chunkBorders=false&areas=true&reservations=false&collisions=true&pois=false&realizer=Boxes" +
                 "&screenSpaceAo=true&lensFlare=false&nearLampShadowsFirst=false&lightProfiles=true&skyLightProbe=false&sceneLighting=Bloodbox&height=-2&wearFromLevel=false&wear=0.25&corruption=1&corruptionSet=veins&debugUv=Wear&wearUnevenness=0.5&wearScaleWalls=3&wearScaleModels=2",
                 _handler.LastPathAndQuery);

    // Act + Assert: What is omitted is not sent.
    await _tools.SetView(sceneLighting: "Daylight");
    Assert.Equal("set-view?sceneLighting=Daylight", _handler.LastPathAndQuery);
  }
}
