using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Boxes of the debug overlay for the shared unit cube and unit wire cube: chunk boundaries and reservation boxes, axis-aligned, and
/// collision boxes, surfaces and holders, turned with their entity. Engine-free.
/// </summary>
public static class OverlayLayout
{
  /// <summary>
  /// How much a reservation's box is shrunk on each side, meters, so a full-cell reservation does not z-fight with
  /// the floor, the walls or the box of a neighboring reservation.
  /// </summary>
  public const float ReservedBoxInset = 0.0075f;

  /// <summary>
  /// Thickness a flat reservation (a <c>Surface</c>-only one, e.g. a bare wall face, with no extent on one axis) is
  /// drawn with, meters, centered on its plane, so it stays visible. Also the least extent a shrunk axis keeps.
  /// </summary>
  public const float FlatReservationThickness = 0.01f;

  /// <summary>
  /// How far the outline of a solid collision box stands off the box, meters, so that its lines are not hidden by the entity itself,
  /// which usually fills the box.
  /// </summary>
  public const float SolidCollisionOffset = 0.005f;

  /// <summary>
  /// How far the rectangle of a surface is above it, meters, so that it is not hidden by the furniture and is above the lines of a solid
  /// collision box (<see cref="SolidCollisionOffset"/>) that ends there.
  /// </summary>
  public const float SurfaceLift = 0.008f;

  /// <summary>Thickness of the rectangles of surfaces and holders, meters.</summary>
  public const float SpotThickness = 0.002f;

  /// <summary>
  /// Side of the square drawn for a holder, meters. A holder is only a point; the square is large enough to be seen around what is
  /// usually held, such as a paper roll.
  /// </summary>
  public const float HolderSize = 0.16f;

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
    // Corners taken by min/max, so an inverted library box (maximum below minimum) still gives a proper one.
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
  /// Box of one collision box of an entity. A solid one is <see cref="SolidCollisionOffset"/> larger at the sides and the top, and ends
  /// as much above its bottom, so that the lines there aren't hidden by the floor. One kept clear is shrunk like a reservation.
  /// </summary>
  /// <param name="position">Position of the entity as it is drawn, library frame.</param>
  /// <param name="rotation">Rotation of the entity as it is drawn, library frame.</param>
  /// <param name="min">Minimum corner in the entity's local frame.</param>
  /// <param name="max">Maximum corner in the entity's local frame; above <paramref name="min"/> on every axis.</param>
  /// <param name="clear">Whether it is space to keep clear.</param>
  /// <returns>Stride box.</returns>
  public static LevelBox CollisionBox(NumVector3 position, NumQuaternion rotation, NumVector3 min, NumVector3 max, bool clear)
  {
    if (!clear)
    {
      var offset = new NumVector3(SolidCollisionOffset);
      float bottom = Math.Min(min.Z + SolidCollisionOffset, max.Z); // something flat keeps its height above the floor
      return LocalFrame.ToStrideBox(position, rotation, (min - offset) with { Z = bottom }, max + offset);
    }

    (float minX, float maxX) = ShrinkAxis(min.X, max.X);
    (float minY, float maxY) = ShrinkAxis(min.Y, max.Y);
    (float minZ, float maxZ) = ShrinkAxis(min.Z, max.Z);
    return LocalFrame.ToStrideBox(position, rotation, new NumVector3(minX, minY, minZ), new NumVector3(maxX, maxY, maxZ));
  }

  /// <summary>
  /// Rectangle of a surface: a thin box where things stand on it, which is its side toward its face. The height of a compartment isn't shown.
  /// </summary>
  /// <param name="position">Position of the entity as it is drawn, library frame.</param>
  /// <param name="rotation">Rotation of the entity as it is drawn, library frame.</param>
  /// <param name="surface">The surface.</param>
  /// <returns>Stride box.</returns>
  /// <exception cref="ArgumentException">The face of the surface is not a single one.</exception>
  public static LevelBox SurfaceRectangle(NumVector3 position, NumQuaternion rotation, LilEntitySurface surface)
  {
    (NumVector3 min, NumVector3 max) = (surface.Min, surface.Max);
    const float near = SurfaceLift;
    const float far = SurfaceLift + SpotThickness;
    (min, max) = surface.Face switch
    {
      EnRestFaces.Bottom => (min with { Z = min.Z + near }, max with { Z = min.Z + far }),
      EnRestFaces.Top => (min with { Z = max.Z - far }, max with { Z = max.Z - near }),
      EnRestFaces.XMinus => (min with { X = min.X + near }, max with { X = min.X + far }),
      EnRestFaces.XPlus => (min with { X = max.X - far }, max with { X = max.X - near }),
      EnRestFaces.YMinus => (min with { Y = min.Y + near }, max with { Y = min.Y + far }),
      EnRestFaces.YPlus => (min with { Y = max.Y - far }, max with { Y = max.Y - near }),
      _ => throw new ArgumentException($"Surface has the face {surface.Face}, which is not a single one.", nameof(surface)),
    };
    return LocalFrame.ToStrideBox(position, rotation, min, max);
  }

  /// <summary>
  /// Rectangle of a holder: a thin square of <see cref="HolderSize"/> around its point, level while the entity is upright.
  /// </summary>
  /// <param name="position">Position of the entity as it is drawn, library frame.</param>
  /// <param name="rotation">Rotation of the entity as it is drawn, library frame.</param>
  /// <param name="hold">Where the held entity is, in the entity's local frame.</param>
  /// <returns>Stride box.</returns>
  public static LevelBox HolderRectangle(NumVector3 position, NumQuaternion rotation, NumVector3 hold)
  {
    NumVector3 half = new NumVector3(HolderSize, HolderSize, SpotThickness) / 2.0f;
    return LocalFrame.ToStrideBox(position, rotation, hold - half, hold + half);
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
  /// <param name="inset">Shrink on each side, meters.</param>
  /// <returns>Stride box.</returns>
  private static LevelBox CellBox(LilPoint min, LilPoint max, float inset)
  {
    var shrink = new NumVector3(inset);
    return LocalFrame.ToStrideBox(NumVector3.Zero, NumQuaternion.Identity,
                                  new NumVector3(min.X, min.Y, min.Z) + shrink,
                                  new NumVector3(max.X, max.Y, max.Z) - shrink);
  }
}
