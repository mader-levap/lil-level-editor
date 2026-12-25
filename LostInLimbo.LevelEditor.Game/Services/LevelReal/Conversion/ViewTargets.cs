using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Tells what to look at to see a map object, and where its front is. Closer around the object than
/// <see cref="MapObjectBounds"/>, which also covers objects nobody looks at from outside. Engine-free (Stride math only).
/// </summary>
/// <remarks>
/// What counts is the piece that is drawn: it is shifted off the walls and floors, whose thickness the object itself doesn't know. The
/// place of a painting in the map is inside its wall.
/// </remarks>
public static class ViewTargets
{
  /// <summary>Smallest level part of a direction, squared, below which it points up or down.</summary>
  private const float MinimumLevelLengthSquared = 1e-4f;

  /// <summary>
  /// Describes an entity: the box of its type, turned with it.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="entity">Entity.</param>
  /// <param name="drawn">Piece that is drawn for it; null when there is none.</param>
  /// <returns>Target; a small box around the position when the type can't be read.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> or <paramref name="entity"/> is null.</exception>
  public static ViewTarget Of(LilMap map, LilEntity entity, LilPiece? drawn)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(entity);
    if (!EntityTypeReader.TryRead(map, entity.Id, entity.Type, out EntityTypeData? type, out _))
    {
      BoundingBox bounds = MapObjectBounds.Of(map, entity)!.Value; // an entity always has some
      return new ViewTarget(new LevelBox(bounds.Center, Quaternion.Identity, bounds.Maximum - bounds.Minimum), null);
    }
    (NumVector3 position, NumQuaternion rotation) = drawn != null && PieceTransformCheck.TryCheck(drawn, out _)
      ? (drawn.Position, drawn.Rotation)
      : (entity.Position, entity.Rotation);
    return new ViewTarget(LocalFrame.ToStrideBox(position, rotation, type.BoxMin, type.BoxMax),
                          LevelPartOf(NumVector3.Transform(NumVector3.UnitY, rotation)));
  }

  /// <summary>
  /// Describes a door, window or other opening: its clear area, flat in the middle of the wall.
  /// </summary>
  /// <param name="opening">Opening.</param>
  /// <returns>Target. An opening in a floor has no front.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="opening"/> is null.</exception>
  public static ViewTarget Of(LilOpening opening)
  {
    ArgumentNullException.ThrowIfNull(opening);
    LilFaceRect rect = opening.Rect;
    LilInset inset = opening.Inset.IsValidFor(rect) ? opening.Inset : default;
    LilPoint corner = rect.GetCells(EnFaceSide.B).Min; // these cells start at the plane
    NumVector3 min = At(corner) + InPlane(rect.Axis, inset.MinU, inset.MinV);
    NumVector3 max = At(corner) + InPlane(rect.Axis, rect.SizeU - inset.MaxU, rect.SizeV - inset.MaxV);
    NumVector3 normal = rect.Axis switch
    {
      EnDimension.X => NumVector3.UnitX,
      EnDimension.Y => NumVector3.UnitY,
      _ => NumVector3.UnitZ,
    };
    return new ViewTarget(LocalFrame.ToStrideBox(NumVector3.Zero, NumQuaternion.Identity, min, max),
                          LevelPartOf(opening.Front == EnFaceSide.B ? normal : -normal));
  }

  /// <summary>
  /// Describes stairs, a ladder or another feature: the box of its piece, or without one the space it would take.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="feature">Feature.</param>
  /// <param name="drawn">Piece that is drawn for it; null when there is none.</param>
  /// <param name="asset">Asset of that piece; null when it is unknown.</param>
  /// <returns>Target. The front of stairs is where they start; ladders and ropes have none.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> or <paramref name="feature"/> is null.</exception>
  public static ViewTarget Of(LilMap map, LilFeature feature, LilPiece? drawn, ThmAsset? asset)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(feature);
    NumVector3 corner = At(feature.Box.Min), size = At(feature.Box.Size), min = feature.OuterMin, max = feature.OuterMax;
    bool hasOuterBox = min.X >= 0 && min.Y >= 0 && min.Z >= 0 && max.X <= size.X && max.Y <= size.Y && max.Z <= size.Z
      && min.X < max.X && min.Y < max.Y && min.Z < max.Z;
    if (!hasOuterBox) (min, max) = (NumVector3.Zero, size);
    Vector3? front = feature.Direction switch
    {
      EnDir.N => LevelPartOf(-NumVector3.UnitY),
      EnDir.E => LevelPartOf(-NumVector3.UnitX),
      EnDir.S => LevelPartOf(NumVector3.UnitY),
      EnDir.W => LevelPartOf(NumVector3.UnitX),
      _ => null,
    };
    LevelBox box = drawn != null && asset?.Kind == EnThmAssetKind.Feature && PieceTransformCheck.TryCheck(drawn, out _)
                   && FeaturePieceReader.TryRead(map, drawn, asset, out FeaturePieceData? data, out _)
      ? LocalFrame.ToStrideBox(drawn.Position, drawn.Rotation, data.Box.Min, data.Box.Max)
      : LocalFrame.ToStrideBox(corner, NumQuaternion.Identity, min, max);
    return new ViewTarget(box, front);
  }

  /// <summary>Position of a corner of cells, library frame.</summary>
  private static NumVector3 At(LilPoint corner) => new NumVector3(corner.X, corner.Y, corner.Z) * LevelCoordinates.CellSize;

  /// <summary>Offset within a plane, library frame.</summary>
  private static NumVector3 InPlane(EnDimension normal, float u, float v) => normal switch
  {
    EnDimension.X => new NumVector3(0, u, v),
    EnDimension.Y => new NumVector3(u, 0, v),
    _ => new NumVector3(u, v, 0),
  };

  /// <summary>
  /// Gets the level part of a direction.
  /// </summary>
  /// <param name="direction">Direction, library frame.</param>
  /// <returns>Direction, Stride frame, unit length; null when it points up or down.</returns>
  private static Vector3? LevelPartOf(NumVector3 direction)
  {
    Vector3 level = LevelCoordinates.ToStridePosition(direction with { Z = 0 });
    if (!(level.LengthSquared() >= MinimumLevelLengthSquared)) return null;
    level.Normalize();
    return level;
  }
}
