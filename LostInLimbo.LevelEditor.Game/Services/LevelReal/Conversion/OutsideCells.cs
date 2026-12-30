using System;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Tells which cells of a map are outside: air that belongs to no area, as around a room made alone, or to an area that is outside by its
/// tags. Engine-free (Stride math only).
/// </summary>
public sealed class OutsideCells
{
  /// <summary>Tag of an area that is outside; tags below it, such as <c>s.outside.rest</c>, count too.</summary>
  private const string OutsideTag = "s.outside";

  /// <summary>Map.</summary>
  private readonly LilMap _map;

  /// <summary>Whether each area is outside, by its id minus 1.</summary>
  private readonly bool[] _isAreaOutside;

  /// <summary>
  /// Reads the areas of a map.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public OutsideCells(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    _map = map;
    _isAreaOutside = map.Areas.Select(area => area.Tags.Exists(IsOutsideTag)).ToArray();
  }

  /// <summary>
  /// Tells whether a cell is outside.
  /// </summary>
  /// <param name="space">Its space.</param>
  /// <param name="cell">Cell; any, also far from the level.</param>
  /// <returns>True when it is. A solid cell never is.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="space"/> is null.</exception>
  public bool Contains(LilSpace space, LilPoint cell)
  {
    ArgumentNullException.ThrowIfNull(space);
    if (space.GetCell(cell).Fill == EnCellFill.Solid) return false;
    int owner = space.GetOwner(cell);
    return owner == 0 || (owner >= 1 && owner <= _isAreaOutside.Length && _isAreaOutside[owner - 1]);
  }

  /// <summary>
  /// Tells whether a position is outside in all spaces.
  /// </summary>
  /// <param name="position">Position, Stride coordinates, finite.</param>
  /// <param name="heightLimit">Height in cells from which on nothing is shown, so nobody can be inside there; null for none.</param>
  /// <returns>True when it is.</returns>
  public bool Contains(Vector3 position, int? heightLimit)
  {
    NumVector3 level = LevelCoordinates.ToLevelPosition(position) / LevelCoordinates.CellSize;
    var cell = new LilPoint((int)MathF.Floor(level.X), (int)MathF.Floor(level.Y), (int)MathF.Floor(level.Z));
    return !LevelHeights.IsShown(cell.Z, heightLimit) || _map.Spaces.TrueForAll(space => space.Removed || Contains(space, cell));
  }

  /// <summary>Whether a tag, given by its place among the map's texts, says that an area is outside.</summary>
  private bool IsOutsideTag(int tag) =>
    tag >= 0 && tag < _map.Strings.Count
    && (_map.Strings[tag] == OutsideTag || _map.Strings[tag].StartsWith(OutsideTag + ".", StringComparison.Ordinal));
}
