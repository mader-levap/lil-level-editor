using System.Net;
using LostInLimbo.LevelEditor.Mcp.Inspect;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Headless tests for <see cref="ScreenshotTools"/>: the picture arrives unchanged, and anything else is an error.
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

  /// <summary>
  /// The picture comes back byte for byte, as an image of the type the editor names.
  /// </summary>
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

  /// <summary>
  /// When the editor cannot take a picture, the caller learns why.
  /// </summary>
  [Fact]
  public async Task Refusal_TellsTheReason()
  {
    // Arrange: The window is minimized, so the editor refuses.
    _handler.StatusCode = HttpStatusCode.Conflict;
    _handler.Body = "minimized";

    // Act + Assert: The error holds the editor's message.
    McpException exception = await Assert.ThrowsAsync<McpException>(() => _tools.Screenshot());
    Assert.Contains("minimized", exception.Message);
  }

  /// <summary>
  /// An answer that is not a picture is reported as an error.
  /// </summary>
  [Fact]
  public async Task AnswerWithoutPicture_IsAnError()
  {
    // Act + Assert: JSON must not be passed off as a picture.
    await Assert.ThrowsAsync<McpException>(() => _tools.Screenshot());
  }
}
