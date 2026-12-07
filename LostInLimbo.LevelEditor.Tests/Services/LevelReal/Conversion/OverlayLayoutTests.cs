using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="OverlayLayout"/>: chunk and reserved cell boxes in Stride coordinates
/// (library (x, y, z) → Stride (x, z, −y)).
/// </summary>
public sealed class OverlayLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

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
  /// Chunk (0, 0, 0) covers cells 0..16 × 0..16 × 0..4: centre (8, 8, 2) in the library.
  /// </summary>
  [Fact]
  public void ChunkBounds_OriginChunk_CoversSixteenBySixteenByFour()
  {
    // Act: Box of the origin chunk.
    LevelBox box = OverlayLayout.ChunkBounds(new LilPoint(0, 0, 0));

    // Assert: Library centre (8, 8, 2) → Stride (8, 2, −8); size (16, 16, 4) → Stride (16, 4, 16); no rotation.
    AssertNear(new Vector3(8.0f, 2.0f, -8.0f), box.Center);
    AssertNear(new Vector3(16.0f, 4.0f, 16.0f), box.Scale);
    Assert.Equal(Quaternion.Identity, box.Rotation);
  }

  /// <summary>
  /// A negative chunk key gives the chunk below and behind the origin.
  /// </summary>
  [Fact]
  public void ChunkBounds_NegativeKey_ChunkBeforeOrigin()
  {
    // Act: Box of chunk (−1, 0, −1): cells −16..0 × 0..16 × −4..0.
    LevelBox box = OverlayLayout.ChunkBounds(new LilPoint(-1, 0, -1));

    // Assert: Library centre (−8, 8, −2) → Stride (−8, −2, −8).
    AssertNear(new Vector3(-8.0f, -2.0f, -8.0f), box.Center);
    AssertNear(new Vector3(16.0f, 4.0f, 16.0f), box.Scale);
  }

  /// <summary>
  /// A reserved cell's box is the cell, shrunk by the inset on each side.
  /// </summary>
  [Fact]
  public void ReservedCell_Cell_ShrunkCellBox()
  {
    // Act: Box of cell (1, 2, 0).
    LevelBox box = OverlayLayout.ReservedCell(new LilPoint(1, 2, 0));

    // Assert: Library centre (1.5, 2.5, 0.5) → Stride (1.5, 0.5, −2.5); size 1 minus twice the inset.
    float size = 1.0f - 2.0f * OverlayLayout.ReservedCellInset;
    AssertNear(new Vector3(1.5f, 0.5f, -2.5f), box.Center);
    AssertNear(new Vector3(size), box.Scale);
  }
}
