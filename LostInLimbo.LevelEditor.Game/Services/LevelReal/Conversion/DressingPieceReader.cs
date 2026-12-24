using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw the dressing of a door or window, besides its transform.
/// </summary>
/// <param name="Box">Its box, the piece's scale applied.</param>
/// <param name="Material">Key of its material; empty for none.</param>
public sealed record DressingPieceData(PieceBox Box, string Material);

/// <summary>
/// Reads dressings, such as curtains and number plates: pieces on the wall's surface in the clear area of an opening, with
/// local +Y away from the wall. Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
/// <remarks>
/// Without a box of its own, a dressing covers the clear area along the axes it stretches, from its pivot to the scale. Along
/// the others it is a small marker around the pivot. It stands out farther than the frame and the leaves of its opening, or
/// they would hide it.
/// </remarks>
public static class DressingPieceReader
{
  /// <summary>Size of a dressing without a box along an axis it doesn't stretch, meters.</summary>
  public const float MarkerSize = 0.1f;

  /// <summary>How far a dressing without a box stands out beyond the frame of its opening, meters.</summary>
  public const float Depth = 0.02f;

  /// <summary>
  /// Reads the data of a dressing.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="openings">Index of the map's openings.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset, a <see cref="EnThmAssetKind.Dressing"/>.</param>
  /// <param name="data">The data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The asset is of another kind.</exception>
  public static bool TryRead(LilMap map, OpeningPieceIndex openings, LilPiece piece, ThmAsset asset, [NotNullWhen(true)] out DressingPieceData? data,
                             [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(openings);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    if (asset.Kind != EnThmAssetKind.Dressing) throw new ArgumentException($"An asset of the kind {asset.Kind} is no dressing.", nameof(asset));
    data = null;
    if (!OpeningPieceReader.TryCheckSource(map, piece, out problem) || !PieceBoxReader.TryReadBox(asset, out PieceBox? box, out problem)
        || !SlotMaterials.TryResolveFirst(map, piece, asset, out string? material, out problem))
    {
      return false;
    }

    if (box == null)
    {
      // A plain hole has no model, so nothing stands out of the wall there.
      float protrusion = openings.ModelOf(piece.Source.Id)?.FrameProtrusion ?? 0.0f;
      if (!(float.IsFinite(protrusion) && protrusion >= 0.0f))
      {
        problem = $"the opening's protrusion {protrusion} makes no sense";
        return false;
      }
      (float minX, float maxX) = ExtentAlong(EnThmAxes.X);
      (float minZ, float maxZ) = ExtentAlong(EnThmAxes.Z);
      box = new PieceBox(new NumVector3(minX, 0.0f, minZ), new NumVector3(maxX, protrusion + Depth, maxZ));
    }
    data = new DressingPieceData(box.Value.Scaled(piece.Scale), material);
    problem = null;
    return true;

    (float Min, float Max) ExtentAlong(EnThmAxes axis) => (asset.Stretch & axis) != 0 ? (0.0f, 1.0f) : (-MarkerSize / 2.0f, MarkerSize / 2.0f);
  }
}
