using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw one entity piece, read from the map.
/// </summary>
/// <param name="EntityId">Id of the entity.</param>
/// <param name="TypeKey">Key of the entity's type (also the piece key).</param>
/// <param name="BoxMin">Minimum corner of the type's local box relative to the pivot, meters, library axes.</param>
/// <param name="BoxMax">Maximum corner of the type's local box relative to the pivot, meters, library axes.</param>
/// <param name="Surfaces">Places where other entities may stand, in the type's local frame (library axes); empty when none.</param>
public sealed record EntityPieceData(int EntityId, string TypeKey, NumVector3 BoxMin, NumVector3 BoxMax, IReadOnlyList<LilEntitySurface> Surfaces);

/// <summary>
/// Reads an entity piece's entity, type key and box from the map: sizes come from the map's entity types, so a size
/// changed in the library needs no change here. Engine-free; a broken piece is reported with a reason, never guessed.
/// </summary>
public static class EntityPieceReader
{
  /// <summary>
  /// Reads the data of an entity piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">A piece whose source is an entity.</param>
  /// <param name="data">The entity data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be read; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, [NotNullWhen(true)] out EntityPieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    data = null;

    if (piece.Source.Kind != EnPieceSource.Entity)
    {
      problem = $"source is {piece.Source.Kind}, not an entity";
      return false;
    }

    // Entities: id = index + 1.
    int id = piece.Source.Id;
    if (id < 1 || id > map.Entities.Count || map.Entities[id - 1].Removed)
    {
      problem = $"entity {id} is unknown or removed";
      return false;
    }

    if (!EntityTypeReader.TryRead(map, id, map.Entities[id - 1].Type, out EntityTypeData? type, out problem)) return false;

    data = new EntityPieceData(id, type.Key, type.BoxMin, type.BoxMax, [.. type.Type.Surfaces]);
    return true;
  }
}
