using LostInLimbo.LevelEditor.Ui.Gum.Components.VerticalSlider;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.Components.VerticalSlider;

/// <summary>
/// Headless tests for <see cref="VerticalSliderLayout"/>.
/// </summary>
public sealed class VerticalSliderLayoutTests
{
  /// <summary>
  /// Few steps make a short slider; many share the space.
  /// </summary>
  /// <param name="minimum">Lowest number.</param>
  /// <param name="maximum">Highest number.</param>
  /// <param name="space">Space, pixels.</param>
  /// <param name="distance">Distance of two steps.</param>
  /// <param name="length">Length.</param>
  [Theory]
  [InlineData(1, 4, 1000.0f, 40.0f, 120.0f)]
  [InlineData(-5, 95, 1000.0f, 10.0f, 1000.0f)]
  [InlineData(3, 3, 1000.0f, 0.0f, 0.0f)]
  [InlineData(1, 4, 0.0f, 0.0f, 0.0f)]
  [InlineData(1, 4, -50.0f, 0.0f, 0.0f)]
  [InlineData(1, 4, float.NaN, 0.0f, 0.0f)]
  public void Create_FitsSpace(int minimum, int maximum, float space, float distance, float length)
  {
    // Act
    var layout = new VerticalSliderLayout(minimum, maximum, space);

    // Assert
    Assert.Equal((distance, length), (layout.StepDistance, layout.Length));
  }

  /// <summary>
  /// Every number is found again at its place, and up to half a step beside it. The highest is at the top.
  /// </summary>
  /// <param name="minimum">Lowest number.</param>
  /// <param name="maximum">Highest number.</param>
  /// <param name="space">Space, pixels.</param>
  [Theory]
  [InlineData(1, 4, 600.0f)]
  [InlineData(-12, 30, 600.0f)]
  [InlineData(0, 900, 500.0f)]
  public void ValueAt_FindsEveryNumber(int minimum, int maximum, float space)
  {
    // Arrange
    var layout = new VerticalSliderLayout(minimum, maximum, space);

    // Act + Assert
    Assert.Equal((0.0f, layout.Length), (layout.PositionOf(maximum), layout.PositionOf(minimum)));
    foreach (float beside in new[] { -0.45f, 0.0f, 0.45f })
    {
      Assert.All(Enumerable.Range(minimum, maximum - minimum + 1),
                 value => Assert.Equal(value, layout.ValueAt(layout.PositionOf(value) + beside * layout.StepDistance)));
    }
  }

  /// <summary>
  /// Beyond the ends lie the ends. A slider without length has only its highest number.
  /// </summary>
  [Fact]
  public void ValueAt_BeyondEnds_IsEnd()
  {
    // Arrange
    var layout = new VerticalSliderLayout(-2, 6, 400.0f);
    var flat = new VerticalSliderLayout(-2, 6, 0.0f);

    // Act + Assert
    Assert.Equal((6, -2), (layout.ValueAt(-1e9f), layout.ValueAt(1e9f)));
    Assert.Equal((0.0f, layout.Length), (layout.PositionOf(99), layout.PositionOf(-99)));
    Assert.Equal((6, 6), (flat.ValueAt(100.0f), layout.ValueAt(float.NaN)));
  }

  /// <summary>
  /// With enough space each number has a line; with too little, only round ones and the ends.
  /// </summary>
  [Fact]
  public void Lines_OnePerNumberWhileTheyFit()
  {
    // Act
    IReadOnlyList<int> all = new VerticalSliderLayout(-3, 5, 400.0f).Lines(), few = new VerticalSliderLayout(-3, 996, 999.0f).Lines();

    // Assert: 1 pixel per step needs every fifth, as every second is less than 3 pixels apart.
    Assert.Equal(Enumerable.Range(-3, 9).Reverse(), all);
    Assert.Equal((996, -3), (few[0], few[^1]));
    Assert.All(few.Skip(1).SkipLast(1), value => Assert.Equal(0, value % 5));
    Assert.Equal(few.Distinct().OrderDescending(), few);
  }

  /// <summary>
  /// Every, every second, every fifth and every tenth number is written, as space allows.
  /// </summary>
  /// <param name="space">Space for 100 steps, pixels.</param>
  /// <param name="every">Distance of written numbers.</param>
  [Theory]
  [InlineData(2000.0f, 1)]
  [InlineData(1000.0f, 2)]
  [InlineData(500.0f, 5)]
  [InlineData(200.0f, 10)]
  public void Texts_RoundNumbers(float space, int every)
  {
    // Arrange: The current number is the highest, so nothing gives way.
    var layout = new VerticalSliderLayout(-50, 50, space);

    // Act + Assert
    Assert.Equal(Enumerable.Range(-50, 101).Where(value => value % every == 0).Reverse(), layout.Texts(50));
  }

  /// <summary>
  /// The current number is always written, and no two texts overlap, at any size of the window.
  /// </summary>
  [Fact]
  public void Texts_CurrentAlwaysThere_NoneOverlap()
  {
    foreach (float space in new[] { 0.0f, 5.0f, 30.0f, 170.0f, 640.0f, 3000.0f })
    {
      var layout = new VerticalSliderLayout(-7, 60, space);
      for (int current = -7; current <= 60; current++)
      {
        // Act
        IReadOnlyList<int> texts = layout.Texts(current);

        // Assert
        Assert.Equal(current, texts[0]);
        float[] positions = [.. texts.Select(layout.PositionOf).Order()];
        Assert.All(positions.Zip(positions.Skip(1)), pair => Assert.True(pair.Second - pair.First >= VerticalSliderLayout.MinTextDistance - 1e-3f,
                                                                          $"Texts overlap at {pair} with space {space} and {current}."));
      }
    }
  }

  /// <summary>
  /// The greatest possible range works: it can only come from broken data, and must not hang or overflow.
  /// </summary>
  [Fact]
  public void HugeRange_Works()
  {
    // Arrange
    var layout = new VerticalSliderLayout(int.MinValue, int.MaxValue, 500.0f);

    // Act + Assert
    Assert.InRange(layout.Lines().Count, 2, 200);
    Assert.InRange(layout.Texts(0).Count, 2, 50);
    Assert.Equal((int.MaxValue, int.MinValue), (layout.ValueAt(0.0f), layout.ValueAt(500.0f)));
  }

  /// <summary>
  /// The ends must be in order.
  /// </summary>
  [Fact]
  public void Create_MaximumBelowMinimum_Throws() => Assert.Throws<ArgumentOutOfRangeException>(() => new VerticalSliderLayout(2, 1, 100.0f));
}
