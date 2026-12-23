using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Extra.Screenshot;
using SkiaSharp;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectScreenshot"/> with a fake source of frames.
/// </summary>
public sealed class InspectScreenshotTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler; it soon gives up waiting for a frame.
  /// </summary>
  public InspectScreenshotTests()
  {
    _actions = new InspectActions(new InspectScreenshot(_editor.Gate, _editor.Host, frameTimeout: TimeSpan.FromMilliseconds(50)));
  }

  [Theory]
  [InlineData(null, null, true, 1600)]
  [InlineData("false", "200", false, 200)]
  public async Task Picture_AsAskedFor(string? ui, string? maxWidth, bool expectedUi, int expectedWidth)
  {
    // Arrange
    var parameters = new List<(string, string)>();
    if (ui != null) parameters.Add(("ui", ui));
    if (maxWidth != null) parameters.Add(("maxWidth", maxWidth));

    // Act
    InspectResponse answer = await _editor.Send(_actions, "screenshot", [.. parameters]);

    // Assert: A picture, not JSON.
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    using SKBitmap picture = SKBitmap.Decode(answer.Png);
    Assert.Equal(expectedWidth, picture.Width);
    Assert.Equal([expectedUi], _editor.Screenshots.Requests);
  }

  [Theory]
  [InlineData("99")]
  [InlineData("7681")]
  [InlineData("wide")]
  public async Task BadMaxWidth_IsBadRequest(string maxWidth)
  {
    // Act + Assert
    Assert.Equal(InspectResponse.BadRequest, (await _editor.Send(_actions, "screenshot", ("maxWidth", maxWidth))).StatusCode);
    Assert.Empty(_editor.Screenshots.Requests);
  }

  [Fact]
  public async Task Minimized_IsConflict()
  {
    // Arrange
    _editor.Screenshots.IsMinimized = true;

    // Act
    InspectResponse answer = await _editor.Send(_actions, "screenshot");

    // Assert: Told at once, without waiting for a frame.
    Assert.Equal(InspectResponse.Conflict, answer.StatusCode);
    Assert.Contains("minimized", answer.Json);
    Assert.Empty(_editor.Screenshots.Requests);
  }

  [Fact]
  public async Task NothingDrawn_GivesUp()
  {
    // Arrange
    _editor.Screenshots.Draws = false;

    // Act + Assert
    Assert.Equal(InspectResponse.Unavailable, (await _editor.Send(_actions, "screenshot")).StatusCode);
  }

  [Fact]
  public async Task ModalOrMachinima_DoesNotMatter()
  {
    // Arrange
    _editor.IsModalOpen = true;
    _editor.IsPlaying = true;

    // Act + Assert
    Assert.Equal(InspectResponse.Ok, (await _editor.Send(_actions, "screenshot")).StatusCode);
  }
}
