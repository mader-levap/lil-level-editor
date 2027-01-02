using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One place of an entity where another one can be put.
/// </summary>
/// <param name="SpaceId">Id of the space holding the entity.</param>
/// <param name="EntityId">Id of the entity.</param>
/// <param name="Key">Key of the entity's type.</param>
/// <param name="Holder">Whether it holds one entity at a point, instead of being a surface to stand on.</param>
/// <param name="Box">Flat box the overlay draws for it, Stride coordinates; turned with the entity.</param>
public sealed record PlacementSpot(int SpaceId, int EntityId, string Key, bool Holder, LevelBox Box);

/// <summary>
/// Places of a map where entities can be put on others, with the entities that could not be read.
/// </summary>
/// <param name="Spots">Places ordered by space id, then entity id, then surfaces before holders, each as their type lists them.</param>
/// <param name="Problems">One text per entity that could not be read.</param>
public sealed record PlacementSpotsResult(IReadOnlyList<PlacementSpot> Spots, IReadOnlyList<string> Problems);

/// <summary>
/// Collects where entities can be put on others, for the debug overlay: the surfaces (<see cref="LilEntityType.Surfaces"/>) and holders
/// (<see cref="LilEntityType.Holds"/>) of their types, each where its entity is drawn, used or not. Engine-free.
/// </summary>
/// <remarks>
/// Only surfaces that can be used the way the entity rests now are collected, as the library decides it: a bookcase that lies on its
/// side has others than a standing one, and nothing stands on an entity that is held itself.
/// </remarks>
public static class PlacementSpots
{
  /// <summary>The faces an entity can rest on, with their outward normals in its local frame.</summary>
  private static readonly (EnRestFaces Face, NumVector3 Normal)[] FaceNormals =
  [
    (EnRestFaces.Bottom, -NumVector3.UnitZ), (EnRestFaces.Top, NumVector3.UnitZ),
    (EnRestFaces.XMinus, -NumVector3.UnitX), (EnRestFaces.XPlus, NumVector3.UnitX),
    (EnRestFaces.YMinus, -NumVector3.UnitY), (EnRestFaces.YPlus, NumVector3.UnitY),
  ];

  /// <summary>
  /// Collects the surfaces and holders of a map.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Places and problems. Entities that <see cref="CollisionBoxes"/> reports are left out without a word.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static PlacementSpotsResult Collect(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);

    var spots = new List<PlacementSpot>();
    var problems = new List<string>();
    DrawnEntities drawn = DrawnEntities.Of(map);

    foreach (LilEntity entity in map.Entities)
    {
      if (entity.Removed || entity.Kind == EnEntityKind.Reserve) continue;
      if (!EntityTypeReader.TryRead(map, entity.Id, entity.Type, out EntityTypeData? type, out _)) continue; // reported with the collision boxes

      IReadOnlyList<LilEntitySurface> surfaces = type.Type.Surfaces ?? []; // a damaged file can leave them out
      IReadOnlyList<NumVector3> holds = type.Type.Holds ?? [];
      if (surfaces.Count == 0 && holds.Count == 0) continue;

      (NumVector3 position, NumQuaternion rotation) = drawn.PlaceOf(entity);
      if (!DrawnEntities.IsFinite(position) || !DrawnEntities.IsFinite(rotation))
      {
        // Of entities that take space, the collision boxes report it.
        if ((type.Type.Occupancy & (EnOccupancy.Body | EnOccupancy.Surface)) == 0)
          problems.Add($"surfaces and holders of entity {entity.Id}: its place {position}, {rotation} is not finite");
        continue;
      }
      if (surfaces.Any(IsBroken))
      {
        problems.Add($"surfaces and holders of entity {entity.Id}: {surfaces.First(IsBroken)} of its type is empty, not finite or has no single face");
        continue;
      }
      if (holds.Any(hold => !DrawnEntities.IsFinite(hold)))
      {
        problems.Add($"surfaces and holders of entity {entity.Id}: a holder of its type is not finite");
        continue;
      }

      EnRestFaces face = RestingFace(entity);
      spots.AddRange(surfaces.Where(surface => surface.Face == face).Select(surface => new PlacementSpot(
        entity.SpaceId, entity.Id, type.Key, false, OverlayLayout.SurfaceRectangle(position, rotation, surface))));
      spots.AddRange(holds.Select(hold => new PlacementSpot(
        entity.SpaceId, entity.Id, type.Key, true, OverlayLayout.HolderRectangle(position, rotation, hold))));
    }

    PlacementSpot[] ordered = spots.OrderBy(spot => spot.SpaceId).ThenBy(spot => spot.EntityId).ToArray(); // a stable sort
    return new PlacementSpotsResult(ordered, problems);
  }

  /// <summary>
  /// Finds the face an entity rests on, which decides what surfaces it has. Follows the library, except that what is carried always
  /// counts as standing upright in the world, also on something that is tilted or hangs from a ceiling.
  /// </summary>
  /// <param name="entity">The entity.</param>
  /// <returns>One face; none when it is held, or tilted.</returns>
  private static EnRestFaces RestingFace(LilEntity entity)
  {
    if (entity.Hold is not null) return EnRestFaces.None;

    bool carried = entity.Support != 0;
    if (!carried && entity.Mount is not (EnMount.Floor or EnMount.Ceiling)) return EnRestFaces.Bottom; // in its own frame, however it is turned

    NumVector3 down = !carried && entity.Mount == EnMount.Ceiling ? NumVector3.UnitZ : -NumVector3.UnitZ;
    foreach ((EnRestFaces face, NumVector3 normal) in FaceNormals)
    {
      if (NumVector3.Dot(NumVector3.Transform(normal, entity.Rotation), down) >= 1.0f - MapTolerances.RotationEpsilon) return face;
    }
    return EnRestFaces.None;
  }

  /// <summary>
  /// Tells whether a surface can't be drawn.
  /// </summary>
  /// <param name="surface">The surface.</param>
  /// <returns>True when a corner is not finite, its face isn't a single one, or it has no area to stand on.</returns>
  private static bool IsBroken(LilEntitySurface surface)
  {
    if (!DrawnEntities.IsFinite(surface.Min) || !DrawnEntities.IsFinite(surface.Max)) return true;

    NumVector3 size = surface.Max - surface.Min;
    return surface.Face switch
    {
      EnRestFaces.Bottom or EnRestFaces.Top => !(size.X > 0.0f && size.Y > 0.0f && size.Z >= 0.0f),
      EnRestFaces.XMinus or EnRestFaces.XPlus => !(size.Y > 0.0f && size.Z > 0.0f && size.X >= 0.0f),
      EnRestFaces.YMinus or EnRestFaces.YPlus => !(size.X > 0.0f && size.Z > 0.0f && size.Y >= 0.0f),
      _ => true,
    };
  }
}
