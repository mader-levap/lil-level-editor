using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Boxes of the debug overlay (UNDERTAKING_03, E5): chunk boundaries and reserved cells, axis-aligned,
/// for the shared unit cube and unit wire cube. Engine-free.
/// </summary>
public static class OverlayLayout
{
  /// <summary>
  /// How much a reserved cell's box is shrunk on each side, metres, so it does not z-fight with the floor,
  /// the walls or the box of a neighbouring reserved cell.
  /// </summary>
  public const float ReservedCellInset = 0.0075f;

  /// <summary>
  /// Box of a chunk (<see cref="LilSpace.ChunkBox"/>).
  /// </summary>
  /// <param name="chunkKey">Chunk key.</param>
  /// <returns>Stride box covering the chunk's cells.</returns>
  public static LevelBox ChunkBounds(LilPoint chunkKey)
  {
    LilBox box = LilSpace.ChunkBox(chunkKey);
    return CellBox(box.Min, box.Max, 0.0f);
  }

  /// <summary>
  /// World-space bounds of a box of cells (for example an area's bounds), for camera framing.
  /// </summary>
  /// <param name="box">Library box of cells.</param>
  /// <returns>Stride bounds.</returns>
  public static BoundingBox CellBounds(LilBox box)
  {
    LevelBox levelBox = CellBox(box.Min, box.Max, 0.0f);
    Vector3 half = levelBox.Scale / 2.0f;
    // Corners taken by min/max, so a negative scale component (axis flip) still gives a proper box.
    return new BoundingBox(Vector3.Min(levelBox.Center - half, levelBox.Center + half),
                           Vector3.Max(levelBox.Center - half, levelBox.Center + half));
  }

  /// <summary>
  /// Box of one reserved cell, shrunk by <see cref="ReservedCellInset"/> on each side.
  /// </summary>
  /// <param name="cell">The cell.</param>
  /// <returns>Stride box.</returns>
  public static LevelBox ReservedCell(LilPoint cell)
  {
    var max = new LilPoint(cell.X + 1, cell.Y + 1, cell.Z + 1);
    return CellBox(cell, max, ReservedCellInset);
  }

  /// <summary>
  /// Axis-aligned Stride box between two cell corners, shrunk on each side.
  /// </summary>
  /// <param name="min">Minimum corner, library frame.</param>
  /// <param name="max">Maximum corner (exclusive cell bound), library frame.</param>
  /// <param name="inset">Shrink on each side, metres.</param>
  /// <returns>Stride box.</returns>
  private static LevelBox CellBox(LilPoint min, LilPoint max, float inset)
  {
    var shrink = new NumVector3(inset);
    return LocalFrame.ToStrideBox(NumVector3.Zero, NumQuaternion.Identity,
                                  new NumVector3(min.X, min.Y, min.Z) + shrink,
                                  new NumVector3(max.X, max.Y, max.Z) - shrink);
  }
}
