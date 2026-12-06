using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="AxisCubeSplit"/> on a hand-built cube (4 vertices and 2 triangles per side).
/// </summary>
public sealed class AxisCubeSplitTests
{
  /// <summary>Outward normals of the six sides, Stride local space, in build order.</summary>
  private static readonly Vector3[] SideNormals =
  [
    Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ,
  ];

  /// <summary>
  /// Builds the cube's vertex normals and indices; side s uses vertices 4s..4s+3.
  /// </summary>
  /// <param name="sideOrder">Order in which the sides' triangles are listed.</param>
  /// <returns>Normals and indices.</returns>
  private static (Vector3[] Normals, int[] Indices) Cube(int[] sideOrder)
  {
    var normals = new Vector3[SideNormals.Length * 4];
    for (int side = 0; side < SideNormals.Length; side++)
    {
      for (int corner = 0; corner < 4; corner++) normals[side * 4 + corner] = SideNormals[side];
    }

    var indices = new List<int>();
    foreach (int side in sideOrder)
    {
      int first = side * 4;
      indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
    }
    return (normals, indices.ToArray());
  }

  /// <summary>
  /// Normal of a triangle in the split result (its first vertex's normal).
  /// </summary>
  private static Vector3 NormalAt(Vector3[] normals, int[] indices, int triangleStart) => normals[indices[triangleStart]];

  /// <summary>
  /// Every slot gets the four triangles of its two sides, contiguously; slots follow library axes, so slot 1
  /// (library Y) holds the Stride ±Z sides and slot 2 (library Z) the Stride ±Y sides.
  /// </summary>
  [Theory]
  [InlineData(new[] { 0, 1, 2, 3, 4, 5 })]
  [InlineData(new[] { 5, 2, 0, 3, 1, 4 })]
  public void Split_Cube_GroupsSidesByLibraryAxis(int[] sideOrder)
  {
    // Arrange
    (Vector3[] normals, int[] indices) = Cube(sideOrder);

    // Act
    AxisCubeSplitResult result = AxisCubeSplit.Split(normals, indices);

    // Assert: Three runs of 12 indices, back to back, each facing along its axis.
    Assert.Equal(indices.Length, result.Indices.Length);
    Assert.Equal(new IndexRun(0, 12), result.Runs[AxisCubeSplit.SlotX]);
    Assert.Equal(new IndexRun(12, 12), result.Runs[AxisCubeSplit.SlotY]);
    Assert.Equal(new IndexRun(24, 12), result.Runs[AxisCubeSplit.SlotZ]);
    for (int start = 0; start < 12; start += 3)
    {
      Assert.NotEqual(0.0f, NormalAt(normals, result.Indices, start).X);
      Assert.NotEqual(0.0f, NormalAt(normals, result.Indices, 12 + start).Z);
      Assert.NotEqual(0.0f, NormalAt(normals, result.Indices, 24 + start).Y);
    }

    // Assert: Same triangles, only reordered.
    Assert.Equal(indices.Order(), result.Indices.Order());
  }

  /// <summary>
  /// A triangle that does not face along one axis is rejected.
  /// </summary>
  [Fact]
  public void Split_SlantedTriangle_Throws()
  {
    // Arrange: One triangle facing diagonally.
    Vector3 slanted = Vector3.Normalize(new Vector3(1, 1, 0));
    Vector3[] normals = [slanted, slanted, slanted];

    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => AxisCubeSplit.Split(normals, [0, 1, 2]));
  }

  /// <summary>
  /// An index count that is not a whole number of triangles is rejected.
  /// </summary>
  [Fact]
  public void Split_PartialTriangle_Throws()
  {
    // Arrange
    Vector3[] normals = [Vector3.UnitX, Vector3.UnitX];

    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => AxisCubeSplit.Split(normals, [0, 1]));
  }
}
