using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the level shows: the world it was drawn from.
/// </summary>
/// <param name="RunId">Run id of the drawn world (<c>LilWorld.RunId</c>).</param>
/// <param name="RealizedRevision">Realized revision of the drawn map: the revision its pieces match.</param>
/// <param name="SpaceIds">Ids of the spaces that have drawn pieces.</param>
public sealed record DrawnLevel(long RunId, long RealizedRevision, IReadOnlyCollection<int> SpaceIds);

/// <summary>
/// One chunk of one space.
/// </summary>
/// <param name="SpaceId">Id of the space.</param>
/// <param name="Chunk">Chunk key (<see cref="LilSpace.ChunkKeyOf"/>).</param>
public readonly record struct SpaceChunk(int SpaceId, LilPoint Chunk);

/// <summary>
/// How much of the level to redraw.
/// </summary>
public enum EnRedrawKind
{
  /// <summary>Clear and draw everything.</summary>
  Full,
  /// <summary>Redraw only the listed chunks and drop the listed spaces.</summary>
  Partial,
  /// <summary>The pieces did not change; keep them.</summary>
  Nothing,
}

/// <summary>
/// Plan of one redraw.
/// </summary>
/// <param name="Kind">How much to redraw.</param>
/// <param name="Chunks">Chunks to redraw (only for <see cref="EnRedrawKind.Partial"/>), by space id, then key (X, Y, Z).</param>
/// <param name="RemovedSpaces">Drawn spaces that are now removed or missing (only for <see cref="EnRedrawKind.Partial"/>), ascending.</param>
public sealed record RedrawPlan(EnRedrawKind Kind, IReadOnlyList<SpaceChunk> Chunks, IReadOnlyList<int> RemovedSpaces)
{
  /// <summary>Plan of a full redraw.</summary>
  public static RedrawPlan Full { get; } = new(EnRedrawKind.Full, [], []);

  /// <summary>Plan that keeps the pieces.</summary>
  public static RedrawPlan Nothing { get; } = new(EnRedrawKind.Nothing, [], []);
}

/// <summary>
/// Decides which part of the level to redraw for a newly published world, by the library's chunk revisions.
/// Engine-free.
/// </summary>
/// <remarks>
/// Rules (see <c>LilWorld.RunId</c>): a full redraw when nothing is drawn, the run id is 0 (a loaded world) or
/// differs from the drawn one (a new run counts revisions from the start again and reuses space ids), or the realized
/// revision went down. Pieces are written only by realization, so an unchanged realized revision means unchanged pieces.
/// Otherwise the chunks stamped after the drawn realized revision are redrawn: the library stamps the chunk of a
/// piece's position whenever it adds or deletes the piece, matching <see cref="PieceGrouping.ChunkOf"/>.
/// </remarks>
public static class RedrawPlanner
{
  /// <summary>
  /// Plans the redraw of a world's map.
  /// </summary>
  /// <param name="drawn">What the level shows; null when nothing is drawn.</param>
  /// <param name="runId">Run id of the new world.</param>
  /// <param name="map">Map of the new world.</param>
  /// <returns>The plan.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static RedrawPlan Plan(DrawnLevel? drawn, long runId, LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);

    if (drawn == null || runId == 0 || runId != drawn.RunId || map.RealizedRevision < drawn.RealizedRevision)
      return RedrawPlan.Full;
    if (map.RealizedRevision == drawn.RealizedRevision) return RedrawPlan.Nothing;

    var chunks = new List<SpaceChunk>();
    var liveSpaceIds = new HashSet<int>();
    foreach (LilSpace space in map.Spaces.Where(space => !space.Removed).OrderBy(space => space.Id))
    {
      liveSpaceIds.Add(space.Id);
      chunks.AddRange(space.ChunksChangedSince(drawn.RealizedRevision)
        .OrderBy(key => key.X).ThenBy(key => key.Y).ThenBy(key => key.Z)
        .Select(key => new SpaceChunk(space.Id, key)));
    }

    int[] removedSpaces = drawn.SpaceIds.Where(id => !liveSpaceIds.Contains(id)).Order().ToArray();
    return new RedrawPlan(EnRedrawKind.Partial, chunks, removedSpaces);
  }
}
