using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One cell kept clear by at least one reservation.
/// </summary>
/// <param name="SpaceId">Id of the space holding the cell.</param>
/// <param name="Cell">The cell.</param>
/// <param name="Keys">Keys of the reservation types that reserve the cell; distinct, sorted ordinally.</param>
public sealed record ReservedCell(int SpaceId, LilPoint Cell, IReadOnlyList<string> Keys);

/// <summary>
/// Reserved cells of a map, with the reservations that could not be read.
/// </summary>
/// <param name="Cells">Each reserved cell once, ordered by space id, then cell X, Y, Z.</param>
/// <param name="Problems">One text per reservation that could not be read.</param>
public sealed record ReservedCellsResult(IReadOnlyList<ReservedCell> Cells, IReadOnlyList<string> Problems);

/// <summary>
/// Collects the cells kept clear by reservations (<see cref="EnEntityKind.Reserve"/> entities, which have no
/// pieces) for the debug overlay. A cell shared by several reservations is listed once, so the overlay draws one
/// box per cell. Footprints come from the library (<see cref="EntityFootprint.Cells"/>), the same cells its
/// collision slots use. Engine-free.
/// </summary>
public static class ReservedCells
{
  /// <summary>
  /// Collects the reserved cells of a map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Reserved cells and problems.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static ReservedCellsResult Collect(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);

    var cells = new SortedDictionary<(int SpaceId, int X, int Y, int Z), SortedSet<string>>();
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
      try
      {
        footprint = EntityFootprint.Cells(entity, type.Type);
      }
      catch (ArgumentException exception)
      {
        // Broken entity data (for example a non-finite position): reported, not drawn.
        problems.Add($"reservation {entity.Id}: {exception.Message}");
        continue;
      }

      foreach (LilPoint cell in footprint.Cells())
      {
        var key = (entity.SpaceId, cell.X, cell.Y, cell.Z);
        if (!cells.TryGetValue(key, out SortedSet<string>? keys))
        {
          keys = new SortedSet<string>(StringComparer.Ordinal);
          cells[key] = keys;
        }
        keys.Add(type.Key);
      }
    }

    ReservedCell[] result = cells
      .Select(entry => new ReservedCell(entry.Key.SpaceId, new LilPoint(entry.Key.X, entry.Key.Y, entry.Key.Z), entry.Value.ToArray()))
      .ToArray();
    return new ReservedCellsResult(result, problems);
  }
}
