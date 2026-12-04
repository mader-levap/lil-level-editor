using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Pieces of one chunk of one space, by their index in <c>map.Pieces</c>.
/// </summary>
/// <param name="SpaceId">Id of the space.</param>
/// <param name="ChunkKey">Chunk key (<see cref="LilSpace.ChunkKeyOf"/>).</param>
/// <param name="PieceIndices">Indices into the map's piece list, in list order.</param>
public sealed record PieceGroup(int SpaceId, LilPoint ChunkKey, IReadOnlyList<int> PieceIndices);

/// <summary>
/// Groups pieces by space and by the chunk of the cell their position lies in: the library stamps
/// exactly that chunk whenever it adds or deletes a piece, so a chunk's group can be redrawn alone.
/// Engine-free.
/// </summary>
public static class PieceGrouping
{
  /// <summary>
  /// Chunk key of the cell holding a piece's position (each coordinate rounded down).
  /// </summary>
  /// <param name="piece">Piece.</param>
  /// <returns>Chunk key.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="piece"/> is null.</exception>
  public static LilPoint ChunkOf(LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(piece);
    var cell = new LilPoint(
      (int)MathF.Floor(piece.Position.X),
      (int)MathF.Floor(piece.Position.Y),
      (int)MathF.Floor(piece.Position.Z));
    return LilSpace.ChunkKeyOf(cell);
  }

  /// <summary>
  /// Groups pieces by space and chunk.
  /// </summary>
  /// <param name="pieces">The map's pieces.</param>
  /// <returns>Groups ordered by space id, then chunk key (X, Y, Z); indices in list order.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="pieces"/> is null.</exception>
  public static IReadOnlyList<PieceGroup> Group(IReadOnlyList<LilPiece> pieces)
  {
    ArgumentNullException.ThrowIfNull(pieces);

    var groups = new SortedDictionary<(int SpaceId, int X, int Y, int Z), List<int>>();
    for (int index = 0; index < pieces.Count; index++)
    {
      LilPiece piece = pieces[index];
      LilPoint chunk = ChunkOf(piece);
      var key = (piece.SpaceId, chunk.X, chunk.Y, chunk.Z);
      if (!groups.TryGetValue(key, out List<int>? indices))
      {
        indices = [];
        groups[key] = indices;
      }
      indices.Add(index);
    }

    var result = new List<PieceGroup>(groups.Count);
    foreach (KeyValuePair<(int SpaceId, int X, int Y, int Z), List<int>> entry in groups)
    {
      result.Add(new PieceGroup(entry.Key.SpaceId, new LilPoint(entry.Key.X, entry.Key.Y, entry.Key.Z), entry.Value));
    }
    return result;
  }
}
