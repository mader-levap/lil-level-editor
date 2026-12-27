using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Tells which boxes a piece takes that nobody can look through, as <see cref="PlaceholderRealizer"/> draws them. Engine-free.
/// </summary>
/// <remarks>
/// Other realizers keep within these boxes, but may fill them less: a table's model is open below. A new kind of asset must be added here
/// as well, or it hides nothing.
/// </remarks>
public static class PieceBoxes
{
  /// <summary>
  /// Lays out a piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="catalog">Catalog of its world; null when it has none, so that every piece is unknown.</param>
  /// <param name="openings">Index of the map's openings.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <returns>
  /// Its boxes, Stride coordinates, without glass; for a sphere the cube around it; the error box of an unknown piece. Empty when it isn't drawn: a broken piece, or a
  /// point of interest.
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="catalog"/> is null.</exception>
  public static IReadOnlyList<LevelBox> Of(LilMap map, ThmCatalog? catalog, OpeningPieceIndex openings, int pieceIndex)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(openings);
    LilPiece piece = map.Pieces[pieceIndex];
    if (PoiMarkers.IsPoi(map, piece) || !PieceTransformCheck.TryCheck(piece, out _)) return [];
    if (catalog == null || !catalog.Assets.Assets.TryGetValue(PieceKeys.Resolve(map, piece), out ThmAsset? asset)) return [UnknownPieceLayout.Layout(map, piece)];

    bool isSphere = MaterialShape.IsSphere(map, catalog, piece, asset, out _);
    if (SurfacePieceReader.IsSurface(asset.Kind)) return SurfacePieceReader.TryRead(map, piece, asset, out _, out _) ? OfSurface(piece, asset.Kind) : [];
    if (asset.Kind == EnThmAssetKind.Entity) return EntityPieceReader.TryRead(map, piece, out EntityPieceData? entity, out _) ? OfEntity(piece, entity, isSphere) : [];
    if (asset.Kind == EnThmAssetKind.Feature)
    {
      if (!FeaturePieceReader.TryRead(map, piece, asset, out FeaturePieceData? feature, out _)) return [];
      if (feature.IsStraightStairs) return StairsLayout.Layout(feature.FootOf(piece), piece.Rotation, feature.Size).Steps;
      if (feature.IsLadder)
      {
        LadderParts ladder = LadderLayout.Layout(feature.FootOf(piece), piece.Rotation, feature.Size);
        return [.. ladder.Rails, .. ladder.Rungs];
      }
      // Any other feature is a box, see below.
    }
    return BoxLayout.IsMadeOfBoxes(asset.Kind) && BoxLayout.TryLayout(map, openings, pieceIndex, asset, out PieceShape? shape, out _)
      ? shape.Boxes.Select(box => isSphere ? MaterialShape.SphereIn(box.ToStride(piece)) : box.ToStride(piece)).ToArray()
      : [];
  }

  /// <summary>
  /// Lays out a piece of a wall or slab.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="kind">Kind of its asset.</param>
  /// <returns>Its box.</returns>
  private static LevelBox[] OfSurface(LilPiece piece, EnThmAssetKind kind)
  {
    switch (kind)
    {
      case EnThmAssetKind.Panel:
        PanelBoxes panel = PanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
        return [panel.Back, panel.Front];
      case EnThmAssetKind.HalfPanel:
        return [HalfPanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale, HalfPanelLayout.StandOut)];
      default:
        return [FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale)];
    }
  }

  /// <summary>
  /// Lays out an entity.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Its data.</param>
  /// <param name="isSphere">Whether it is a sphere.</param>
  /// <returns>The cube around a sphere, the boards of an open shelf, otherwise the box of its type; without the tab that shows its front.</returns>
  private static IReadOnlyList<LevelBox> OfEntity(LilPiece piece, EntityPieceData data, bool isSphere) =>
    isSphere ? [MaterialShape.SphereIn(EntityLayout.Layout(piece.Position, piece.Rotation, data).Body)]
    : ShelfLayout.IsShelf(data)
      ? ShelfLayout.Layout(piece.Position, piece.Rotation, data).Panels
      : [EntityLayout.Layout(piece.Position, piece.Rotation, data).Body];
}
