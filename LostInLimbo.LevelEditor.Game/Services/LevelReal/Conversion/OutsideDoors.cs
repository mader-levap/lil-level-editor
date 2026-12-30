using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// A door between the level and the outside.
/// </summary>
/// <param name="OpeningId">Id of the opening.</param>
/// <param name="Target">Its clear area, and as front the level direction that leads outside.</param>
public sealed record OutsideDoor(int OpeningId, ViewTarget Target);

/// <summary>
/// Finds the doors that lead outside. Engine-free (Stride math only).
/// </summary>
public static class OutsideDoors
{
  /// <summary>
  /// Finds the one closest to the map's origin.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="outside">Its cells that are outside.</param>
  /// <returns>The door or archway; the one with the lowest id among equally close ones. Null when none leads outside.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static OutsideDoor? FindClosest(LilMap map, OutsideCells outside)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(outside);
    OutsideDoor? closest = null;
    foreach (LilOpening opening in map.Openings) // ascending by id
    {
      if (opening.Removed || opening.Kind is not (EnOpeningKind.Doorway or EnOpeningKind.Arch) || opening.Rect.Axis == EnDimension.Z) continue;
      if (opening.SpaceId < 1 || opening.SpaceId > map.Spaces.Count || map.Spaces[opening.SpaceId - 1] is not { Removed: false } space) continue;

      // The lowest row decides: that is where one walks through.
      bool isOutsideA = outside.Contains(space, opening.Rect.GetCells(EnFaceSide.A).Min);
      bool isOutsideB = outside.Contains(space, opening.Rect.GetCells(EnFaceSide.B).Min);
      if (isOutsideA == isOutsideB) continue;

      ViewTarget target = ViewTargets.Of(opening);
      if (closest != null && target.Box.Center.LengthSquared() >= closest.Target.Box.Center.LengthSquared()) continue;
      Vector3 towardB = opening.Rect.Axis == EnDimension.X ? Vector3.UnitX : -Vector3.UnitZ; // the map's +Y is Stride's -Z
      closest = new OutsideDoor(opening.Id, target with { Front = isOutsideB ? towardB : -towardB });
    }
    return closest;
  }
}
