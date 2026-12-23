using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="OverlayLayout"/>: chunk and reservation boxes in Stride coordinates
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
  /// Chunk (0, 0, 0) covers cells 0..16 × 0..16 × 0..4: center (8, 8, 2) in the library.
  /// </summary>
  [Fact]
  public void ChunkBounds_OriginChunk_CoversSixteenBySixteenByFour()
  {
    // Act: Box of the origin chunk.
    LevelBox box = OverlayLayout.ChunkBounds(new LilPoint(0, 0, 0));

    // Assert: Library center (8, 8, 2) → Stride (8, 2, −8); size (16, 16, 4) → Stride (16, 4, 16); no rotation.
    AssertNear(new Vector3(8.0f, 2.0f, -8.0f), box.Center);
    AssertNear(new Vector3(16.0f, 4.0f, 16.0f), box.Scale);
    Assert.Equal(Quaternion.Identity, box.Rotation);
  }

  /// <summary>
  /// A negative chunk key gives a chunk before the origin, here on the −X side and below.
  /// </summary>
  [Fact]
  public void ChunkBounds_NegativeKey_ChunkBeforeOrigin()
  {
    // Act: Box of chunk (−1, 0, −1): cells −16..0 × 0..16 × −4..0.
    LevelBox box = OverlayLayout.ChunkBounds(new LilPoint(-1, 0, -1));

    // Assert: Library center (−8, 8, −2) → Stride (−8, −2, −8).
    AssertNear(new Vector3(-8.0f, -2.0f, -8.0f), box.Center);
    AssertNear(new Vector3(16.0f, 4.0f, 16.0f), box.Scale);
  }

  /// <summary>
  /// A reservation's box is its world box, shrunk by the inset on each side.
  /// </summary>
  [Fact]
  public void ReservedBox_InsetClearance_ShrunkWorldBox()
  {
    // Act: Box of a clearance (1.15, 2.15, 0)..(1.85, 2.85, 0.85).
    LevelBox box = OverlayLayout.ReservedBox(new NumVector3(1.15f, 2.15f, 0.0f), new NumVector3(1.85f, 2.85f, 0.85f));

    // Assert: Library center (1.5, 2.5, 0.425) → Stride (1.5, 0.425, −2.5); each size less twice the inset.
    float inset2 = 2.0f * OverlayLayout.ReservedBoxInset;
    AssertNear(new Vector3(1.5f, 0.425f, -2.5f), box.Center);
    AssertNear(new Vector3(0.7f - inset2, 0.85f - inset2, 0.7f - inset2), box.Scale);
  }

  /// <summary>
  /// A flat reservation (no extent along one axis, e.g. a bare wall face) is drawn with the flat thickness, centered
  /// on its plane; its other axes shrink as usual.
  /// </summary>
  [Fact]
  public void ReservedBox_Flat_DrawnWithFlatThickness()
  {
    // Act: A 1 × 1 m rectangle on the plane y = 2.
    LevelBox box = OverlayLayout.ReservedBox(new NumVector3(1.0f, 2.0f, 0.0f), new NumVector3(2.0f, 2.0f, 1.0f));

    // Assert: Library center (1.5, 2, 0.5) → Stride (1.5, 0.5, −2); library Y (Stride −Z) is the flat thickness.
    float size = 1.0f - 2.0f * OverlayLayout.ReservedBoxInset;
    AssertNear(new Vector3(1.5f, 0.5f, -2.0f), box.Center);
    AssertNear(new Vector3(size, size, OverlayLayout.FlatReservationThickness), box.Scale);
  }

  /// <summary>
  /// A box with a corner not finite, or max below min, is refused.
  /// </summary>
  [Fact]
  public void ReservedBox_BadCorners_Throws()
  {
    // Act + Assert: A NaN corner and swapped corners both throw.
    Assert.Throws<ArgumentException>(() => OverlayLayout.ReservedBox(new NumVector3(float.NaN, 0, 0), NumVector3.One));
    Assert.Throws<ArgumentException>(() => OverlayLayout.ReservedBox(NumVector3.One, NumVector3.Zero));
  }
}
