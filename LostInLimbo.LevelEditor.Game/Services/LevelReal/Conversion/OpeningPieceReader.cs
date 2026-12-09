using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw one opening piece, read from the map.
/// </summary>
/// <param name="OpeningId">Id of the opening.</param>
/// <param name="Kind">Kind of the opening.</param>
/// <param name="Width">Width of the opening's rect along U, metres.</param>
/// <param name="Height">Height of the opening's rect along V, metres.</param>
/// <param name="Depth">Thickness of the boundary the opening cuts, metres.</param>
/// <param name="Inset">Frame margins inside the rect; the clear area is what remains.</param>
public sealed record OpeningPieceData(int OpeningId, EnOpeningKind Kind, float Width, float Height, float Depth, LilInset Inset);

/// <summary>
/// Reads an opening piece's opening, size, depth and inset from the map (UNDERTAKING_03, "Reading pieces").
/// Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
public static class OpeningPieceReader
{
  /// <summary>Index of "no boundary" (open face).</summary>
  private const ushort NoBoundary = 0;

  /// <summary>Size of one cell edge, metres.</summary>
  private const float CellSize = LevelCoordinates.CellSize;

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

    data = new OpeningPieceData(id, opening.Kind, rect.SizeU * CellSize, rect.SizeV * CellSize,
                                thickness, opening.Inset);
    problem = null;
    return true;
  }
}
