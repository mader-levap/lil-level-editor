using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Marker of one point of interest.
/// </summary>
/// <param name="SpaceId">Id of the space holding it.</param>
/// <param name="EntityId">Id of its entity.</param>
/// <param name="Key">Key of the entity's type.</param>
/// <param name="Parts">What to draw, Stride coordinates.</param>
public sealed record PoiMarker(int SpaceId, int EntityId, string Key, SpawnMarkerParts Parts);

/// <summary>
/// Markers of a map's points of interest, with those that could not be read.
/// </summary>
/// <param name="Markers">One marker per point of interest, ordered by space id, then entity id.</param>
/// <param name="Problems">One text per point of interest that could not be read.</param>
public sealed record PoiMarkersResult(IReadOnlyList<PoiMarker> Markers, IReadOnlyList<string> Problems);

/// <summary>
/// Collects the points of interest that the debug overlay marks: so far only the player spawn point
/// (<see cref="EnEntityKind.Spawn"/>). Their pieces are drawn by the overlay instead of the realizer. Engine-free.
/// </summary>
/// <remarks>
/// Entities of kind <see cref="EnEntityKind.Poi"/>, the physical forms of the graph's POIs, are things of the level itself
/// and stay with the realizer.
/// </remarks>
public static class PoiMarkers
{
  /// <summary>
  /// Whether a piece stands for a point of interest, so that the overlay draws it and the realizer must not.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>True for the piece of a live spawn entity.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool IsPoi(LilMap map, LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    if (piece.Source.Kind != EnPieceSource.Entity) return false;

    // Entities: id = index + 1.
    int id = piece.Source.Id;
    return id >= 1 && id <= map.Entities.Count && map.Entities[id - 1] is { Removed: false, Kind: EnEntityKind.Spawn };
  }

  /// <summary>
  /// Collects the markers of a map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Markers and problems.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static PoiMarkersResult Collect(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);

    var markers = new List<PoiMarker>();
    var problems = new List<string>();
    foreach (LilPiece piece in map.Pieces)
    {
      if (!IsPoi(map, piece)) continue;

      if (!PieceTransformCheck.TryCheck(piece, out string? problem)
          || !EntityPieceReader.TryRead(map, piece, out EntityPieceData? data, out problem))
      {
        problems.Add($"point of interest {piece.Source.Id}: {problem}");
        continue;
      }

      markers.Add(new PoiMarker(piece.SpaceId, data.EntityId, data.TypeKey, SpawnMarkerLayout.Layout(piece.Position, piece.Rotation, data)));
    }

    return new PoiMarkersResult([.. markers.OrderBy(marker => marker.SpaceId).ThenBy(marker => marker.EntityId)], problems);
  }
}
