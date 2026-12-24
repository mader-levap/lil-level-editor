using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// A box in a piece's own frame.
/// </summary>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner.</param>
public readonly record struct PieceBox(NumVector3 Min, NumVector3 Max)
{
  /// <summary>
  /// Applies a piece's scale.
  /// </summary>
  /// <param name="scale">The scale; each component is positive.</param>
  /// <returns>The scaled box.</returns>
  public PieceBox Scaled(NumVector3 scale) => new(Min * scale, Max * scale);
}

/// <summary>
/// Checks shared by the readers of pieces whose size comes from their asset's box and their scale. Engine-free.
/// </summary>
internal static class PieceBoxReader
{
  /// <summary>
  /// Reads the box of an asset that needn't have one.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <param name="box">Its box before the piece's scale; null when it has none.</param>
  /// <param name="problem">What is wrong with the box; otherwise null.</param>
  /// <returns>False when the box makes no sense.</returns>
  public static bool TryReadBox(ThmAsset asset, out PieceBox? box, [NotNullWhen(false)] out string? problem)
  {
    box = null;
    problem = null;
    if (asset.BoxMin == null && asset.BoxMax == null) return true;
    if (asset.BoxMin is { } min && asset.BoxMax is { } max && IsPositive(max.X - min.X) && IsPositive(max.Y - min.Y) && IsPositive(max.Z - min.Z))
    {
      box = new PieceBox(min, max);
      return true;
    }
    problem = $"the asset's box {asset.BoxMin} to {asset.BoxMax} makes no sense";
    return false;
  }

  /// <summary>
  /// Checks that a piece's scale is positive and finite along every axis.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="problem">What is wrong; otherwise null.</param>
  /// <returns>True when nothing is.</returns>
  public static bool TryCheckScale(LilPiece piece, [NotNullWhen(false)] out string? problem)
  {
    bool isSound = IsPositive(piece.Scale.X) && IsPositive(piece.Scale.Y) && IsPositive(piece.Scale.Z);
    problem = isSound ? null : $"scale {piece.Scale} is not positive";
    return isSound;
  }

  /// <summary>Whether a size is above 0 and finite.</summary>
  public static bool IsPositive(float value) => float.IsFinite(value) && value > 0.0f;
}
