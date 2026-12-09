using System;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Reads a piece's asset key from the map's string table. Engine-free.
/// </summary>
public static class PieceKeys
{
  /// <summary>
  /// Gets a piece's asset key.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>
  /// The key; a placeholder naming the bad index when it is out of range, so the piece is still reported (and drawn
  /// as an unknown key) instead of being dropped.
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static string Resolve(LilMap map, LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);

    int index = piece.AssetKey;
    return index >= 0 && index < map.Strings.Count ? map.Strings[index] : $"<bad key index {index}>";
  }
}
