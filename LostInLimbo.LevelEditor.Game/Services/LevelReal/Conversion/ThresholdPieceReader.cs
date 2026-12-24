using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw the threshold of a door, besides its transform.
/// </summary>
/// <param name="OpeningId">Id of the door.</param>
/// <param name="Box">Its box before the piece's scale.</param>
/// <param name="BackMaterial">Key of the material at local −Y, behind the door; empty for none.</param>
/// <param name="FrontMaterial">Key of the material at local +Y, before the door; empty for none.</param>
public sealed record ThresholdPieceData(int OpeningId, PieceBox Box, string BackMaterial, string FrontMaterial);

/// <summary>
/// Reads the thresholds of doors: seams made for an opening, which the piece's scale stretches over the gap between the floors
/// and the frame. Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
public static class ThresholdPieceReader
{
  /// <summary>
  /// Box of a threshold whose asset has none: exactly the gap, from the pivot at its lower −X corner, in the middle of the wall.
  /// </summary>
  private static readonly PieceBox Gap = new(new NumVector3(0.0f, -0.5f, 0.0f), new NumVector3(1.0f, 0.5f, 1.0f));

  /// <summary>
  /// Reads the data of a threshold.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset, a <see cref="EnThmAssetKind.Seam"/>.</param>
  /// <param name="data">The data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The asset is of another kind.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, ThmAsset asset, [NotNullWhen(true)] out ThresholdPieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    if (asset.Kind != EnThmAssetKind.Seam) throw new ArgumentException($"An asset of the kind {asset.Kind} is no threshold.", nameof(asset));
    data = null;
    if (!OpeningPieceReader.TryCheckSource(map, piece, out problem) || !OpeningPieceReader.TryReadBox(asset, out PieceBox? box, out problem)
        || !SlotMaterials.TryResolveSide(map, piece, asset, SideOf(asset, 0), out string? back, out problem)
        || !SlotMaterials.TryResolveSide(map, piece, asset, SideOf(asset, 1), out string? front, out problem))
    {
      return false;
    }
    data = new ThresholdPieceData(piece.Source.Id, box ?? Gap, back, front);
    return true;
  }

  /// <summary>
  /// Number of the material a side shows. A threshold that only knows the floor of one side continues that one through the
  /// whole wall.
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
