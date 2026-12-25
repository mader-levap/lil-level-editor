using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Lays out the pieces that are made of boxes, whatever their kind. Engine-free.
/// </summary>
public static class BoxLayout
{
  /// <summary>
  /// Whether the pieces of a kind of asset are laid out here.
  /// </summary>
  /// <param name="kind">Kind of the asset.</param>
  /// <returns>True for the models and parts of openings, seams, dressings and features.</returns>
  public static bool IsMadeOfBoxes(EnThmAssetKind kind) =>
    kind is EnThmAssetKind.Opening or EnThmAssetKind.OpeningPart or EnThmAssetKind.Seam or EnThmAssetKind.Dressing or EnThmAssetKind.Feature;

  /// <summary>
  /// Reads a piece and lays it out.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="openings">Index of the map's openings.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="asset">Its asset, of a kind accepted by <see cref="IsMadeOfBoxes"/>.</param>
  /// <param name="shape">What to draw; null for a broken piece.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when the piece can be drawn.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The asset is of another kind.</exception>
  public static bool TryLayout(LilMap map, OpeningPieceIndex openings, int pieceIndex, ThmAsset asset, [NotNullWhen(true)] out PieceShape? shape,
                               [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(asset);
    shape = null;
    LilPiece piece = map.Pieces[pieceIndex];
    switch (asset.Kind)
    {
      case EnThmAssetKind.Opening or EnThmAssetKind.OpeningPart:
        if (!OpeningPieceReader.TryRead(map, openings, pieceIndex, asset, out OpeningPieceData? opening, out problem)) return false;
        if (HandleLayout.IsHandle(asset))
        {
          // Its size can't be guessed: without a box, a part at an anchor fills the clear area.
          problem = opening.Box == null ? "a handle needs a box" : null;
          if (opening.Box is { } handle) shape = HandleLayout.Layout(handle.Scaled(piece.Scale), opening.Material);
          return problem == null;
        }
        shape = OpeningLayout.Layout(opening, piece.Scale) with { IsDoorLeaf = IsDoorLeaf(map, opening) };
        return true;
      case EnThmAssetKind.Seam:
        if (!SeamPieceReader.TryRead(map, piece, asset, out SeamPieceData? seam, out problem)) return false;
        shape = Layout(seam);
        return true;
      case EnThmAssetKind.Dressing:
        if (!DressingPieceReader.TryRead(map, openings, piece, asset, out DressingPieceData? dressing, out problem)) return false;
        shape = Layout(dressing.Box, dressing.Material);
        return true;
      case EnThmAssetKind.Feature:
        if (!FeaturePieceReader.TryRead(map, piece, asset, out FeaturePieceData? feature, out problem)) return false;
        shape = Layout(feature.Box, feature.Material);
        return true;
      default:
        throw new ArgumentException($"An asset of the kind {asset.Kind} isn't made of boxes.", nameof(asset));
    }
  }

  /// <summary>
  /// Lays out a seam: one box, or one for each side when they show different materials. The underside of a strip lies on its
  /// surface.
  /// </summary>
  /// <param name="data">Its data.</param>
  /// <returns>What to draw.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static PieceShape Layout(SeamPieceData data)
  {
    ArgumentNullException.ThrowIfNull(data);
    (NumVector3 min, NumVector3 max) = (data.Box.Min, data.Box.Max);
    bool isThreshold = data.Across == EnDimension.Y;
    EnPieceSides below = !isThreshold && min.Y <= 0.0f ? EnPieceSides.MinY : EnPieceSides.None;
    (float from, float to) = isThreshold ? (min.Y, max.Y) : (min.Z, max.Z);
    if (data.MinMaterial == data.MaxMaterial || to <= 0.0f) return new PieceShape([new ShapeBox(data.MinMaterial, min, max, below)], Glass: null);
    if (from >= 0.0f) return new PieceShape([new ShapeBox(data.MaxMaterial, min, max, below)], Glass: null);

    // The materials meet at 0, where each half covers the other.
    (NumVector3 middleMax, NumVector3 middleMin) = isThreshold ? (max with { Y = 0.0f }, min with { Y = 0.0f }) : (max with { Z = 0.0f }, min with { Z = 0.0f });
    (EnPieceSides minSide, EnPieceSides maxSide) = isThreshold ? (EnPieceSides.MinY, EnPieceSides.MaxY) : (EnPieceSides.MinZ, EnPieceSides.MaxZ);
    return new PieceShape([new ShapeBox(data.MinMaterial, min, middleMax, below | maxSide), new ShapeBox(data.MaxMaterial, middleMin, max, below | minSide)], Glass: null);
  }

  /// <summary>
  /// Whether a piece is a leaf of a door: a part of a doorway that the game may move, and no handle. It fills a box, its own or the
  /// clear area; a frame or strips along the edges are no leaf.
  /// </summary>
  private static bool IsDoorLeaf(LilMap map, OpeningPieceData data) =>
    data.Moves && (data.Box != null || data.Anchor != null) && map.Openings[data.OpeningId - 1].Kind == EnOpeningKind.Doorway;

  /// <summary>A shape of one box.</summary>
  private static PieceShape Layout(PieceBox box, string material) => new([new ShapeBox(material, box.Min, box.Max)], Glass: null);
}
