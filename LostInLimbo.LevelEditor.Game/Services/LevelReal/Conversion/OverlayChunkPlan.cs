using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One chunk of the debug overlay: its boundary wires and the reserved cells inside it.
/// </summary>
/// <param name="SpaceId">Id of the space holding the chunk.</param>
/// <param name="ChunkKey">Chunk key.</param>
/// <param name="Cells">Reserved cells in the chunk, in the order they were given; may be empty.</param>
public sealed record OverlayChunk(int SpaceId, LilPoint ChunkKey, IReadOnlyList<ReservedCell> Cells);

/// <summary>
/// Decides which chunks the debug overlay draws: every chunk a live space has ever changed, plus every chunk holding
/// a reserved cell. Engine-free.
/// </summary>
public static class OverlayChunkPlan
{
  /// <summary>Revision passed to <see cref="LilSpace.ChunksChangedSince"/> to get every chunk ever changed.</summary>
  private const long AllChunksRevision = -1;

  /// <summary>
  /// Collects the overlay chunks of a map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="reservedCells">Reserved cells of the map (see <see cref="ReservedCells.Collect"/>).</param>
  /// <returns>Each chunk once, ordered by space id, then chunk key X, Y, Z (deterministic, as in <see cref="PieceGrouping"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <remarks>
  /// Removed spaces add no chunks of their own; a reserved cell still adds its chunk whatever its space's state
  /// (<see cref="ReservedCells.Collect"/> already skips removed reservations).
  /// </remarks>
  public static IReadOnlyList<OverlayChunk> Collect(LilMap map, IReadOnlyList<ReservedCell> reservedCells)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(reservedCells);

    var chunks = new SortedDictionary<(int SpaceId, int X, int Y, int Z), List<ReservedCell>>();
    foreach (LilSpace space in map.Spaces)
    {
      if (space.Removed) continue;
      foreach (LilPoint key in space.ChunksChangedSince(AllChunksRevision))
      {
        chunks.TryAdd((space.Id, key.X, key.Y, key.Z), []);
      }
    }

    foreach (ReservedCell cell in reservedCells)
    {
      LilPoint key = LilSpace.ChunkKeyOf(cell.Cell);
      var chunkId = (cell.SpaceId, key.X, key.Y, key.Z);
      if (!chunks.TryGetValue(chunkId, out List<ReservedCell>? cells))
      {
        cells = [];
        chunks[chunkId] = cells;
      }
      cells.Add(cell);
    }

    var result = new List<OverlayChunk>(chunks.Count);
    foreach (KeyValuePair<(int SpaceId, int X, int Y, int Z), List<ReservedCell>> entry in chunks)
    {
      result.Add(new OverlayChunk(entry.Key.SpaceId, new LilPoint(entry.Key.X, entry.Key.Y, entry.Key.Z), entry.Value));
    }
    return result;
  }
}
