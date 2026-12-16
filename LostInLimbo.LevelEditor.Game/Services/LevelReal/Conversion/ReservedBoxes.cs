using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// The box one reservation keeps clear.
/// </summary>
/// <param name="SpaceId">Id of the space holding the reservation.</param>
/// <param name="EntityId">Id of the reservation entity.</param>
/// <param name="Key">Key of the reservation's type (its purpose, e.g. <c>reserve.clearance.door</c>).</param>
/// <param name="FirstCell">Minimum cell of the reservation's footprint; the overlay files the box under its chunk.</param>
/// <param name="Min">Minimum corner of the world box, metres, library axes.</param>
/// <param name="Max">Maximum corner of the world box, metres, library axes; may equal <paramref name="Min"/> on one axis for a flat reservation.</param>
public sealed record ReservedBox(int SpaceId, int EntityId, string Key, LilPoint FirstCell, NumVector3 Min, NumVector3 Max);

/// <summary>
/// Reservation boxes of a map, with the reservations that could not be read.
/// </summary>
/// <param name="Boxes">One box per live reservation, ordered by space id, then entity id.</param>
/// <param name="Problems">One text per reservation that could not be read.</param>
public sealed record ReservedBoxesResult(IReadOnlyList<ReservedBox> Boxes, IReadOnlyList<string> Problems);

/// <summary>
/// Collects the boxes kept clear by reservations (<see cref="EnEntityKind.Reserve"/> entities, which have no pieces)
/// for the debug overlay. Since UNDERTAKING_03a C2 a reservation's box (not only its cells) is what other entities'
/// drawn boxes must keep out of, so the overlay shows that box: <see cref="EntityFootprint.WorldBox"/>, the same box
/// the library tests against. Overlapping reservations each give their own box. Engine-free.
/// </summary>
public static class ReservedBoxes
{
  /// <summary>
  /// Collects the reservation boxes of a map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Reservation boxes and problems.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static ReservedBoxesResult Collect(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);

    var boxes = new List<ReservedBox>();
    var problems = new List<string>();

    foreach (LilEntity entity in map.Entities)
    {
      if (entity.Removed || entity.Kind != EnEntityKind.Reserve) continue;

      if (!EntityTypeReader.TryRead(map, entity.Id, entity.Type, out EntityTypeData? type, out string? problem))
      {
        problems.Add($"reservation {entity.Id}: {problem}");
        continue;
      }

      LilBox footprint;
      (NumVector3 Min, NumVector3 Max) world;
      try
      {
        footprint = EntityFootprint.Cells(entity, type.Type);
        world = EntityFootprint.WorldBox(entity, type.Type);
      }
      catch (ArgumentException exception)
      {
        // Broken entity data (for example a non-finite position): reported, not drawn.
        problems.Add($"reservation {entity.Id}: {exception.Message}");
        continue;
      }

      boxes.Add(new ReservedBox(entity.SpaceId, entity.Id, type.Key, footprint.Min, world.Min, world.Max));
    }

    ReservedBox[] ordered = boxes.OrderBy(box => box.SpaceId).ThenBy(box => box.EntityId).ToArray();
    return new ReservedBoxesResult(ordered, problems);
  }
}
