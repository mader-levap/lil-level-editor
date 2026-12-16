using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One chunk of the debug overlay: its boundary wires and the reservation boxes filed under it.
/// </summary>
/// <param name="SpaceId">Id of the space holding the chunk.</param>
/// <param name="ChunkKey">Chunk key.</param>
/// <param name="Boxes">
/// Reservation boxes whose <see cref="ReservedBox.FirstCell"/> lies in the chunk, in the order they were given; may be
/// empty. A box may reach into neighbouring chunks; it is drawn once, here.
/// </param>
public sealed record OverlayChunk(int SpaceId, LilPoint ChunkKey, IReadOnlyList<ReservedBox> Boxes);

/// <summary>
/// Decides which chunks the debug overlay draws: every chunk a live space has ever changed, plus every chunk holding
/// a reservation box's first cell. Engine-free.
/// </summary>
public static class OverlayChunkPlan
{
  /// <summary>Revision passed to <see cref="LilSpace.ChunksChangedSince"/> to get every chunk ever changed.</summary>
  private const long AllChunksRevision = -1;

  /// <summary>
  /// Collects the overlay chunks of a map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="reservedBoxes">Reservation boxes of the map (see <see cref="ReservedBoxes.Collect"/>).</param>
  /// <returns>Each chunk once, ordered by space id, then chunk key X, Y, Z (deterministic, as in <see cref="PieceGrouping"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <remarks>
  /// Removed spaces add no chunks of their own; a reservation box still adds its chunk whatever its space's state
  /// (<see cref="ReservedBoxes.Collect"/> already skips removed reservations).
  /// </remarks>
  public static IReadOnlyList<OverlayChunk> Collect(LilMap map, IReadOnlyList<ReservedBox> reservedBoxes)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(reservedBoxes);

    var chunks = new SortedDictionary<(int SpaceId, int X, int Y, int Z), List<ReservedBox>>();
    foreach (LilSpace space in map.Spaces)
    {
      if (space.Removed) continue;
      foreach (LilPoint key in space.ChunksChangedSince(AllChunksRevision))
      {
        chunks.TryAdd((space.Id, key.X, key.Y, key.Z), []);
      }
    }

    foreach (ReservedBox box in reservedBoxes)
    {
      LilPoint key = LilSpace.ChunkKeyOf(box.FirstCell);
      var chunkId = (box.SpaceId, key.X, key.Y, key.Z);
      if (!chunks.TryGetValue(chunkId, out List<ReservedBox>? boxes))
      {
        boxes = [];
        chunks[chunkId] = boxes;
      }
      boxes.Add(box);
    }

    var result = new List<OverlayChunk>(chunks.Count);
    foreach (KeyValuePair<(int SpaceId, int X, int Y, int Z), List<ReservedBox>> entry in chunks)
    {
      result.Add(new OverlayChunk(entry.Key.SpaceId, new LilPoint(entry.Key.X, entry.Key.Y, entry.Key.Z), entry.Value));
    }
    return result;
  }
}
