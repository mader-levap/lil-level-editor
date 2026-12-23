using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.Common;

/// <summary>
/// Headless tests for <see cref="UiScaleMath"/> (UI zoom and labels).
/// </summary>
public sealed class UiScaleMathTests
{
  /// <summary>A large window that never limits the zoom.</summary>
  private static readonly WindowSize LargeWindow = new(3840, 2160);

  /// <summary>Auto uses Windows' display scale.</summary>
  [Theory]
  [InlineData(1f, 1f)]
  [InlineData(1.5f, 1.5f)]
  [InlineData(1.75f, 1.75f)]
  public void Effective_Auto_UsesDisplayScale(float displayScale, float expected)
  {
    // Act: Zoom for Auto.
    float zoom = UiScaleMath.Effective(DatGraphicsOptions.AutoUiScale, displayScale, LargeWindow);

    // Assert: Display scale.
    Assert.Equal(expected, zoom, 3);
  }

  /// <summary>Auto keeps a broken or out-of-range display scale between 1 and 1.75.</summary>
  [Theory]
  [InlineData(0.5f, 1f)]
  [InlineData(float.NaN, 1f)]
  [InlineData(2f, 1.75f)]
  [InlineData(5f, 1.75f)]
  public void Effective_AutoOutOfRange_IsClamped(float displayScale, float expected)
  {
    // Arrange: A window big enough for any zoom.
    var window = new WindowSize(7680, 4320);

    // Act: Zoom for Auto.
    float zoom = UiScaleMath.Effective(DatGraphicsOptions.AutoUiScale, displayScale, window);

    // Assert: Clamped.
    Assert.Equal(expected, zoom, 3);
  }

  /// <summary>A fixed percentage ignores the display scale.</summary>
  [Fact]
  public void Effective_FixedPercent_IgnoresDisplayScale()
  {
    // Act: 125 % on a 150 % monitor.
    float zoom = UiScaleMath.Effective(125, 1.5f, LargeWindow);

    // Assert: 1.25.
    Assert.Equal(1.25f, zoom, 3);
  }

  /// <summary>
  /// The zoom is limited so the canvas stays at least the minimum canvas size, and is never below 1 or above the maximum scale.
  /// </summary>
  [Theory]
  [InlineData(1280, 720, 175, 1.3333f)]
  [InlineData(1920, 1080, 175, 1.75f)]
  [InlineData(3840, 2160, 200, 1.75f)]
  [InlineData(800, 400, 150, 1f)]
  public void Effective_SmallWindow_LimitsZoom(int width, int height, int percent, float expected)
  {
    // Act: Zoom for the window.
    float zoom = UiScaleMath.Effective(percent, 1f, new WindowSize(width, height));

    // Assert: Limited zoom.
    Assert.Equal(expected, zoom, 3);
  }

  /// <summary>Labels: Auto shows the display scale, others the percentage.</summary>
  [Theory]
  [InlineData(0, 1.5f, "Auto (150%)")]
  [InlineData(0, 1f, "Auto (100%)")]
  [InlineData(125, 1.5f, "125%")]
  public void Label_FormatsChoice(int percent, float displayScale, string expected)
  {
    // Act: Label.
    string label = UiScaleMath.Label(percent, displayScale);

    // Assert: Expected text.
    Assert.Equal(expected, label);
  }

  /// <summary>
  /// The Auto label shows the scale <see cref="UiScaleMath.Effective"/> really requests: a non-finite display scale
  /// shows 100 % (not "NaN%"), and a scale outside the supported range shows its clamped value.
  /// </summary>
  /// <param name="displayScale">Display scale reported by the system.</param>
  /// <param name="expected">Expected label.</param>
  [Theory]
  [InlineData(float.NaN, "Auto (100%)")]
  [InlineData(float.PositiveInfinity, "Auto (100%)")]
  [InlineData(0.75f, "Auto (100%)")]
  public void Label_AutoWithUnusableDisplayScale_ShowsRequestedScale(float displayScale, string expected)
  {
    // Act
    string label = UiScaleMath.Label(DatGraphicsOptions.AutoUiScale, displayScale);

    // Assert: The scale that is really requested.
    Assert.Equal(expected, label);
  }
}
