using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to color one notch filler piece, read from the map. Each key colors both sides of the
/// filler perpendicular to one library local axis.
/// </summary>
/// <param name="FinishKeyX">Finish key of the sides perpendicular to local X; empty for no finish.</param>
/// <param name="FinishKeyY">Finish key of the sides perpendicular to local Y; empty for no finish.</param>
/// <param name="FinishKeyZ">Finish key of the sides perpendicular to local Z; empty for no finish.</param>
public sealed record FillerPieceData(string FinishKeyX, string FinishKeyY, string FinishKeyZ)
{
  /// <summary>Whether all sides have the same finish, so one material is enough.</summary>
  public bool HasOneFinish => FinishKeyX == FinishKeyY && FinishKeyX == FinishKeyZ;
}

/// <summary>
/// Reads a notch filler piece's finishes from the map. A notch filler is a box that closes the gap where panels meet:
/// at a room corner, at a wall–slab edge or beside an opening. Engine-free; a broken piece is reported with a reason,
/// never guessed.
/// </summary>
/// <remarks>
/// A filler's source (<c>Cells</c>, or <c>Opening</c> for a strip beside an opening) only tells the library when the
/// filler is stale; its box is the piece's position (minimum corner) and scale (size), laid out by the realizer (for
/// example the placeholder's <c>FillerLayout</c>).
/// </remarks>
public static class FillerPieceReader
{
  /// <summary>
  /// Reads the data of a notch filler piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">A notch filler piece.</param>
  /// <param name="data">The filler data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be read; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, [NotNullWhen(true)] out FillerPieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    data = null;

    if (!IsPositive(piece.Scale.X) || !IsPositive(piece.Scale.Y) || !IsPositive(piece.Scale.Z))
    {
      problem = $"filler size {piece.Scale} is not positive";
      return false;
    }

    LilPieceMaterials materials = piece.Materials;
    if (!FinishKeys.TryResolve(map, materials.M0, out string? keyX)
        || !FinishKeys.TryResolve(map, materials.M1, out string? keyY)
        || !FinishKeys.TryResolve(map, materials.M2, out string? keyZ))
    {
      problem = $"filler has a finish index out of range ({materials.M0}, {materials.M1}, {materials.M2})";
      return false;
    }

    data = new FillerPieceData(keyX, keyY, keyZ);
    problem = null;
    return true;
  }

  /// <summary>Whether a size component is positive and finite.</summary>
  private static bool IsPositive(float value) => float.IsFinite(value) && value > 0.0f;
}
