using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="AreaOverlayLayout"/> (library (x, y, z) → Stride (x, z, −y)).
/// </summary>
public sealed class AreaOverlayLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>A 4 × 3 × 2 cell box at the origin.</summary>
  private static readonly LilBox Box = new(new LilPoint(0, 0, 0), new LilPoint(4, 3, 2));

  /// <summary>
  /// Asserts that two vectors are equal within <see cref="Tolerance"/>.
  /// </summary>
  /// <param name="expected">Expected vector.</param>
  /// <param name="actual">Actual vector.</param>
  private static void AssertNear(Vector3 expected, Vector3 actual)
  {
    Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");
  }

  /// <summary>
  /// Growth: the margin for rank 0, one step more per rank.
  /// </summary>
  [Fact]
  public void Grow_ByRank_MarginPlusSteps()
  {
    // Act + Assert: Rank 0 and 1.
    Assert.Equal(AreaOverlayLayout.AreaBoundsMargin, AreaOverlayLayout.Grow(0), 5);
    Assert.Equal(AreaOverlayLayout.AreaBoundsMargin + AreaOverlayLayout.AreaRankStep, AreaOverlayLayout.Grow(1), 5);
  }

  /// <summary>
  /// Twelve bars, four along each axis, each as long as the grown box plus one thickness (closed corners), with a
  /// square cross-section of the bar thickness.
  /// </summary>
  [Fact]
  public void Bars_GrownBox_TwelveClosedBars()
  {
    // Arrange: Grown size in Stride axes: library (4, 3, 2) + 2·grow → Stride (x, z, y).
    const float grow = 0.15f;
    float thickness = AreaOverlayLayout.AreaBarThickness;
    var grown = new Vector3(4 + 2 * grow, 2 + 2 * grow, 3 + 2 * grow);

    // Act: The bars.
    IReadOnlyList<LevelBox> bars = AreaOverlayLayout.Bars(Box, grow);

    // Assert: 12 bars; four per Stride axis with the expected scale.
    Assert.Equal(AreaOverlayLayout.BarCount, bars.Count);
    var alongX = new Vector3(grown.X + thickness, thickness, thickness);
    var alongY = new Vector3(thickness, grown.Y + thickness, thickness);
    var alongZ = new Vector3(thickness, thickness, grown.Z + thickness);
    Assert.Equal(4, bars.Count(bar => Vector3.Distance(bar.Scale, alongX) < Tolerance));
    Assert.Equal(4, bars.Count(bar => Vector3.Distance(bar.Scale, alongY) < Tolerance));
    Assert.Equal(4, bars.Count(bar => Vector3.Distance(bar.Scale, alongZ) < Tolerance));
  }

  /// <summary>
  /// Bars lie on the edges of the grown box: their centres span exactly the grown box.
  /// </summary>
  [Fact]
  public void Bars_Centres_SpanGrownBox()
  {
    // Arrange: Grown library box (−0.15..4.15, −0.15..3.15, −0.15..2.15) → Stride x −0.15..4.15,
    // y −0.15..2.15, z −3.15..0.15.
    const float grow = 0.15f;

    // Act: The bars.
    IReadOnlyList<LevelBox> bars = AreaOverlayLayout.Bars(Box, grow);

    // Assert: The bounding box of the bar centres is the grown box.
    var min = new Vector3(bars.Min(bar => bar.Center.X), bars.Min(bar => bar.Center.Y), bars.Min(bar => bar.Center.Z));
    var max = new Vector3(bars.Max(bar => bar.Center.X), bars.Max(bar => bar.Center.Y), bars.Max(bar => bar.Center.Z));
    AssertNear(new Vector3(-0.15f, -0.15f, -3.15f), min);
    AssertNear(new Vector3(4.15f, 2.15f, 0.15f), max);
  }

  /// <summary>
  /// The label anchor is the grown box's top corner at minimum library X and Y.
  /// </summary>
  [Fact]
  public void LabelAnchor_TopMinCorner()
  {
    // Act: Anchor with growth 0.15.
    Vector3 anchor = AreaOverlayLayout.LabelAnchor(Box, 0.15f);

    // Assert: Library (−0.15, −0.15, 2.15) → Stride (−0.15, 2.15, 0.15).
    AssertNear(new Vector3(-0.15f, 2.15f, 0.15f), anchor);
  }
}
