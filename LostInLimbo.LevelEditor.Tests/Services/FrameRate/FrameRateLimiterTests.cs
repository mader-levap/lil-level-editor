using LostInLimbo.LevelEditor.Services.FrameRate;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Options.Data;
using Stride.Core;

namespace LostInLimbo.LevelEditor.Tests.Services.FrameRate;

/// <summary>
/// Headless tests for <see cref="FrameRateLimiter"/>, with Stride's throttlers but without a game.
/// </summary>
public sealed class FrameRateLimiterTests
{
  /// <summary>Allowed rounding of a frame time, in milliseconds.</summary>
  private const double Tolerance = 0.01;

  /// <summary>Stride's limiter of the window in use; starts with a value no option gives.</summary>
  private readonly ThreadThrottler _foreground = new(7);

  /// <summary>Stride's limiter of a minimized window; starts with a value the limiter does not use.</summary>
  private readonly ThreadThrottler _background = new(7);

  /// <summary>Options service the limiter follows.</summary>
  private readonly OptionsService _options = new();

  /// <summary>Last value passed for the limit without focus; null while none was.</summary>
  private bool? _limitOnDefocus;

  /// <summary>Last value passed for VSync; null while none was.</summary>
  private bool? _vSync;

  /// <summary>Every offered cap gives its frame time at start; "no cap" gives none.</summary>
  [Fact]
  public void Create_EachOfferedCap_SetsFrameTime()
  {
    foreach (int cap in DatGraphicsOptions.FpsCapChoices)
    {
      // Act: Start with the cap.
      using FrameRateLimiter limiter = Create(new DatGraphicsOptions { FpsCap = cap });

      // Assert: One second divided by the cap, or no waiting.
      double expected = cap == 0 ? 0 : 1000.0 / cap;
      double actual = _foreground.MinimumElapsedTime.TotalMilliseconds;
      Assert.True(Math.Abs(expected - actual) < Tolerance, $"Cap {cap}: expected {expected} ms, got {actual} ms.");
    }
  }

  /// <summary>A minimized window is limited to 15 frames per second, whatever the options.</summary>
  [Fact]
  public void Create_NoLimits_BackgroundStaysLimited()
  {
    // Act: Start without any limit.
    using FrameRateLimiter limiter = Create(new DatGraphicsOptions { FpsCap = 0, LimitOnDefocus = false, VSync = false });

    // Assert: 15 frames per second.
    Assert.True(Math.Abs(1000.0 / 15 - _background.MinimumElapsedTime.TotalMilliseconds) < Tolerance, "Minimized window is not limited to 15 fps.");
  }

  /// <summary>The focus limit and VSync are passed on, each on its own.</summary>
  [Theory]
  [InlineData(true, false)]
  [InlineData(false, true)]
  public void Create_Switches_PassedOn(bool limitOnDefocus, bool vSync)
  {
    // Act: Start with the two switches set differently.
    using FrameRateLimiter limiter = Create(new DatGraphicsOptions { LimitOnDefocus = limitOnDefocus, VSync = vSync });

    // Assert: Each arrived at its own setter.
    Assert.True(_limitOnDefocus == limitOnDefocus, "Limit on defocus was not passed on.");
    Assert.True(_vSync == vSync, "VSync was not passed on.");
  }

  /// <summary>Options applied later take effect at once.</summary>
  [Fact]
  public void OptionsApplied_Change_TakesEffect()
  {
    // Arrange: Running with the defaults.
    using FrameRateLimiter limiter = Create(DatGraphicsOptions.Default);

    // Act: Apply other options.
    Apply(new DatGraphicsOptions { FpsCap = 30, LimitOnDefocus = false, VSync = false });

    // Assert: All three changed.
    Assert.True(Math.Abs(1000.0 / 30 - _foreground.MinimumElapsedTime.TotalMilliseconds) < Tolerance, "Cap was not applied.");
    Assert.False(_limitOnDefocus, "Limit on defocus was not applied.");
    Assert.False(_vSync, "VSync was not applied.");
  }

  /// <summary>After disposing, applied options change nothing; disposing twice is fine.</summary>
  [Fact]
  public void Dispose_LaterOptions_Ignored()
  {
    // Arrange: A disposed limiter that ran without a cap.
    FrameRateLimiter limiter = Create(new DatGraphicsOptions { FpsCap = 0 });
    limiter.Dispose();
    limiter.Dispose();

    // Act: Apply a cap.
    Apply(new DatGraphicsOptions { FpsCap = 30, VSync = false });

    // Assert: Nothing changed.
    Assert.Equal(TimeSpan.Zero, _foreground.MinimumElapsedTime);
    Assert.True(_vSync, "VSync changed after disposing.");
  }

  /// <summary>
  /// Creates a limiter on this test's throttlers and options service.
  /// </summary>
  /// <param name="graphics">Options to start with.</param>
  /// <returns>Limiter.</returns>
  private FrameRateLimiter Create(DatGraphicsOptions graphics) =>
    new(_options, graphics, _foreground, _background, value => _limitOnDefocus = value, value => _vSync = value);

  /// <summary>
  /// Applies graphics options through the options service, as the Options panel does.
  /// </summary>
  /// <param name="graphics">Graphics options.</param>
  private void Apply(DatGraphicsOptions graphics) => _options.Apply(DatOptions.Default with { Graphics = graphics });
}
