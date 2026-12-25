using System;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Lays out the handles of doors as boxes: a bar through the leaf, and a lever at each end of it. Engine-free.
/// </summary>
/// <remarks>
/// A handle is an asset of its own, told by its tag. Its box says where it is and how large, for both sides of the leaf together.
/// Its pivot is that of the leaf, at the hinges, so both swing together when the game turns each piece around its pivot.
/// </remarks>
public static class HandleLayout
{
  /// <summary>Tag of an asset that is a handle.</summary>
  public const string Tag = "t.handle";

  /// <summary>Thickness of a lever, meters, unless the handle is too shallow for it.</summary>
  public const float LeverDepth = 0.02f;

  /// <summary>Greatest part of the handle's depth that one lever takes, so that some of the bar is left.</summary>
  public const float MaxLeverShare = 0.25f;

  /// <summary>
  /// Whether an asset is a handle.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <returns>True when it has the tag.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="asset"/> is null.</exception>
  public static bool IsHandle(ThmAsset asset)
  {
    ArgumentNullException.ThrowIfNull(asset);
    return asset.Tags.Contains(Tag, StringComparer.Ordinal);
  }

  /// <summary>
  /// Lays out a handle. The levers are as long as its box and point to the hinges; the bar is at their other end.
  /// </summary>
  /// <param name="box">Its box, the piece's scale applied.</param>
  /// <param name="material">Key of its material; empty for none.</param>
  /// <returns>What to draw.</returns>
  public static PieceShape Layout(PieceBox box, string material)
  {
    (NumVector3 min, NumVector3 max) = (box.Min, box.Max);
    float lever = MathF.Min(LeverDepth, (max.Y - min.Y) * MaxLeverShare);
    (float back, float front) = (min.Y + lever, max.Y - lever);
    float barWidth = MathF.Min(max.Z - min.Z, max.X - min.X);
    // The pivot is at the hinges.
    bool isHingedAtMin = MathF.Abs(min.X) <= MathF.Abs(max.X);
    (float barMin, float barMax) = isHingedAtMin ? (max.X - barWidth, max.X) : (min.X, min.X + barWidth);
    return new PieceShape(
    [
      new ShapeBox(material, new NumVector3(barMin, back, min.Z), new NumVector3(barMax, front, max.Z), EnPieceSides.MinY | EnPieceSides.MaxY),
      new ShapeBox(material, min, max with { Y = back }),
      new ShapeBox(material, min with { Y = front }, max),
    ], Glass: null);
  }
}
