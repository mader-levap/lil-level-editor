using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Resolves the material slots of a piece's asset to material keys. Engine-free; what can't be resolved is reported with a
/// reason, never guessed.
/// </summary>
public static class SlotMaterials
{
  /// <summary>
  /// Resolves one slot: the material it names or the piece's material it reads, unless the look of the piece replaces it. A slot that takes the
  /// finish of a wall has that whatever the look, and the others only without a wall.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="slot">A slot of the asset.</param>
  /// <param name="key">Material key; empty for none, null when unresolvable.</param>
  /// <param name="problem">Why the slot can't be resolved; otherwise null.</param>
  /// <returns>True when the slot was resolved.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryResolveSlot(LilMap map, LilPiece piece, ThmAsset asset, ThmMaterialSlot slot, [NotNullWhen(true)] out string? key,
                                    [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(slot);
    if (!TryCheckVariant(piece, asset, out problem))
    {
      key = null;
      return false;
    }

    if (HasWallFinish(piece, slot))
    {
      if (!FinishKeys.TryResolve(map, piece.Materials.M0, out key)) problem = $"the wall at the piece has a finish out of range ({piece.Materials.M0})";
      return key != null;
    }

    // Look 0 is the asset itself, look i its variant i − 1.
    if (piece.Variant > 0 && asset.Variants[piece.Variant - 1].Materials.TryGetValue(slot.Slot, out key)) return true;

    if (slot.From is EnThmMaterialSource.Fixed or EnThmMaterialSource.Wall)
    {
      key = slot.Material;
      if (key == null) problem = $"material slot \"{slot.Slot}\" names no material";
      return key != null;
    }

    ushort? finish = slot.Index switch
    {
      0 => piece.Materials.M0,
      1 => piece.Materials.M1,
      2 => piece.Materials.M2,
      _ => null,
    };
    if (finish == null)
    {
      key = null;
      problem = $"material slot \"{slot.Slot}\" reads material {slot.Index} of the piece, which has no such one";
      return false;
    }
    if (FinishKeys.TryResolve(map, finish.Value, out key)) return true;
    problem = $"material {slot.Index} of the piece has an index out of range ({finish})";
    return false;
  }

  /// <summary>
  /// Whether a slot of a piece has the finish of a wall: it takes one, and the piece touches a wall that has one.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="slot">A slot of its asset.</param>
  /// <returns>True when it has.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool HasWallFinish(LilPiece piece, ThmMaterialSlot slot)
  {
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(slot);
    return slot.From == EnThmMaterialSource.Wall && piece.Materials.M0 != 0;
  }

  /// <summary>
  /// Resolves the material of one side of a surface (see <see cref="LilPieceMaterials"/> for how sides are numbered): that of
  /// the slot which reads this number from the piece. Without one, the model has the same material on all sides: that of its
  /// first slot with a fixed material.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="number">Number of the side's material, 0 to 2.</param>
  /// <param name="key">Material key; empty for none, also when the asset has no slot for the side; null when unresolvable.</param>
  /// <param name="problem">Why the material can't be resolved; otherwise null.</param>
  /// <returns>True when the material was resolved.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryResolveSide(LilMap map, LilPiece piece, ThmAsset asset, int number, [NotNullWhen(true)] out string? key,
                                    [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (!TryCheckVariant(piece, asset, out problem))
    {
      key = null;
      return false;
    }

    ThmMaterialSlot? firstFixed = null;
    foreach (ThmMaterialSlot slot in asset.MaterialSlots)
    {
      if (slot.From == EnThmMaterialSource.Piece && slot.Index == number) return TryResolveSlot(map, piece, asset, slot, out key, out problem);
      if (slot.From == EnThmMaterialSource.Fixed) firstFixed ??= slot;
    }
    if (firstFixed != null) return TryResolveSlot(map, piece, asset, firstFixed, out key, out problem);
    key = string.Empty;
    return true;
  }

  /// <summary>
  /// Resolves the material of a model drawn in one: that of its first slot.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="key">Material key; empty for none, also when the asset has no slots; null when unresolvable.</param>
  /// <param name="problem">Why the material can't be resolved; otherwise null.</param>
  /// <returns>True when the material was resolved.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryResolveFirst(LilMap map, LilPiece piece, ThmAsset asset, [NotNullWhen(true)] out string? key, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(asset);
    if (asset.MaterialSlots.Count > 0) return TryResolveSlot(map, piece, asset, asset.MaterialSlots[0], out key, out problem);
    key = TryCheckVariant(piece, asset, out problem) ? string.Empty : null;
    return key != null;
  }

  /// <summary>Whether the asset has the look the piece names.</summary>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  private static bool TryCheckVariant(LilPiece piece, ThmAsset asset, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    bool isKnown = piece.Variant >= 0 && piece.Variant <= asset.Variants.Count;
    problem = isKnown ? null : $"look {piece.Variant} is unknown, the asset has {asset.Variants.Count} variant(s)";
    return isKnown;
  }
}
