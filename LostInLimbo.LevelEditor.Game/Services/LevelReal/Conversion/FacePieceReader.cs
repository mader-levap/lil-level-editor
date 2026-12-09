using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw one face piece, read from the map.
/// </summary>
/// <param name="Face">The face the piece stands for.</param>
/// <param name="Thickness">Boundary thickness in metres, centred on the face plane.</param>
/// <param name="FinishKeyA">Finish key of side A (facing minus); empty for no finish.</param>
/// <param name="FinishKeyB">Finish key of side B (facing plus); empty for no finish.</param>
public sealed record FacePieceData(LilFaceRef Face, float Thickness, string FinishKeyA, string FinishKeyB);

/// <summary>
/// Reads a face piece's face, thickness and finishes from the map (UNDERTAKING_03, "Reading pieces").
/// Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
public static class FacePieceReader
{
  /// <summary>Index of "no boundary" (open face) in the face boundary field.</summary>
  private const ushort NoBoundary = 0;

  /// <summary>
  /// Reads the data of a face piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">A piece whose source is a face rect.</param>
  /// <param name="data">The face data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be read; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, [NotNullWhen(true)] out FacePieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    data = null;

    if (piece.Source.Kind != EnPieceSource.Faces || piece.Source.Rect is not { } rect)
    {
      problem = $"source is {piece.Source.Kind}, not a face rect";
      return false;
    }

    // Spaces: id = index + 1.
    int spaceIndex = piece.SpaceId - 1;
    if (spaceIndex < 0 || spaceIndex >= map.Spaces.Count || map.Spaces[spaceIndex].Removed)
    {
      problem = $"space {piece.SpaceId} is unknown or removed";
      return false;
    }

    LilFaceRef faceRef = rect.GetFace(rect.MinU, rect.MinV);
    LilSpace space = map.Spaces[spaceIndex];
    LilFace face = space.GetFace(faceRef);
    if (face.BoundaryType == NoBoundary || face.BoundaryType >= map.BoundaryTypes.Count)
    {
      problem = $"face {faceRef.Cell}/{faceRef.Axis} has boundary type {face.BoundaryType} (open or out of range)";
      return false;
    }

    float thickness = map.BoundaryTypes[face.BoundaryType].Thickness;
    if (!(float.IsFinite(thickness) && thickness > 0.0f))
    {
      problem = $"face {faceRef.Cell}/{faceRef.Axis} has boundary type {face.BoundaryType} with thickness {thickness} (must be positive)";
      return false;
    }

    if (!FinishKeys.TryResolve(map, face.FinishA, out string? finishKeyA) || !FinishKeys.TryResolve(map, face.FinishB, out string? finishKeyB))
    {
      problem = $"face {faceRef.Cell}/{faceRef.Axis} has a finish index out of range ({face.FinishA}, {face.FinishB})";
      return false;
    }

    data = new FacePieceData(faceRef, thickness, finishKeyA, finishKeyB);
    problem = null;
    return true;
  }
}
