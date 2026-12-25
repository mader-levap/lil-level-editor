using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw a seam, besides its transform.
/// </summary>
/// <param name="Box">Its box, the piece's scale applied.</param>
/// <param name="Across">Local axis from one of the joined surfaces to the other; the materials meet at 0.</param>
/// <param name="MinMaterial">Key of the material toward minus; empty for none.</param>
/// <param name="MaxMaterial">Key of the material toward plus; empty for none.</param>
public sealed record SeamPieceData(PieceBox Box, EnDimension Across, string MinMaterial, string MaxMaterial);

/// <summary>
/// Reads seams: strips along an edge where a surface goes on in another look, and the thresholds of doors. Engine-free; a broken
/// piece is reported with a reason, never guessed.
/// </summary>
/// <remarks>
/// A strip lies on its surface with the edge along local X, so its two surfaces are at −Z and +Z. A threshold goes through the
/// wall, with the floor behind the door at −Y and the one before it at +Y; its scale stretches it over the gap between the
/// floors and the frame.
/// </remarks>
public static class SeamPieceReader
{
  /// <summary>Box of a strip whose asset has none: along the whole edge, 6 cm wide and 1 cm high.</summary>
  private static readonly PieceBox Strip = new(new NumVector3(0.0f, 0.0f, -0.03f), new NumVector3(1.0f, 0.01f, 0.03f));

  /// <summary>
  /// Box of a threshold whose asset has none: exactly the gap, from the pivot at its lower −X corner, in the middle of the wall.
  /// </summary>
  internal static readonly PieceBox Gap = new(new NumVector3(0.0f, -0.5f, 0.0f), new NumVector3(1.0f, 0.5f, 1.0f));

  /// <summary>
  /// Reads the data of a seam.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset, a <see cref="EnThmAssetKind.Seam"/>.</param>
  /// <param name="data">The data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The asset is of another kind.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, ThmAsset asset, [NotNullWhen(true)] out SeamPieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    if (asset.Kind != EnThmAssetKind.Seam) throw new ArgumentException($"An asset of the kind {asset.Kind} is no seam.", nameof(asset));
    data = null;
    if (piece.Source.Kind is not (EnPieceSource.Cells or EnPieceSource.Opening))
    {
      problem = $"source is {piece.Source.Kind}, not cells or an opening";
      return false;
    }

    bool isThreshold = IsThreshold(piece);
    if (!(isThreshold ? OpeningPieceReader.TryCheckSource(map, piece, out problem) : PieceBoxReader.TryCheckScale(piece, out problem))
        || !PieceBoxReader.TryReadBox(asset, out PieceBox? box, out problem)
        || !SlotMaterials.TryResolveSide(map, piece, asset, SideOf(asset, 0), out string? minMaterial, out problem)
        || !SlotMaterials.TryResolveSide(map, piece, asset, SideOf(asset, 1), out string? maxMaterial, out problem))
    {
      return false;
    }
    data = new SeamPieceData((box ?? (isThreshold ? Gap : Strip)).Scaled(piece.Scale), isThreshold ? EnDimension.Y : EnDimension.Z, minMaterial, maxMaterial);
    return true;
  }

  /// <summary>
  /// Whether a seam is the threshold of a door: it was made for an opening.
  /// </summary>
  /// <param name="piece">A piece whose asset is a <see cref="EnThmAssetKind.Seam"/>.</param>
  /// <returns>True for a threshold.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="piece"/> is null.</exception>
  public static bool IsThreshold(LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(piece);
    return piece.Source.Kind == EnPieceSource.Opening;
  }

  /// <summary>
  /// Number of the material a side shows. A seam that only knows the material of one side has it on both.
  /// </summary>
  private static int SideOf(ThmAsset asset, int number)
  {
    int other = 1 - number;
    bool hasOther = false;
    foreach (ThmMaterialSlot slot in asset.MaterialSlots)
    {
      if (slot.From == EnThmMaterialSource.Fixed || slot.Index == number) return number;
      hasOther |= slot.Index == other;
    }
    return hasOther ? other : number;
  }
}
