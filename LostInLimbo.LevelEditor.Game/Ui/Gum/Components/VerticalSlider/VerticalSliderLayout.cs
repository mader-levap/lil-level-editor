using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.VerticalSlider;

/// <summary>
/// Where the steps of a vertical slider lie: one line per whole number, the highest at the top. Engine-free.
/// </summary>
/// <remarks>Heights are pixels below the line of the highest number.</remarks>
public sealed record VerticalSliderLayout
{
  /// <summary>Greatest distance of two steps, pixels: a slider with few steps gets short instead of stretched.</summary>
  public const float MaxStepDistance = 40;

  /// <summary>Smallest distance of two written numbers, pixels.</summary>
  public const float MinTextDistance = 18;

  /// <summary>Smallest distance of two lines, pixels; closer ones would run together.</summary>
  public const float MinLineDistance = 3;

  /// <summary>Numbers of steps from line to line and from text to text: these, and these times 10, 100 and so on.</summary>
  private static readonly int[] RoundSteps = [1, 2, 5];

  /// <summary>
  /// Fits a slider into a space.
  /// </summary>
  /// <param name="minimum">Lowest number.</param>
  /// <param name="maximum">Highest number; at least <paramref name="minimum"/>.</param>
  /// <param name="availableLength">Space from the highest to the lowest line, pixels. Nothing or less gives a slider without length.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is below <paramref name="minimum"/>.</exception>
  public VerticalSliderLayout(int minimum, int maximum, float availableLength)
  {
    if (maximum < minimum) throw new ArgumentOutOfRangeException(nameof(maximum), maximum, $"The highest number is below the lowest, {minimum}.");
    Minimum = minimum;
    Maximum = maximum;
    float steps = (float)maximum - minimum;
    float length = float.IsFinite(availableLength) ? MathF.Max(availableLength, 0.0f) : 0.0f;
    StepDistance = steps > 0.0f ? MathF.Min(length / steps, MaxStepDistance) : 0.0f;
    Length = StepDistance * steps;
  }

  /// <summary>Lowest number.</summary>
  public int Minimum { get; }

  /// <summary>Highest number.</summary>
  public int Maximum { get; }

  /// <summary>Distance of two steps, pixels.</summary>
  public float StepDistance { get; }

  /// <summary>Distance of the highest and the lowest number, pixels.</summary>
  public float Length { get; }

  /// <summary>
  /// Gets where a number is.
  /// </summary>
  /// <param name="value">Number; one outside the slider counts as its nearest end.</param>
  /// <returns>Height, pixels.</returns>
  public float PositionOf(int value) => ((float)Maximum - Math.Clamp(value, Minimum, Maximum)) * StepDistance;

  /// <summary>
  /// Gets the number nearest to a height.
  /// </summary>
  /// <param name="position">Height, pixels; may lie beyond the ends.</param>
  /// <returns>A number of the slider.</returns>
  public int ValueAt(float position)
  {
    if (StepDistance <= 0.0f || !float.IsFinite(position)) return Maximum;
    double steps = Math.Round(Math.Clamp(position, 0.0f, Length) / (double)StepDistance, MidpointRounding.AwayFromZero);
    return (int)Math.Clamp(Maximum - steps, Minimum, Maximum);
  }

  /// <summary>
  /// Gets the numbers that have a line: all, or every second, fifth, tenth and so on when these would be too close.
  /// </summary>
  /// <returns>Numbers, from the highest down; both ends always have one.</returns>
  public IReadOnlyList<int> Lines()
  {
    var lines = new List<int> { Maximum };
    if (Maximum == Minimum) return lines;
    foreach (int value in Multiples(MinLineDistance))
    {
      if (IsFarFrom(value, lines, MinLineDistance) && MathF.Abs(PositionOf(value) - Length) >= MinLineDistance) lines.Add(value);
    }
    lines.Add(Minimum);
    return lines;
  }

  /// <summary>
  /// Gets the numbers that are written: the current one, the highest, and as many round ones as there is space for.
  /// </summary>
  /// <param name="current">Current number, which always is written; the others give way to it.</param>
  /// <returns>Numbers, the current one first.</returns>
  public IReadOnlyList<int> Texts(int current)
  {
    var texts = new List<int> { Math.Clamp(current, Minimum, Maximum) };
    if (IsFarFrom(Maximum, texts, MinTextDistance)) texts.Add(Maximum);
    foreach (int value in Multiples(MinTextDistance))
    {
      if (IsFarFrom(value, texts, MinTextDistance)) texts.Add(value);
    }
    return texts;
  }

  /// <summary>Gets all multiples of the smallest round number of steps that keeps a distance, from the highest down.</summary>
  private IEnumerable<int> Multiples(float distance)
  {
    if (StepDistance <= 0.0f) yield break;
    long step = RoundStep(distance);
    for (long value = (long)Math.Floor(Maximum / (double)step) * step; value >= Minimum; value -= step) yield return (int)value;
  }

  /// <summary>Gets the smallest of 1, 2, 5, 10, 20 … steps that are at least a distance long.</summary>
  private long RoundStep(float distance)
  {
    for (long factor = 1; ; factor *= 10)
    {
      foreach (int step in RoundSteps)
      {
        // More steps than there are is far enough in any case.
        if (step * factor * (double)StepDistance >= distance || step * factor > (long)Maximum - Minimum) return step * factor;
      }
    }
  }

  /// <summary>Whether a number keeps a distance from others.</summary>
  private bool IsFarFrom(int value, List<int> others, float distance)
  {
    float position = PositionOf(value);
    return others.TrueForAll(other => MathF.Abs(PositionOf(other) - position) >= distance);
  }
}
