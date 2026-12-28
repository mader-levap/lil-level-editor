using System;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Tells the base of things: the height of the lowest cell they belong to, as a Z cell coordinate. Whatever is hidden above a
/// height is hidden by its base alone, so a thing of several cells is shown whole or not at all. Engine-free.
/// </summary>
/// <remarks>
/// A floor or ceiling belongs to the cells above it. Broken references don't throw: the base is then the cell of the position.
/// </remarks>
public static class PieceBase
{
  /// <summary>How far below a grid plane something may start and still belong to the cell above, meters: rounding only.</summary>
  private const float Tolerance = 0.001f;

  /// <summary>
  /// Gets the base of a piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="catalog">Catalog of its world; null when it has none.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>Z cell coordinate.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> or <paramref name="piece"/> is null.</exception>
  public static int Of(LilMap map, ThmCatalog? catalog, LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    int id = piece.Source.Id;
    return piece.Source.Kind switch
    {
      EnPieceSource.Faces when piece.Source.Rect is { } rect => OfFaces(rect),
      EnPieceSource.Opening when id >= 1 && id <= map.Openings.Count => OfFaces(map.Openings[id - 1].Rect),
      EnPieceSource.Feature when id >= 1 && id <= map.Features.Count => map.Features[id - 1].Box.Min.Z,
      EnPieceSource.Entity when id >= 1 && id <= map.Entities.Count => OfEntity(map, map.Entities[id - 1]),
      // The source box of a seam or filler names every cell it depends on, also those below it.
      EnPieceSource.Cells when IsSeam(map, catalog, piece) => NearestPlane(piece.Position.Z),
      _ => CellOf(piece.Position.Z),
    };
  }

  /// <summary>
  /// Gets the base of faces.
  /// </summary>
  /// <param name="rect">The faces.</param>
  /// <returns>Their lowest row in a wall; the cells above the plane for a floor or ceiling.</returns>
  public static int OfFaces(LilFaceRect rect) => rect.Axis == EnDimension.Z ? rect.Plane : rect.MinV;

  /// <summary>
  /// Gets the base of an entity: its lowest cell. What stands on something else has the base of that, so both go together.
  /// </summary>
  /// <param name="map">The map holding the entity.</param>
  /// <param name="entity">The entity.</param>
  /// <returns>Z cell coordinate.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static int OfEntity(LilMap map, LilEntity entity)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(entity);
    // A support always has a lower id, so this ends also for a broken map.
    while (entity.Support >= 1 && entity.Support < entity.Id && entity.Support <= map.Entities.Count) entity = map.Entities[entity.Support - 1];
    if (!EntityTypeReader.TryRead(map, entity.Id, entity.Type, out EntityTypeData? type, out _)) return entity.Anchor.Z;
    try
    {
      return EntityFootprint.Cells(entity, type.Type).Min.Z;
    }
    catch (ArgumentException)
    {
      return entity.Anchor.Z; // broken data, for example a position that is not finite
    }
  }

  /// <summary>Whether a piece is a seam, which lies on the surface of a wall, floor or ceiling.</summary>
  private static bool IsSeam(LilMap map, ThmCatalog? catalog, LilPiece piece) =>
    catalog != null && catalog.Assets.Assets.TryGetValue(PieceKeys.Resolve(map, piece), out ThmAsset? asset) && asset.Kind == EnThmAssetKind.Seam;

  /// <summary>The grid plane closest to a height: that of the ceiling below which something lies, or of the floor on which it lies.</summary>
  private static int NearestPlane(float height) => float.IsFinite(height) ? (int)MathF.Round(height, MidpointRounding.AwayFromZero) : 0;

  /// <summary>The cell in which something starts.</summary>
  private static int CellOf(float height) => float.IsFinite(height) ? (int)MathF.Floor(height + Tolerance) : 0;
}
