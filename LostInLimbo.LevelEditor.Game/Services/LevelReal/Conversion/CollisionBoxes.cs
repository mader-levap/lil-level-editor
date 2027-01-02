using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One box an entity collides by when things are placed.
/// </summary>
/// <param name="SpaceId">Id of the space holding the entity.</param>
/// <param name="EntityId">Id of the entity.</param>
/// <param name="Key">Key of the entity's type.</param>
/// <param name="Clear">Whether it is space to keep clear, instead of something solid.</param>
/// <param name="Box">Where the overlay draws it, Stride coordinates; turned with the entity.</param>
public sealed record CollisionBox(int SpaceId, int EntityId, string Key, bool Clear, LevelBox Box);

/// <summary>
/// Collision boxes of a map, with the entities that could not be read.
/// </summary>
/// <param name="Boxes">Boxes ordered by space id, then entity id, then as their type lists them.</param>
/// <param name="Problems">One text per entity that could not be read.</param>
public sealed record CollisionBoxesResult(IReadOnlyList<CollisionBox> Boxes, IReadOnlyList<string> Problems);

/// <summary>
/// Collects the boxes entities collide by when things are placed, for the debug overlay: the map collision boxes of their type
/// (<see cref="LilEntityType.MapCollisions"/>), or the type's own box when it lists none. Engine-free.
/// </summary>
/// <remarks>
/// <para>
/// A box is where the entity is drawn: its piece is shifted off thick walls and floors, and the library shifts the boxes with it. The
/// library also cuts them at walls; the overlay doesn't, so a box may reach into a wall here.
/// </para>
/// <para>
/// Reservations are left out, they have a part of the overlay of their own (<see cref="ReservedBoxes"/>). So are entities that take no
/// space, such as markers.
/// </para>
/// </remarks>
public static class CollisionBoxes
{
  /// <summary>
  /// Collects the collision boxes of a map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Collision boxes and problems.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static CollisionBoxesResult Collect(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);

    var boxes = new List<CollisionBox>();
    var problems = new List<string>();
    DrawnEntities drawn = DrawnEntities.Of(map);

    foreach (LilEntity entity in map.Entities)
    {
      if (entity.Removed || entity.Kind == EnEntityKind.Reserve) continue;

      if (!EntityTypeReader.TryRead(map, entity.Id, entity.Type, out EntityTypeData? type, out string? problem))
      {
        problems.Add($"collision box of entity {entity.Id}: {problem}");
        continue;
      }
      if ((type.Type.Occupancy & (EnOccupancy.Body | EnOccupancy.Surface)) == 0) continue;

      (NumVector3 position, NumQuaternion rotation) = drawn.PlaceOf(entity);
      if (!DrawnEntities.IsFinite(position) || !DrawnEntities.IsFinite(rotation))
      {
        problems.Add($"collision box of entity {entity.Id}: its place {position}, {rotation} is not finite");
        continue;
      }

      IReadOnlyList<LilMapCollision> collisions = type.Type.MapCollisions is { Count: > 0 } own
        ? own
        : [new LilMapCollision(type.BoxMin, type.BoxMax)];
      if (collisions.FirstOrDefault(IsBroken) is { } broken)
      {
        problems.Add($"collision box of entity {entity.Id}: {broken} of its type is empty or not finite");
        continue;
      }

      boxes.AddRange(collisions.Select(collision => new CollisionBox(
        entity.SpaceId, entity.Id, type.Key, collision.Clear,
        OverlayLayout.CollisionBox(position, rotation, collision.Min, collision.Max, collision.Clear))));
    }

    CollisionBox[] ordered = boxes.OrderBy(box => box.SpaceId).ThenBy(box => box.EntityId).ToArray(); // a stable sort
    return new CollisionBoxesResult(ordered, problems);
  }

  /// <summary>
  /// Tells whether a box of a type can't be drawn.
  /// </summary>
  /// <param name="collision">The box.</param>
  /// <returns>True when a corner is not finite, or it is empty on an axis.</returns>
  private static bool IsBroken(LilMapCollision collision)
  {
    NumVector3 size = collision.Max - collision.Min;
    return !DrawnEntities.IsFinite(collision.Min) || !DrawnEntities.IsFinite(collision.Max) || !(size.X > 0.0f && size.Y > 0.0f && size.Z > 0.0f);
  }
}
