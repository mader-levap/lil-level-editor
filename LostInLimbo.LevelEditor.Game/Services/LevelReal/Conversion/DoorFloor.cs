using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Reads the floor beside a door from the map, for doors without a threshold: with one, the threshold says where the floor is.
/// Engine-free.
/// </summary>
internal static class DoorFloor
{
  /// <summary>
  /// Finds the lowest floor beside the bottom row of an opening in a wall, on either side.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="opening">The opening.</param>
  /// <returns>
  /// Level height of the top of a slab or of solid ground, in meters; null without any floor and for an opening in a slab.
  /// </returns>
  public static float? LowestTop(LilMap map, LilOpening opening)
  {
    LilFaceRect rect = opening.Rect;
    if (rect.Axis == EnDimension.Z || opening.SpaceId < 1 || opening.SpaceId > map.Spaces.Count) return null;
    LilSpace space = map.Spaces[opening.SpaceId - 1];
    float? lowest = null;
    for (int column = rect.MinU; column < rect.MaxU; column++)
    {
      LilPoint after = FaceAddressing.ToPoint(rect.Axis, rect.Plane, column, rect.MinV);
      foreach (LilPoint cell in new[] { after.Move(rect.Axis, -1), after })
        if (TopAt(map, space, cell) is { } top) lowest = MathF.Min(lowest ?? top, top);
    }
    return lowest;
  }

  /// <summary>
  /// Gives half the thickness of the wall an opening is in, meters; 0 when it can't be told.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="opening">The opening.</param>
  public static float HalfWall(LilMap map, LilOpening opening)
  {
    LilFaceRect rect = opening.Rect;
    if (opening.SpaceId < 1 || opening.SpaceId > map.Spaces.Count) return 0.0f;
    LilPoint cell = FaceAddressing.ToPoint(rect.Axis, rect.Plane, rect.MinU, rect.MinV);
    return HalfThickness(map, map.Spaces[opening.SpaceId - 1].GetFace(new LilFaceRef(cell, rect.Axis)));
  }

  /// <summary>Gives the height of the floor in a cell; null without one. A plain hole in a slab is none.</summary>
  private static float? TopAt(LilMap map, LilSpace space, LilPoint cell)
  {
    LilFace floor = space.GetFace(new LilFaceRef(cell, EnDimension.Z));
    bool isHole = floor.Opening > 0 && floor.Opening <= map.Openings.Count && map.Openings[floor.Opening - 1] is { Kind: EnOpeningKind.Hole, Asset: 0 };
    float half = isHole ? 0.0f : HalfThickness(map, floor);
    if (half > 0.0f) return cell.Z + half;
    return space.GetCell(cell.Move(EnDimension.Z, -1)).Fill == EnCellFill.Solid ? cell.Z : null;
  }

  /// <summary>Gives half the thickness of a face's boundary, meters; 0 for none.</summary>
  private static float HalfThickness(LilMap map, LilFace face) =>
    face.BoundaryType > 0 && face.BoundaryType < map.BoundaryTypes.Count ? map.BoundaryTypes[face.BoundaryType].Thickness / 2.0f : 0.0f;
}
