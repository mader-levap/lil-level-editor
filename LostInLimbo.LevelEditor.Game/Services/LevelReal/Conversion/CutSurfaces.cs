using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Closes walls where the height limit cuts them: walls may be drawn as sheets with nothing in between, and their hidden edges not
/// at all. Engine-free.
/// </summary>
/// <remarks>
/// The rectangles lie inside the walls, a little below the edge they close. So they can always be there: they are seen only where
/// what covers the edge is hidden, and an edge that is drawn itself covers them. Not closed are solid cells, which have no pieces
/// inside.
/// </remarks>
public static class CutSurfaces
{
  /// <summary>How far the rectangles lie behind the edge they close, meters: too little to be noticed, enough not to flicker.</summary>
  public const float Inset = 0.005f;

  /// <summary>
  /// Adds what closes the hidden edges of a piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">A piece that can be drawn.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="target">Receives the rectangles; none for a piece that isn't part of a wall, or whose wall lets one look through.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void Collect(LilMap map, LilPiece piece, ThmAsset asset, ICollection<LevelRectangle> target)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    ArgumentNullException.ThrowIfNull(target);
    NumVector3 size = piece.Scale;
    switch (asset.Kind)
    {
      case EnThmAssetKind.Panel when piece.Source.Rect is { } rect && IsOpaqueWall(map, piece.SpaceId, rect):
        // What is beside a wall panel has the same base, so only its top can be cut.
        Close(new NumVector3(0.0f, -size.Y / 2.0f, 0.0f), new NumVector3(size.X, size.Y / 2.0f, size.Z), EnPieceSides.MaxZ);
        break;
      case EnThmAssetKind.HalfPanel when piece.Source.Rect is { } rect && IsOpaqueWall(map, piece.SpaceId, rect):
        CloseHalf(rect, EnPieceSides.MaxZ);
        break;
      case EnThmAssetKind.HalfPanel when OpeningOf(map, piece) is { } opening && IsOpaqueWall(map, opening.SpaceId, opening.Rect):
        // Wall beside a door stays with the door when the wall around it is hidden.
        CloseHalf(opening.Rect, EnPieceSides.MaxZ, EnPieceSides.MinX, EnPieceSides.MaxX);
        break;
      case EnThmAssetKind.Filler:
        Close(NumVector3.Zero, size, EnPieceSides.MaxZ, EnPieceSides.MinX, EnPieceSides.MaxX, EnPieceSides.MinY, EnPieceSides.MaxY);
        break;
    }

    // A half panel is only a surface; the wall behind it reaches to the plane of its faces.
    void CloseHalf(LilFaceRect rect, params ReadOnlySpan<EnPieceSides> sides)
    {
      NumVector3 normal = NumVector3.Transform(NumVector3.UnitY, piece.Rotation);
      float along = Component(normal, rect.Axis);
      // Half panels also cover the free edges of walls; those lie across.
      if (MathF.Abs(along) < 0.5f) return;
      float depth = (Component(piece.Position, rect.Axis) - rect.Plane) * MathF.Sign(along);
      if (depth <= Inset) return;
      NumVector3 min = new(0.0f, -depth, 0.0f), max = new(size.X, 0.0f, size.Z);
      Close(min, max, sides);
      // The other half may end lower, below a ceiling that can be hidden; one would then look through this one from behind.
      Close(min, max, EnPieceSides.MinY);
    }

    void Close(NumVector3 min, NumVector3 max, params ReadOnlySpan<EnPieceSides> sides)
    {
      // An edge that is seen is drawn. Those of panels always have pieces of their own.
      EnPieceSides hidden = EnPieceSides.None;
      foreach (EnPieceSides side in sides) hidden |= piece.HiddenSides & side;
      if ((hidden & EnPieceSides.MinX) != 0) min.X += Inset;
      if ((hidden & EnPieceSides.MaxX) != 0) max.X -= Inset;
      if ((hidden & EnPieceSides.MinY) != 0) min.Y += Inset;
      if ((hidden & EnPieceSides.MaxY) != 0) max.Y -= Inset;
      if ((hidden & EnPieceSides.MaxZ) != 0) max.Z -= Inset;
      if (hidden == EnPieceSides.None || !(max.X > min.X && max.Y > min.Y && max.Z > min.Z)) return;

      LevelBox box = LocalFrame.ToStrideBox(piece.Position, piece.Rotation, min, max);
      if (!BoxSides.CanConvert(box)) return;
      foreach (EnPieceSides side in sides)
      {
        if ((hidden & side) != 0) BoxSides.Append(box, side, target);
      }
    }
  }

  /// <summary>Finds the opening a piece was made for; null when it wasn't, or the map has no such opening.</summary>
  private static LilOpening? OpeningOf(LilMap map, LilPiece piece) =>
    piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id >= 1 && piece.Source.Id <= map.Openings.Count ? map.Openings[piece.Source.Id - 1] : null;

  /// <summary>
  /// Whether faces belong to a wall one can't look through. Between the bars of a grate the rectangles would be seen.
  /// </summary>
  private static bool IsOpaqueWall(LilMap map, int spaceId, LilFaceRect rect)
  {
    if (rect.Axis == EnDimension.Z || spaceId < 1 || spaceId > map.Spaces.Count) return false;
    LilPoint cell = FaceAddressing.ToPoint(rect.Axis, rect.Plane, rect.MinU, rect.MinV);
    int type = map.Spaces[spaceId - 1].GetFace(new LilFaceRef(cell, rect.Axis)).BoundaryType;
    return type > 0 && type < map.BoundaryTypes.Count && (map.BoundaryTypes[type].Flags & EnBoundaryFlags.BlocksSight) != 0;
  }

  /// <summary>Gets the component of a vector along an axis.</summary>
  private static float Component(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };
}
