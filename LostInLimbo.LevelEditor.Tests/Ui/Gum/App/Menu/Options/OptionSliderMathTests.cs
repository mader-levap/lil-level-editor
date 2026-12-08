using System.Globalization;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Menu.Options;

/// <summary>
/// Headless tests for <see cref="OptionSliderMath"/> (snapping and formatting of option slider values).
/// </summary>
public sealed class OptionSliderMathTests
{
  /// <summary>Range and step of the mouse sensitivity sliders.</summary>
  private const float Minimum = 0.25f, Maximum = 2f, Step = 0.05f;

  /// <summary>A value between steps snaps to the nearest step.</summary>
  [Theory]
  [InlineData(1.02, 1.00f)]
  [InlineData(1.03, 1.05f)]
  [InlineData(0.30000001, 0.30f)]
  public void Snap_BetweenSteps_RoundsToNearestStep(double value, float expected)
  {
    // Act: Snap.
    float snapped = OptionSliderMath.Snap(value, Minimum, Maximum, Step);

    // Assert: Nearest step, without float noise.
    Assert.Equal(expected, snapped);
  }

  /// <summary>Values outside the range are clamped; non-finite values give the minimum.</summary>
  [Theory]
  [InlineData(-5.0, Minimum)]
  [InlineData(10.0, Maximum)]
  [InlineData(double.NaN, Minimum)]
  public void Snap_OutOfRangeOrNonFinite_Clamps(double value, float expected)
  {
    // Act: Snap.
    float snapped = OptionSliderMath.Snap(value, Minimum, Maximum, Step);

    // Assert: Inside the range.
    Assert.Equal(expected, snapped);
  }

  /// <summary>An invalid step or range is rejected.</summary>
  [Fact]
  public void Snap_InvalidArguments_Throw()
  {
    // Act + Assert: Zero step and inverted range are rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => OptionSliderMath.Snap(1, Minimum, Maximum, 0f));
    Assert.Throws<ArgumentOutOfRangeException>(() => OptionSliderMath.Snap(1, Maximum, Minimum, Step));
  }

  /// <summary>Values are formatted with two decimals and a dot, whatever the current culture.</summary>
  [Fact]
  public void Format_AnyCulture_TwoDecimalsWithDot()
  {
    // Arrange: A culture that uses a decimal comma.
    CultureInfo previous = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = new CultureInfo("pl-PL");
    try
    {
      // Act: Format.
      string text = OptionSliderMath.Format(1.25f);

      // Assert: Invariant format.
      Assert.Equal("1.25", text);
    }
    finally
    {
      CultureInfo.CurrentCulture = previous;
    }
  }
}
