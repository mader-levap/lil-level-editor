using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw one feature piece, read from the map. Its size comes from the piece's scale.
/// </summary>
/// <param name="FeatureId">Id of the feature.</param>
/// <param name="Kind">Kind of the feature.</param>
/// <param name="Shape">Shape of the feature (stairs only; <see cref="EnFeatureShape.None"/> for other kinds).</param>
public sealed record FeaturePieceData(int FeatureId, EnFeatureKind Kind, EnFeatureShape Shape);

/// <summary>
/// Reads a feature piece's feature from the map and checks its scale (UNDERTAKING_03, "Reading pieces").
/// Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
public static class FeaturePieceReader
{
  /// <summary>
  /// Reads the data of a feature piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">A piece whose source is a feature.</param>
  /// <param name="data">The feature data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be read; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, [NotNullWhen(true)] out FeaturePieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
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

    // The layouts size the feature from the scale: every component must be a positive, finite size.
    NumVector3 scale = piece.Scale;
    if (!(IsSize(scale.X) && IsSize(scale.Y) && IsSize(scale.Z)))
    {
      problem = $"feature {id} has scale {scale} (each component must be positive and finite)";
      return false;
    }

    data = new FeaturePieceData(id, feature.Kind, feature.Shape);
    problem = null;
    return true;
  }

  /// <summary>Whether a value is a usable size: positive and finite.</summary>
  private static bool IsSize(float value) => float.IsFinite(value) && value > 0.0f;
}
