using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Tests.Services.Options.Data;

/// <summary>
/// Headless tests for <see cref="DatGraphicsOptions"/> (defaults and value limits).
/// </summary>
public sealed class DatGraphicsOptionsTests
{
  /// <summary>The defaults are a windowed 1920×1080 window, as in the GameSettings asset.</summary>
  [Fact]
  public void Default_IsWindowed1920x1080()
  {
    // Arrange: Default options.
    DatGraphicsOptions options = DatGraphicsOptions.Default;

    // Assert: Windowed, 1920×1080.
    Assert.Equal(EnWindowMode.Windowed, options.WindowMode);
    Assert.Equal(1920, options.WindowedWidth);
    Assert.Equal(1080, options.WindowedHeight);
  }

  /// <summary>Sanitized clamps sizes below the minimum and above the maximum.</summary>
  [Fact]
  public void Sanitized_OutOfRangeSize_ClampsToLimits()
  {
    // Arrange: Width below the minimum, height above the maximum.
    var options = new DatGraphicsOptions { WindowedWidth = 100, WindowedHeight = 50000 };

    // Act: Sanitize.
    DatGraphicsOptions sanitized = options.Sanitized();

    // Assert: Clamped to the limits.
    Assert.Equal(DatGraphicsOptions.MinWindowWidth, sanitized.WindowedWidth);
    Assert.Equal(DatGraphicsOptions.MaxWindowSize, sanitized.WindowedHeight);
  }

  /// <summary>Sanitized replaces an undefined window mode with Windowed.</summary>
  [Fact]
  public void Sanitized_UndefinedMode_UsesWindowed()
  {
    // Arrange: A mode value outside the enum.
    var options = new DatGraphicsOptions { WindowMode = (EnWindowMode)42 };

    // Act: Sanitize.
    DatGraphicsOptions sanitized = options.Sanitized();

    // Assert: Windowed.
    Assert.Equal(EnWindowMode.Windowed, sanitized.WindowMode);
  }

  /// <summary>Sanitized leaves valid options unchanged.</summary>
  [Fact]
  public void Sanitized_Valid_Unchanged()
  {
    // Arrange: Valid borderless options.
    var options = new DatGraphicsOptions { WindowMode = EnWindowMode.Borderless, WindowedWidth = 1280, WindowedHeight = 720 };

    // Act: Sanitize.
    DatGraphicsOptions sanitized = options.Sanitized();

    // Assert: Equal to the input.
    Assert.Equal(options, sanitized);
  }

  /// <summary>The default UI scale is Auto (follow Windows' display scale).</summary>
  [Fact]
  public void Default_UiScaleIsAuto()
  {
    // Arrange: Default options.
    DatGraphicsOptions options = DatGraphicsOptions.Default;

    // Assert: Auto.
    Assert.Equal(DatGraphicsOptions.AutoUiScale, options.UiScalePercent);
  }

  /// <summary>Sanitized keeps offered UI scales, maps zero or less to Auto and others to the nearest offered value.</summary>
  [Theory]
  [InlineData(0, 0)]
  [InlineData(-50, 0)]
  [InlineData(125, 125)]
  [InlineData(175, 175)]
  [InlineData(200, 175)]
  [InlineData(130, 125)]
  [InlineData(140, 150)]
  [InlineData(10, 100)]
  [InlineData(900, 175)]
  public void Sanitized_UiScale_SnapsToOffered(int stored, int expected)
  {
    // Arrange: Options with the stored UI scale.
    var options = new DatGraphicsOptions { UiScalePercent = stored };

    // Act: Sanitize.
    DatGraphicsOptions sanitized = options.Sanitized();

    // Assert: Expected offered value.
    Assert.Equal(expected, sanitized.UiScalePercent);
  }

  /// <summary>By default the frame rate is capped at 60, lower without focus, and follows the monitor.</summary>
  [Fact]
  public void Default_FrameRateIsLimited()
  {
    // Arrange: Default options.
    DatGraphicsOptions options = DatGraphicsOptions.Default;

    // Assert: 60 fps, both switches on.
    Assert.Equal(60, options.FpsCap);
    Assert.True(options.LimitOnDefocus, "Limit on defocus should be on by default.");
    Assert.True(options.VSync, "VSync should be on by default.");
  }

  /// <summary>Sanitized keeps offered caps, maps zero or less to "no cap" and others to the nearest offered cap.</summary>
  [Theory]
  [InlineData(0, 0)]
  [InlineData(-60, 0)]
  [InlineData(1, 30)]
  [InlineData(30, 30)]
  [InlineData(50, 60)]
  [InlineData(144, 144)]
  [InlineData(100000, 240)]
  [InlineData(int.MaxValue, 240)]
  public void Sanitized_FpsCap_SnapsToOffered(int stored, int expected)
  {
    // Arrange: Options with the stored cap.
    var options = new DatGraphicsOptions { FpsCap = stored };

    // Act: Sanitize.
    DatGraphicsOptions sanitized = options.Sanitized();

    // Assert: Expected offered value.
    Assert.Equal(expected, sanitized.FpsCap);
  }
}
