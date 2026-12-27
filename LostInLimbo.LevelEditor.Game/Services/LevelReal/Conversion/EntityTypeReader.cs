using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// An entity type as the editor needs it: its key and its local box.
/// </summary>
/// <param name="Type">The type entry in <c>map.EntityTypes</c>.</param>
/// <param name="Key">Key of the type, from the string table.</param>
/// <param name="BoxMin">Minimum corner of the type's local box relative to the pivot, meters, library axes.</param>
/// <param name="BoxMax">Maximum corner of the type's local box relative to the pivot, meters, library axes.</param>
public sealed record EntityTypeData(LilEntityType Type, string Key, NumVector3 BoxMin, NumVector3 BoxMax);

/// <summary>
/// Looks up an entity type in the map's type table and checks it can be drawn. Engine-free; a broken type
/// is reported with a reason, never guessed.
/// </summary>
public static class EntityTypeReader
{
  /// <summary>Index of the "none" entry of the entity type table; no entity uses it.</summary>
  private const ushort NoType = 0;

  /// <summary>
  /// Reads an entity's type.
  /// </summary>
  /// <param name="map">The map holding the type table.</param>
  /// <param name="entityId">Id of the entity (for the problem text).</param>
  /// <param name="typeIndex">The entity's type index.</param>
  /// <param name="data">The type data when readable; otherwise null.</param>
  /// <param name="problem">Why the type cannot be read; otherwise null.</param>
  /// <returns>True when the type was read.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static bool TryRead(LilMap map, int entityId, ushort typeIndex, [NotNullWhen(true)] out EntityTypeData? data,
                             [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    data = null;

    if (typeIndex == NoType || typeIndex >= map.EntityTypes.Count)
    {
      problem = $"entity {entityId} has type {typeIndex} (none or out of range)";
      return false;
    }

    LilEntityType type = map.EntityTypes[typeIndex];
    if (type.Key < 0 || type.Key >= map.Strings.Count)
    {
      problem = $"entity type {typeIndex} has key index {type.Key} out of range";
      return false;
    }

    if (type.Box is not { } box) // a damaged file can leave it out
    {
      problem = $"entity type {typeIndex} has no box";
      return false;
    }

    NumVector3 size = box.Max - box.Min;
    if (!(size.X > 0.0f && size.Y > 0.0f && size.Z > 0.0f))
    {
      problem = $"entity type {typeIndex} has an empty box ({box.Min} to {box.Max})";
      return false;
    }

    data = new EntityTypeData(type, map.Strings[type.Key], box.Min, box.Max);
    problem = null;
    return true;
  }
}
