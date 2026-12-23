using System;
using System.Globalization;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// Pure helpers for option sliders: snapping values to the slider step and formatting them.
/// Engine-free, so they are unit-testable.
/// </summary>
public static class OptionSliderMath
{
  /// <summary>Format of slider values: two decimals.</summary>
  private const string ValueFormat = "0.00";

  /// <summary>
  /// Clamps a value into a range and rounds it to the nearest step counted from the minimum.
  /// </summary>
  /// <param name="value">Value to snap.</param>
  /// <param name="minimum">Lowest allowed value.</param>
  /// <param name="maximum">Highest allowed value; not below <paramref name="minimum"/>.</param>
  /// <param name="step">Step; positive.</param>
  /// <returns>Snapped value; <paramref name="minimum"/> when <paramref name="value"/> is not finite.</returns>
  /// <exception cref="ArgumentOutOfRangeException">
  /// <paramref name="step"/> is not positive, or <paramref name="maximum"/> is below <paramref name="minimum"/>.
  /// </exception>
  public static float Snap(double value, float minimum, float maximum, float step)
  {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);
    ArgumentOutOfRangeException.ThrowIfLessThan(maximum, minimum);
    if (!double.IsFinite(value)) return minimum;

    double clamped = Math.Clamp(value, minimum, maximum);
    double steps = Math.Round((clamped - minimum) / step, MidpointRounding.AwayFromZero);

    // Round off the binary noise of minimum + steps * step (0.25 + 1 * 0.05f = 0.3000000007...).
    double snapped = Math.Round(minimum + steps * step, StepDecimals(step));
    return (float)Math.Clamp(snapped, minimum, maximum);
  }

  /// <summary>
  /// Formats a slider value for its value label.
  /// </summary>
  /// <param name="value">Value.</param>
  /// <returns>Text with two decimals and a dot, for example "1.25".</returns>
  public static string Format(float value) => value.ToString(ValueFormat, CultureInfo.InvariantCulture);

  /// <summary>
  /// Gets how many decimals a step needs (0.05 needs 2), so snapped values can be rounded to them.
  /// </summary>
  /// <param name="step">Positive step.</param>
  /// <returns>Number of decimals, at most 6 (float precision).</returns>
  private static int StepDecimals(float step)
  {
    const int maxDecimals = 6;
    decimal remainder = (decimal)step;
    int decimals = 0;
    while (remainder != decimal.Truncate(remainder) && decimals < maxDecimals)
    {
      remainder *= 10;
      decimals++;
    }

    return decimals;
  }
}
