using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Boxes of the debug overlay (UNDERTAKING_03, E5): chunk boundaries and reservation boxes, axis-aligned,
/// for the shared unit cube and unit wire cube. Engine-free.
/// </summary>
public static class OverlayLayout
{
  /// <summary>
  /// How much a reservation's box is shrunk on each side, metres, so a full-cell reservation does not z-fight with
  /// the floor, the walls or the box of a neighbouring reservation.
  /// </summary>
  public const float ReservedBoxInset = 0.0075f;

  /// <summary>
  /// Thickness a flat reservation (a <c>Surface</c>-only one, e.g. a bare wall face, with no extent on one axis) is
  /// drawn with, metres, centred on its plane, so it stays visible. Also the least extent a shrunk axis keeps.
  /// </summary>
  public const float FlatReservationThickness = 0.01f;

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
  /// Box of one reservation: its world box shrunk by <see cref="ReservedBoxInset"/> on each side. An axis too thin to
  /// shrink (a flat reservation's plane) is drawn <see cref="FlatReservationThickness"/> thick about its middle.
  /// </summary>
  /// <param name="min">Minimum corner of the world box, library frame.</param>
  /// <param name="max">Maximum corner of the world box, library frame; at least <paramref name="min"/> on every axis.</param>
  /// <returns>Stride box.</returns>
  /// <exception cref="ArgumentException">A corner is not finite, or <paramref name="max"/> lies below <paramref name="min"/> on an axis.</exception>
  public static LevelBox ReservedBox(NumVector3 min, NumVector3 max)
  {
    if (!(float.IsFinite(min.X) && float.IsFinite(min.Y) && float.IsFinite(min.Z)
          && float.IsFinite(max.X) && float.IsFinite(max.Y) && float.IsFinite(max.Z)))
      throw new ArgumentException($"Reservation box {min}..{max} has a corner that is not finite.", nameof(min));
    if (max.X < min.X || max.Y < min.Y || max.Z < min.Z)
      throw new ArgumentException($"Reservation box {min}..{max} has max below min on an axis.", nameof(max));

    (float minX, float maxX) = ShrinkAxis(min.X, max.X);
    (float minY, float maxY) = ShrinkAxis(min.Y, max.Y);
    (float minZ, float maxZ) = ShrinkAxis(min.Z, max.Z);
    return LocalFrame.ToStrideBox(NumVector3.Zero, NumQuaternion.Identity,
                                  new NumVector3(minX, minY, minZ), new NumVector3(maxX, maxY, maxZ));
  }

  /// <summary>
  /// Shrinks one axis of a reservation box by <see cref="ReservedBoxInset"/> at each end; an axis that would end up
  /// thinner than <see cref="FlatReservationThickness"/> gets exactly that thickness about its middle instead.
  /// </summary>
  /// <param name="min">Lower bound.</param>
  /// <param name="max">Upper bound, at least <paramref name="min"/>.</param>
  /// <returns>The drawn bounds.</returns>
  private static (float Min, float Max) ShrinkAxis(float min, float max)
  {
    if (max - min - 2.0f * ReservedBoxInset >= FlatReservationThickness) return (min + ReservedBoxInset, max - ReservedBoxInset);

    float middle = (min + max) / 2.0f;
    float half = FlatReservationThickness / 2.0f;
    return (middle - half, middle + half);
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
