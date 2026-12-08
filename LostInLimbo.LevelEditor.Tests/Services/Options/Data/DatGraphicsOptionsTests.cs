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
}
