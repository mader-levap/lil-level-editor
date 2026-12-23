using System.Net;
using LostInLimbo.LevelEditor.Mcp.Inspect;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="ScreenshotTools"/>.
/// </summary>
public sealed class ScreenshotToolsTests : IDisposable
{
  /// <summary>Fake editor.</summary>
  private readonly FakeHttpHandler _handler = new();

  /// <summary>Client over the fake editor.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>Tools under test.</summary>
  private readonly ScreenshotTools _tools;

  /// <summary>
  /// Creates the tools over a fake editor.
  /// </summary>
  public ScreenshotToolsTests()
  {
    _client = new EditorInspectClient(new Uri("http://localhost:47811/"), _handler);
    _tools = new ScreenshotTools(_client);
  }

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  [Fact]
  public async Task Screenshot_ReturnsThePicture()
  {
    // Arrange: Bytes that are no valid text.
    _handler.Picture = [0x89, 0x50, 0xFF, 0x00, 0xC3];

    // Act
    ContentBlock answer = await _tools.Screenshot(ui: false, maxWidth: 800);

    // Assert: Image content with exactly these bytes.
    ImageContentBlock image = Assert.IsType<ImageContentBlock>(answer);
    Assert.Equal("image/png", image.MimeType);
    Assert.Equal(_handler.Picture, image.DecodedData.ToArray());
    Assert.Equal((HttpMethod.Get, "screenshot?ui=false&maxWidth=800"), (_handler.LastMethod!, _handler.LastPathAndQuery));
  }

  [Fact]
  public async Task Refusal_TellsTheReason()
  {
    // Arrange
    _handler.StatusCode = HttpStatusCode.Conflict;
    _handler.Body = "minimized";

    // Act + Assert
    McpException exception = await Assert.ThrowsAsync<McpException>(() => _tools.Screenshot());
    Assert.Contains("minimized", exception.Message);
  }

  [Fact]
  public async Task AnswerWithoutPicture_IsAnError()
  {
    // Act + Assert: JSON must not be passed off as a picture.
    await Assert.ThrowsAsync<McpException>(() => _tools.Screenshot());
  }
}
