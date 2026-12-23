using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw one opening piece, read from the map.
/// </summary>
/// <param name="OpeningId">Id of the opening.</param>
/// <param name="Kind">Kind of the opening.</param>
/// <param name="Width">Width of the piece along U, metres: the opening's rect less what perpendicular boundaries cover.</param>
/// <param name="Height">Height of the piece along V, metres.</param>
/// <param name="Depth">Thickness of the boundary the opening cuts, metres.</param>
/// <param name="Inset">Frame margins inside the piece (the opening's rect-relative inset less each edge's trim, at least 0);
/// the clear area is what remains.</param>
/// <param name="FrameProtrusion">How far the frame stands out of each wall surface, metres; 0 = flush.</param>
/// <param name="Finishes">Finishes of the faces the opening cuts.</param>
public sealed record OpeningPieceData(int OpeningId, EnOpeningKind Kind, float Width, float Height, float Depth, LilInset Inset,
                                      float FrameProtrusion, OpeningFinishes Finishes);

/// <summary>
/// Reads an opening piece's opening, size, depth, inset, frame protrusion and finishes from the map (UNDERTAKING_03, "Reading pieces").
/// Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
/// <remarks>
/// The library draws an opening over its rect less the strips perpendicular boundaries cover (a wall at a corner, a
/// slab above or below): the piece's position is the trimmed minimum corner and its scale the trimmed size. The
/// opening's inset stays measured from the rect, so each margin is rebased onto the piece by subtracting how far that
/// piece edge lies inside the rect's (its trim); a margin the trim swallows becomes 0.
/// </remarks>
public static class OpeningPieceReader
{
  /// <summary>Index of "no boundary" (open face).</summary>
  private const ushort NoBoundary = 0;

  /// <summary>Size of one cell edge, metres.</summary>
  private const float CellSize = LevelCoordinates.CellSize;

  /// <summary>Upper limit (exclusive) of a frame's protrusion, metres: the library's rule for <see cref="LilOpening.FrameProtrusion"/>.</summary>
  private const float MaxFrameProtrusion = 0.5f;

  /// <summary>How far a piece edge may lie outside its opening's rect (float noise), metres.</summary>
  private const float EdgeTolerance = 1e-4f;

  /// <summary>
  /// Reads the data of an opening piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">A piece whose source is an opening.</param>
  /// <param name="data">The opening data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be read; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, [NotNullWhen(true)] out OpeningPieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    data = null;

    if (piece.Source.Kind != EnPieceSource.Opening)
    {
      problem = $"source is {piece.Source.Kind}, not an opening";
      return false;
    }

    // Openings: id = index + 1.
    int id = piece.Source.Id;
    if (id < 1 || id > map.Openings.Count || map.Openings[id - 1].Removed)
    {
      problem = $"opening {id} is unknown or removed";
      return false;
    }

    LilOpening opening = map.Openings[id - 1];
    if (opening.SpaceId != piece.SpaceId)
    {
      problem = $"opening {id} lies in space {opening.SpaceId}, the piece in space {piece.SpaceId}";
      return false;
    }

    int spaceIndex = opening.SpaceId - 1;
    if (spaceIndex < 0 || spaceIndex >= map.Spaces.Count || map.Spaces[spaceIndex].Removed)
    {
      problem = $"space {opening.SpaceId} of opening {id} is unknown or removed";
      return false;
    }

    // Every face of the rect carries the same boundary type; the first one gives the depth.
    LilFaceRect rect = opening.Rect;
    ushort boundaryType = map.Spaces[spaceIndex].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
    if (boundaryType == NoBoundary || boundaryType >= map.BoundaryTypes.Count)
    {
      problem = $"opening {id} cuts boundary type {boundaryType} (open or out of range)";
      return false;
    }

    float thickness = map.BoundaryTypes[boundaryType].Thickness;
    if (!(float.IsFinite(thickness) && thickness > 0.0f))
    {
      problem = $"opening {id} cuts boundary type {boundaryType} with thickness {thickness} (must be positive)";
      return false;
    }

    if (!opening.Inset.IsValidFor(rect))
    {
      problem = $"opening {id} has an inset that leaves no clear area";
      return false;
    }

