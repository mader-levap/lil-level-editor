using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchEasingFunctions"/>.
/// </summary>
public sealed class MchEasingFunctionsTests
{
  /// <summary>Every curve maps 0 to 0 and 1 to 1, so segments still start and end on their waypoints.</summary>
  [Theory]
  [InlineData(EnMchEasing.Linear)]
  [InlineData(EnMchEasing.EaseIn)]
  [InlineData(EnMchEasing.EaseOut)]
  [InlineData(EnMchEasing.EaseInOut)]
  public void Apply_Endpoints_AreFixed(EnMchEasing easing)
  {
    // Act: Evaluate both ends.
    float start = MchEasingFunctions.Apply(easing, 0f);
    float end = MchEasingFunctions.Apply(easing, 1f);

    // Assert: Ends map to themselves.
    Assert.Equal(0f, start, MchTestHelpers.Tolerance);
    Assert.Equal(1f, end, MchTestHelpers.Tolerance);
  }

  /// <summary>Midpoints follow the cubic curves.</summary>
  [Theory]
  [InlineData(EnMchEasing.Linear, 0.5f)]
  [InlineData(EnMchEasing.EaseIn, 0.125f)]
  [InlineData(EnMchEasing.EaseOut, 0.875f)]
  [InlineData(EnMchEasing.EaseInOut, 0.5f)]
  public void Apply_Midpoint_MatchesCurve(EnMchEasing easing, float expected)
  {
    // Act: Evaluate the middle of the segment.
    float value = MchEasingFunctions.Apply(easing, 0.5f);

    // Assert: Value is correct.
    Assert.Equal(expected, value, MchTestHelpers.Tolerance);
  }

  /// <summary>Time outside [0, 1] is clamped.</summary>
  [Fact]
  public void Apply_OutOfRange_IsClamped()
  {
    // Act: Evaluate beyond both ends.
    float below = MchEasingFunctions.Apply(EnMchEasing.EaseIn, -1f);
    float above = MchEasingFunctions.Apply(EnMchEasing.EaseIn, 2f);

    // Assert: Clamped to the ends.
    Assert.Equal(0f, below, MchTestHelpers.Tolerance);
    Assert.Equal(1f, above, MchTestHelpers.Tolerance);
  }
}
