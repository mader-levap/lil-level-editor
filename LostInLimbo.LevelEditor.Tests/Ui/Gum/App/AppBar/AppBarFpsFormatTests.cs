using System;
using System.Globalization;
using LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.AppBar;

/// <summary>
/// Headless tests for <see cref="AppBarFpsFormat"/> (frame rate text in the app bar).
/// </summary>
public sealed class AppBarFpsFormatTests
{
  /// <summary>
  /// Verifies the text of a typical measurement: whole FPS and milliseconds with one decimal.
  /// </summary>
  [Fact]
  public void Format_TypicalValue_ShowsFpsAndFrameTime()
  {
    // Act: Format 60 FPS at 16.667 ms per frame.
    string text = AppBarFpsFormat.Format(60f, TimeSpan.FromMilliseconds(16.667));

    // Assert: Expected text.
    Assert.Equal("60 FPS (16.7 ms)", text);
  }

  /// <summary>
  /// Verifies that the frame rate is rounded to a whole number.
  /// </summary>
  [Fact]
  public void Format_FractionalFps_IsRounded()
  {
    // Act: Format a fractional frame rate.
    string text = AppBarFpsFormat.Format(59.6f, TimeSpan.FromMilliseconds(16.8));

    // Assert: Rounded up to 60.
    Assert.Equal("60 FPS (16.8 ms)", text);
  }

  /// <summary>
  /// Verifies that the text does not depend on the current culture (no decimal comma).
  /// </summary>
  [Fact]
  public void Format_DecimalCommaCulture_UsesInvariantFormat()
  {
    // Arrange: A culture with a decimal comma.
    CultureInfo original = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
    try
    {
      // Act: Format a value with a fractional frame time.
      string text = AppBarFpsFormat.Format(60f, TimeSpan.FromMilliseconds(16.667));

      // Assert: Decimal point, same as invariant culture.
      Assert.Equal("60 FPS (16.7 ms)", text);
    }
    finally
    {
      CultureInfo.CurrentCulture = original;
    }
  }

  /// <summary>
  /// Verifies that invalid frame rates produce the placeholder instead of throwing.
  /// </summary>
  [Theory]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  [InlineData(-1f)]
  public void Format_InvalidFps_ReturnsPlaceholder(float framesPerSecond)
  {
    // Act: Format an invalid frame rate.
    string text = AppBarFpsFormat.Format(framesPerSecond, TimeSpan.FromMilliseconds(16));

    // Assert: Placeholder.
    Assert.Equal(AppBarFpsFormat.Placeholder, text);
  }

  /// <summary>
  /// Verifies that a negative frame time produces the placeholder instead of throwing.
  /// </summary>
  [Fact]
  public void Format_NegativeFrameTime_ReturnsPlaceholder()
  {
    // Act: Format a negative frame time.
    string text = AppBarFpsFormat.Format(60f, TimeSpan.FromMilliseconds(-1));

    // Assert: Placeholder.
    Assert.Equal(AppBarFpsFormat.Placeholder, text);
  }
}