    float protrusion = opening.FrameProtrusion;
    if (!(protrusion >= 0.0f && protrusion < MaxFrameProtrusion)) // NaN fails too.
    {
      problem = $"opening {id} has frame protrusion {protrusion} (must be at least 0 and below {MaxFrameProtrusion})";
      return false;
    }

    // The piece's size is the trimmed rect's.
    float width = piece.Scale.X * CellSize, height = piece.Scale.Z * CellSize;
    if (!(float.IsFinite(width) && width > 0.0f && float.IsFinite(height) && height > 0.0f))
    {
      problem = $"opening {id}'s piece has scale {piece.Scale} (its width and height must be positive)";
      return false;
    }

    // How far each piece edge lies inside the rect's edge, metres.
    LilPoint corner = FaceAddressing.ToPoint(rect.Axis, rect.Plane, rect.MinU, rect.MinV);
    NumVector3 offset = (piece.Position - new NumVector3(corner.X, corner.Y, corner.Z)) * CellSize;
    float trimMinU = Along(offset, rect.Axis.GetU()), trimMinV = Along(offset, rect.Axis.GetV());
    float trimMaxU = rect.SizeU * CellSize - trimMinU - width, trimMaxV = rect.SizeV * CellSize - trimMinV - height;
    if (Math.Min(Math.Min(trimMinU, trimMaxU), Math.Min(trimMinV, trimMaxV)) < -EdgeTolerance)
    {
      problem = $"opening {id}'s piece (at {piece.Position}, scale {piece.Scale}) reaches outside its rect";
      return false;
    }

    LilInset rectInset = opening.Inset;
    var inset = new LilInset(Rebase(rectInset.MinU, trimMinU), Rebase(rectInset.MinV, trimMinV),
                             Rebase(rectInset.MaxU, trimMaxU), Rebase(rectInset.MaxV, trimMaxV));
    if (!(inset.MinU + inset.MaxU < width && inset.MinV + inset.MaxV < height))
    {
      problem = $"opening {id}'s inset leaves no clear area in its piece";
      return false;
    }

    if (!TryReadFinishes(map, map.Spaces[spaceIndex], rect, out string[]? keysA, out string[]? keysB))
    {
      problem = $"opening {id} cuts a face with a finish index out of range";
      return false;
    }

    var finishes = new OpeningFinishes(rect.Axis, rect.SizeU, rect.SizeV, trimMinU / CellSize, trimMinV / CellSize, keysA, keysB);
    data = new OpeningPieceData(id, opening.Kind, width, height, thickness, inset, protrusion, finishes);
    problem = null;
    return true;
  }

  /// <summary>
  /// Reads the finish keys of every face of a rect, in the order <see cref="OpeningFinishes"/> wants.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="space">The rect's space.</param>
  /// <param name="rect">The rect.</param>
  /// <param name="keysA">Keys of side A; null when unresolvable.</param>
  /// <param name="keysB">Keys of side B; null when unresolvable.</param>
  /// <returns>False when a finish index is out of range.</returns>
  private static bool TryReadFinishes(LilMap map, LilSpace space, LilFaceRect rect, [NotNullWhen(true)] out string[]? keysA,
                                      [NotNullWhen(true)] out string[]? keysB)
  {
    string[] readA = new string[rect.SizeU * rect.SizeV], readB = new string[readA.Length];
    keysA = keysB = null;
    for (int index = 0; index < readA.Length; index++)
    {
      LilFace face = space.GetFace(rect.GetFace(rect.MinU + index % rect.SizeU, rect.MinV + index / rect.SizeU));
      if (!FinishKeys.TryResolve(map, face.FinishA, out string? keyA) || !FinishKeys.TryResolve(map, face.FinishB, out string? keyB)) return false;
      (readA[index], readB[index]) = (keyA, keyB);
    }
    (keysA, keysB) = (readA, readB);
    return true;
  }

  /// <summary>The component of a vector along an axis.</summary>
  private static float Along(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>A rect-relative margin rebased onto a piece edge that lies <paramref name="trim"/> inside the rect's; at least 0.</summary>
  private static float Rebase(float margin, float trim) => Math.Max(0.0f, margin - Math.Max(0.0f, trim));
}
