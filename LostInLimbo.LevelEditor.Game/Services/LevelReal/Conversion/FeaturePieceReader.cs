using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw one feature piece, besides its transform.
/// </summary>
/// <param name="FeatureId">Id of the feature.</param>
/// <param name="Kind">Kind of the feature.</param>
/// <param name="Shape">Shape of stairs; none for other kinds.</param>
/// <param name="Box">Its box, the piece's scale applied.</param>
/// <param name="Material">Key of its material; empty for none.</param>
public sealed record FeaturePieceData(int FeatureId, EnFeatureKind Kind, EnFeatureShape Shape, PieceBox Box, string Material)
{
  /// <summary>Whether it is a straight staircase, drawn as steps.</summary>
  public bool IsStraightStairs => Kind == EnFeatureKind.Stairs && Shape == EnFeatureShape.Straight;

  /// <summary>Whether it is a ladder, drawn as rails and rungs.</summary>
  public bool IsLadder => Kind == EnFeatureKind.Ladder;

  /// <summary>Its size: width, length or depth, and height, meters.</summary>
  public NumVector3 Size => Box.Max - Box.Min;

  /// <summary>
  /// Gets the point stairs climb from and a ladder stands at: the middle of the box's lower edge at −Y, wherever the pivot is.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <returns>The point, library frame.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="piece"/> is null.</exception>
  public NumVector3 FootOf(LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(piece);
    return piece.Position + NumVector3.Transform(new NumVector3((Box.Min.X + Box.Max.X) / 2.0f, Box.Min.Y, Box.Min.Z), piece.Rotation);
  }
}

/// <summary>
/// Reads a feature piece's feature from the map and its size from its asset and scale. Engine-free; a broken piece is reported
/// with a reason, never guessed.
/// </summary>
public static class FeaturePieceReader
{
  /// <summary>
  /// Reads the data of a feature piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset, a <see cref="EnThmAssetKind.Feature"/>.</param>
  /// <param name="data">The feature data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be read; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The asset is of another kind.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, ThmAsset asset, [NotNullWhen(true)] out FeaturePieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    if (asset.Kind != EnThmAssetKind.Feature) throw new ArgumentException($"An asset of the kind {asset.Kind} is no feature.", nameof(asset));
    data = null;

    if (piece.Source.Kind != EnPieceSource.Feature)
    {
      problem = $"source is {piece.Source.Kind}, not a feature";
      return false;
    }

    // Features: id = index + 1.
    int id = piece.Source.Id;
    if (id < 1 || id > map.Features.Count || map.Features[id - 1].Removed)
    {
      problem = $"feature {id} is unknown or removed";
      return false;
    }

    LilFeature feature = map.Features[id - 1];
    if (feature.SpaceId != piece.SpaceId)
    {
      problem = $"feature {id} lies in space {feature.SpaceId}, the piece in space {piece.SpaceId}";
      return false;
    }

    int spaceIndex = feature.SpaceId - 1;
    if (spaceIndex < 0 || spaceIndex >= map.Spaces.Count || map.Spaces[spaceIndex].Removed)
    {
      problem = $"space {feature.SpaceId} of feature {id} is unknown or removed";
      return false;
    }

    if (!PieceBoxReader.TryCheckScale(piece, out problem) || !PieceBoxReader.TryReadBox(asset, out PieceBox? box, out problem)
        || !SlotMaterials.TryResolveFirst(map, piece, asset, out string? material, out problem))
    {
      return false;
    }
    if (box == null)
    {
      problem = "the asset has no box, so its size is unknown";
      return false;
    }

    data = new FeaturePieceData(id, feature.Kind, feature.Shape, box.Value.Scaled(piece.Scale), material);
    if (PieceBoxReader.IsPositive(data.Size.X) && PieceBoxReader.IsPositive(data.Size.Y) && PieceBoxReader.IsPositive(data.Size.Z)) return true;
    problem = $"scale {piece.Scale} makes the size {data.Size}";
    data = null;
    return false;
  }
}
