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
/// <param name="Box">Box of its asset, before the scale; null when that has none.</param>
/// <param name="Material">Key of its material; empty for none.</param>
/// <param name="Glass">Key of the material of its glass; null when it has no glass.</param>
/// <param name="Moves">Whether the game may move it.</param>
/// <param name="Drop">How far the sides of its frame reach below the outline, down to the floor; 0 when they end at the outline.</param>
/// <param name="IsPart">Whether it is a further part of the opening, not the opening's own model.</param>
public sealed record OpeningPieceData(int OpeningId, ThmClear Clear, LilInset Frame, float MinY, float MaxY, NumVector2? Anchor, EnOpeningEdges Closes,
                                      PieceBox? Box, string Material, string? Glass, bool Moves, float Drop = 0.0f, bool IsPart = false);

/// <summary>
/// Reads the pieces of doors and windows. Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
/// <remarks>
/// Everything comes from the piece, its asset and that of the opening's own model, but for the floor below a door without a
/// threshold, which is read from the map. Whether the model suits the opening's rect is up to the library.
/// </remarks>
public static class OpeningPieceReader
{
  /// <summary>Name of the slot whose material is the glass: that in the clear area of an opening, or that of a part such as a casement.</summary>
  public const string GlassSlot = "glass";

  /// <summary>
  /// Whether a slot is the glass of a door, window or part of one: a pane, and transparent whatever its material says.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <param name="slot">One of its slots.</param>
  /// <returns>True for glass. Assets of other kinds have none: there a slot of that name is one like the others.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool IsGlass(ThmAsset asset, ThmMaterialSlot slot)
  {
    ArgumentNullException.ThrowIfNull(asset);
    ArgumentNullException.ThrowIfNull(slot);
    return asset.Kind is EnThmAssetKind.Opening or EnThmAssetKind.OpeningPart && slot.Slot == GlassSlot;
  }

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
    if (!TryCheckSource(map, piece, out problem) || !PieceBoxReader.TryReadBox(asset, out PieceBox? box, out problem)) return false;

    ThmAsset? model = asset;
    ThmOpeningComponent? component = null;
    if (asset.Kind == EnThmAssetKind.OpeningPart && !openings.TryFind(map, pieceIndex, out model, out component, out problem)) return false;

    if (model.Clear is not { } clear || !PieceBoxReader.IsPositive(clear.Width) || !PieceBoxReader.IsPositive(clear.Height))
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
      if (IsGlass(asset, slot)) glass ??= slot;
      else body ??= slot;
    }

    EnOpeningPlace place = component?.Place ?? asset.Place;
    float minY = 0.0f, maxY = 0.0f;
    if (place == EnOpeningPlace.Through)
    {
      // The scale stretches it to the thickness of the wall.
      (minY, maxY) = (-0.5f, 0.5f);
    }
    else if (box == null || (glass != null && component == null))
    {
      if (asset.Depth is not { } depth || !PieceBoxReader.IsPositive(depth) || !float.IsFinite(model.FrameProtrusion))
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
                                component?.Moves ?? false, box == null && component?.Anchor == null ? DropOf(map, piece, openings, place, frame, maxY) : 0.0f,
                                component != null);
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
    else return PieceBoxReader.TryCheckScale(piece, out problem);
    return false;
  }

  /// <summary>
  /// How far the sides of a frame reach below its outline, before the piece's scale. A frame without a lower edge ends a little above
  /// the floor, at the top of the threshold if there is one. That fills only the wall itself, so the part in front of the wall would
  /// hang in the air. There the sides go down to the threshold's lower edge, which is the lowest floor, or to that floor when
  /// there is no threshold; what they share with a higher floor or the threshold can't be seen. A part through the wall, such as the
  /// lining, stands on the threshold, and only goes down to the floor without one.
  /// </summary>
  private static float DropOf(LilMap map, LilPiece piece, OpeningPieceIndex openings, EnOpeningPlace place, LilInset frame, float maxY)
  {
    if (frame.MinV > 0.0f) return 0.0f;
    LilOpening opening = map.Openings[piece.Source.Id - 1]; // checked before
    (float Bottom, float MaxY)? threshold = openings.ThresholdOf(opening.Id);
    bool isThrough = place == EnOpeningPlace.Through;
    if (isThrough && threshold != null) return 0.0f;
    if ((threshold?.Bottom ?? DoorFloor.LowestTop(map, opening)) is not { } bottom) return 0.0f;
    // At the front and back, local Y starts at the wall's surface, otherwise in its middle.
    float surface = place == EnOpeningPlace.Middle ? threshold?.MaxY ?? DoorFloor.HalfWall(map, opening) : 0.0f;
    if (!isThrough && !(maxY * piece.Scale.Y > surface)) return 0.0f;
    float drop = (piece.Position.Z - bottom) / piece.Scale.Z;
    return PieceBoxReader.IsPositive(drop) ? drop : 0.0f;
  }

  /// <summary>Whether a frame may have this width: 0 for none.</summary>
  private static bool IsWidth(float value) => float.IsFinite(value) && value >= 0.0f;
}
