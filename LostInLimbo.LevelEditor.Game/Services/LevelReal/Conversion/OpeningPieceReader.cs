using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector2 = System.Numerics.Vector2;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// A box in a piece's own frame, before the piece's scale.
/// </summary>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner.</param>
public readonly record struct PieceBox(NumVector3 Min, NumVector3 Max);

/// <summary>
/// What the editor needs to draw one piece of a door or window, the opening's own model or a further part, besides its
/// transform. All sizes are before the piece's scale and as seen from the piece's own front, so on a piece turned to the back,
/// left and right are already swapped.
/// </summary>
/// <param name="OpeningId">Id of the opening.</param>
/// <param name="Clear">Clear size of the opening.</param>
/// <param name="Frame">Width of the frame around the clear area on each side; U is the piece's X, V its Z.</param>
/// <param name="MinY">Where it starts along local Y; 0 when only its box says so.</param>
/// <param name="MaxY">Where it ends along local Y; 0 when only its box says so.</param>
/// <param name="Anchor">Where its pivot lies in the clear area, as fractions of its size; null for the lower −X corner of the frame's outline.</param>
/// <param name="Closes">Edges of the outline it closes through the whole wall.</param>
/// <param name="Box">Box of its asset; null when that has none.</param>
/// <param name="Material">Key of its material; empty for none.</param>
/// <param name="Glass">Key of the material of its glass; null when it has no glass.</param>
/// <param name="Moves">Whether the game may move it.</param>
public sealed record OpeningPieceData(int OpeningId, ThmClear Clear, LilInset Frame, float MinY, float MaxY, NumVector2? Anchor, EnOpeningEdges Closes,
                                      PieceBox? Box, string Material, string? Glass, bool Moves);

/// <summary>
/// Reads the pieces of doors and windows. Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
/// <remarks>
/// Everything comes from the piece, its asset and that of the opening's own model. The faces and the rect of the opening aren't
/// looked at: whether the model suits them is up to the library.
/// </remarks>
public static class OpeningPieceReader
{
  /// <summary>Name of the slot whose material is the glass in the clear area.</summary>
  public const string GlassSlot = "glass";

  /// <summary>
  /// Reads the data of a piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="openings">Index of the map's openings.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="asset">Its asset, an <see cref="EnThmAssetKind.Opening"/> or <see cref="EnThmAssetKind.OpeningPart"/>.</param>
  /// <param name="data">The data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The asset is of another kind.</exception>
  public static bool TryRead(LilMap map, OpeningPieceIndex openings, int pieceIndex, ThmAsset asset, [NotNullWhen(true)] out OpeningPieceData? data,
                             [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(openings);
    ArgumentNullException.ThrowIfNull(asset);
    if (asset.Kind is not (EnThmAssetKind.Opening or EnThmAssetKind.OpeningPart))
      throw new ArgumentException($"An asset of the kind {asset.Kind} isn't part of an opening.", nameof(asset));
    data = null;
    LilPiece piece = map.Pieces[pieceIndex];
    if (!TryCheckSource(map, piece, out problem) || !TryReadBox(asset, out PieceBox? box, out problem)) return false;

    ThmAsset? model = asset;
    ThmOpeningComponent? component = null;
    if (asset.Kind == EnThmAssetKind.OpeningPart && !openings.TryFind(map, pieceIndex, out model, out component, out problem)) return false;

    if (model.Clear is not { } clear || !IsPositive(clear.Width) || !IsPositive(clear.Height))
    {
      problem = $"the opening's clear size {model.Clear} is not positive";
      return false;
    }
    if (model.Frame is not { } frame || !IsWidth(frame.MinU) || !IsWidth(frame.MinV) || !IsWidth(frame.MaxU) || !IsWidth(frame.MaxV))
    {
      problem = $"the opening's frame {model.Frame} is missing or negative";
      return false;
    }

    ThmMaterialSlot? body = null, glass = null;
    foreach (ThmMaterialSlot slot in asset.MaterialSlots)
    {
      if (component == null && slot.Slot == GlassSlot) glass ??= slot;
      else body ??= slot;
    }

    EnOpeningPlace place = component?.Place ?? asset.Place;
    float minY = 0.0f, maxY = 0.0f;
    if (place == EnOpeningPlace.Through)
    {
      // The scale stretches it to the thickness of the wall.
      (minY, maxY) = (-0.5f, 0.5f);
    }
    else if (box == null || glass != null)
    {
      if (asset.Depth is not { } depth || !IsPositive(depth) || !float.IsFinite(model.FrameProtrusion))
      {
        problem = $"depth {asset.Depth} or protrusion {model.FrameProtrusion} makes no sense";
        return false;
      }
      maxY = place == EnOpeningPlace.Middle ? depth / 2.0f : model.FrameProtrusion;
      minY = maxY - depth;
    }
    if (component?.Anchor is { } anchor && !(float.IsFinite(anchor.X) && float.IsFinite(anchor.Y)))
    {
      problem = $"anchor {anchor} is not finite";
      return false;
    }

    string? material = string.Empty, glassMaterial = null;
    if (body != null && !SlotMaterials.TryResolveSlot(map, piece, asset, body, out material, out problem)) return false;
    if (glass != null && !SlotMaterials.TryResolveSlot(map, piece, asset, glass, out glassMaterial, out problem)) return false;

    // The frame is given as seen from the opening's front, and the back is seen from the other side.
    if (place == EnOpeningPlace.Back) frame = frame with { MinU = frame.MaxU, MaxU = frame.MinU };
    data = new OpeningPieceData(piece.Source.Id, clear, frame, minY, maxY, component?.Anchor, component?.Closes ?? EnOpeningEdges.None, box, material, glassMaterial,
                                component?.Moves ?? false);
    problem = null;
    return true;
  }

  /// <summary>
  /// Checks that a piece was made for an opening of its space, and that its scale is positive.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="problem">What is wrong; otherwise null.</param>
  /// <returns>True when nothing is.</returns>
  internal static bool TryCheckSource(LilMap map, LilPiece piece, [NotNullWhen(false)] out string? problem)
  {
    int id = piece.Source.Id; // openings: id = index + 1
    if (piece.Source.Kind != EnPieceSource.Opening) problem = $"source is {piece.Source.Kind}, not an opening";
    else if (id < 1 || id > map.Openings.Count || map.Openings[id - 1].Removed) problem = $"opening {id} is unknown or removed";
    else if (map.Openings[id - 1].SpaceId != piece.SpaceId) problem = $"opening {id} lies in space {map.Openings[id - 1].SpaceId}, the piece in space {piece.SpaceId}";
    else if (!IsPositive(piece.Scale.X) || !IsPositive(piece.Scale.Y) || !IsPositive(piece.Scale.Z)) problem = $"scale {piece.Scale} is not positive";
    else problem = null;
    return problem == null;
  }

  /// <summary>
  /// Reads the box of an asset that needn't have one.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <param name="box">Its box; null when it has none.</param>
  /// <param name="problem">What is wrong with the box; otherwise null.</param>
  /// <returns>False when the box makes no sense.</returns>
  internal static bool TryReadBox(ThmAsset asset, out PieceBox? box, [NotNullWhen(false)] out string? problem)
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

  /// <summary>Whether a size is above 0 and finite.</summary>
  private static bool IsPositive(float value) => float.IsFinite(value) && value > 0.0f;

  /// <summary>Whether a frame may have this width: 0 for none.</summary>
  private static bool IsWidth(float value) => float.IsFinite(value) && value >= 0.0f;
}
