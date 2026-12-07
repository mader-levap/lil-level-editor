using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="WireBoxEdges"/>.
/// </summary>
public sealed class WireBoxEdgesTests
{
  /// <summary>Edges of a box.</summary>
  private const int EdgeCount = 12;

  /// <summary>
  /// The unit cube has 12 distinct edges, each 1 m long along one axis, with every end on a corner.
  /// </summary>
  [Fact]
  public void UnitCube_TwelveDistinctAxisAlignedUnitEdges()
  {
    // Act: The edge list.
    IReadOnlyList<Vector3> points = WireBoxEdges.UnitCube;

    // Assert: Two points per edge.
    Assert.Equal(EdgeCount * 2, points.Count);

    var edges = new HashSet<(Vector3, Vector3)>();
    for (int index = 0; index < points.Count; index += 2)
    {
      Vector3 start = points[index];
      Vector3 end = points[index + 1];

      // Assert: Every end is a corner (±0.5 on each axis).
      foreach (Vector3 point in new[] { start, end })
      {
        Assert.Equal(0.5f, Math.Abs(point.X));
        Assert.Equal(0.5f, Math.Abs(point.Y));
        Assert.Equal(0.5f, Math.Abs(point.Z));
      }

      // Assert: Length 1, along exactly one axis.
      Vector3 delta = end - start;
      Assert.Equal(1.0f, delta.Length(), 5);
      int axesChanged = (delta.X != 0 ? 1 : 0) + (delta.Y != 0 ? 1 : 0) + (delta.Z != 0 ? 1 : 0);
      Assert.Equal(1, axesChanged);

      // Edges compared without direction.
      edges.Add(start.X + start.Y + start.Z <= end.X + end.Y + end.Z ? (start, end) : (end, start));
    }

    // Assert: No edge twice.
    Assert.Equal(EdgeCount, edges.Count);
  }
}
