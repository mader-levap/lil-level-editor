using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Where a map object is: the box to look at to see it. Engine-free (Stride maths only).
/// </summary>
/// <remarks>
/// Works for any map, also a broken or unfinished one: references to objects that are missing or removed are skipped.
/// </remarks>
public static class MapObjectBounds
{
  /// <summary>Half the size of the box around an entity whose type cannot be read, metres.</summary>
  private const float UnknownEntityHalfSize = 0.5f;

  /// <summary>
  /// Finds the extent of a map object.
  /// </summary>
  /// <param name="map">Map of the object.</param>
  /// <param name="mapObject">
  /// Space, area, opening, feature, passage, portal (its entry), entity, object link or piece.
  /// </param>
  /// <returns>
  /// Bounds, Stride coordinates; flat for something that lies in a wall. Null when it has no place (for example an area that owns
  /// no cells yet).
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="mapObject"/> is something else.</exception>
  public static BoundingBox? Of(LilMap map, object mapObject)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(mapObject);
    return mapObject switch
    {
      LilSpace space => OfCells(space.Bounds),
      LilMapArea area => OfCells(area.Bounds),
      LilOpening opening => OfFaces(opening.Rect),
      LilFeature feature => OfCells(feature.Box),
      LilPassage passage => OfPassage(map, passage),
      LilPortal portal => OfFaces(portal.From.Rect), // the other end may be anywhere
      LilEntity entity => OfEntity(map, entity),
      LilObjectLink link => Merge([OfReference(map, link.A), OfReference(map, link.B)]),
      LilPiece piece => OfPiece(map, piece.Source),
      _ => throw new ArgumentException($"{mapObject.GetType().Name} is not a map object with a place.", nameof(mapObject)),
    };
  }

  /// <summary>
  /// Extent of a passage: what realizes it, else the faces planned for it, else both areas.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="passage">Passage.</param>
  /// <returns>Bounds; null when none of these has a place.</returns>
  private static BoundingBox? OfPassage(LilMap map, LilPassage passage)
  {
    BoundingBox? realized = Merge(
    [
      .. passage.OpeningIds.Select(id => OfLive(map, map.Openings, id)),
      .. passage.FeatureIds.Select(id => OfLive(map, map.Features, id)),
      .. passage.PortalIds.Select(id => OfLive(map, map.Portals, id)),
    ]);
    if (realized != null) return realized;
    if (passage.Region is { } region) return OfFaces(region);
    return Merge([OfLive(map, map.Areas, passage.AreaA), OfLive(map, map.Areas, passage.AreaB)]);
  }

  /// <summary>
  /// Extent of an entity: the box of its type.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="entity">Entity.</param>
  /// <returns>Bounds; a small box around its position when its type cannot be read.</returns>
  private static BoundingBox OfEntity(LilMap map, LilEntity entity)
  {
    if (!EntityTypeReader.TryRead(map, entity.Id, entity.Type, out EntityTypeData? type, out _))
    {
      Vector3 position = LevelCoordinates.ToStridePosition(entity.Position);
      return new BoundingBox(position - new Vector3(UnknownEntityHalfSize), position + new Vector3(UnknownEntityHalfSize));
    }

    // The type's box is turned with the entity; its corners give the straight box around it.
    NumVector3 min = type.BoxMin, max = type.BoxMax;
    BoundingBox bounds = BoundingBox.Empty;
    for (int corner = 0; corner < 8; corner++)
    {
      var local = new NumVector3((corner & 1) == 0 ? min.X : max.X, (corner & 2) == 0 ? min.Y : max.Y, (corner & 4) == 0 ? min.Z : max.Z);
      Vector3 point = LevelCoordinates.ToStridePosition(entity.Position + NumVector3.Transform(local, entity.Rotation));
      bounds = BoundingBox.Merge(bounds, new BoundingBox(point, point));
    }
    return bounds;
  }

  /// <summary>
  /// Extent of a piece: what it was made from.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="source">Source of the piece.</param>
  /// <returns>Bounds; null when the source is missing.</returns>
  private static BoundingBox? OfPiece(LilMap map, LilPieceSource source) => source.Kind switch
  {
    EnPieceSource.Cells => OfCells(source.Box),
    EnPieceSource.Faces => source.Rect is { } rect ? OfFaces(rect) : null,
    EnPieceSource.Opening => OfLive(map, map.Openings, source.Id),
    EnPieceSource.Feature => OfLive(map, map.Features, source.Id),
    EnPieceSource.Entity => OfLive(map, map.Entities, source.Id),
    _ => null,
  };

  /// <summary>
  /// Extent of the object that a reference names.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="reference">Reference.</param>
  /// <returns>Bounds; null when it is missing or has no place.</returns>
  private static BoundingBox? OfReference(LilMap map, LilMapObjectRef reference) => reference.Kind switch
  {
    EnMapObjectKind.Opening => OfLive(map, map.Openings, reference.Id),
    EnMapObjectKind.Feature => OfLive(map, map.Features, reference.Id),
    EnMapObjectKind.Entity => OfLive(map, map.Entities, reference.Id),
    _ => null,
  };

  /// <summary>
  /// Extent of the object with an id.
  /// </summary>
  /// <typeparam name="T">Type of the object.</typeparam>
  /// <param name="map">Map.</param>
  /// <param name="objects">List of the map that holds it (id = index + 1).</param>
  /// <param name="id">Id.</param>
  /// <returns>Bounds; null when there is no such object, it was removed, or it has no place.</returns>
  private static BoundingBox? OfLive<T>(LilMap map, List<T> objects, int id) where T : IMapObject =>
    id >= 1 && id <= objects.Count && !objects[id - 1].Removed ? Of(map, objects[id - 1]) : null;

  /// <summary>
  /// Extent of a box of cells.
  /// </summary>
  /// <param name="box">Box; null for none.</param>
  /// <returns>Bounds; null for none.</returns>
  private static BoundingBox? OfCells(LilBox? box) => box is { } cells ? OverlayLayout.CellBounds(cells) : null;

  /// <summary>
  /// Extent of a rectangle of faces: flat, in their plane.
  /// </summary>
  /// <param name="rect">Rectangle.</param>
  /// <returns>Bounds.</returns>
  private static BoundingBox OfFaces(LilFaceRect rect)
  {
    // The cells on either side reach as far as the faces along the plane; across it only the plane counts.
    LilBox cells = rect.GetCells(EnFaceSide.A);
    NumVector3 min = OnPlane(cells.Min, rect), max = OnPlane(cells.Max, rect);
    Vector3 one = LevelCoordinates.ToStridePosition(min), other = LevelCoordinates.ToStridePosition(max);
    return new BoundingBox(Vector3.Min(one, other), Vector3.Max(one, other));
  }

  /// <summary>
  /// Moves a corner of cells into the plane of their faces.
  /// </summary>
  /// <param name="corner">Corner.</param>
  /// <param name="rect">Faces.</param>
  /// <returns>Position, library frame.</returns>
  private static NumVector3 OnPlane(LilPoint corner, LilFaceRect rect)
  {
    LilPoint moved = corner.Move(rect.Axis, rect.Plane - corner.Get(rect.Axis));
    return new NumVector3(moved.X, moved.Y, moved.Z) * LevelCoordinates.CellSize;
  }

  /// <summary>
  /// Merges extents.
  /// </summary>
  /// <param name="parts">Extents; null for a part without a place.</param>
  /// <returns>Bounds around all; null when no part has a place.</returns>
  private static BoundingBox? Merge(IEnumerable<BoundingBox?> parts)
  {
    BoundingBox? merged = null;
    foreach (BoundingBox? part in parts)
    {
      if (part is not { } bounds) continue;
      merged = merged is { } soFar ? BoundingBox.Merge(soFar, bounds) : bounds;
    }
    return merged;
  }
}
