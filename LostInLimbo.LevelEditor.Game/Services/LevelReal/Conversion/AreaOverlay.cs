using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One live area as the debug overlay draws it.
/// </summary>
/// <param name="AreaId">Id of the area.</param>
/// <param name="SpaceId">Id of the space the area lies in.</param>
/// <param name="Depth">Depth in the area tree (0 for roots); picks the colour.</param>
/// <param name="Bounds">Tight box of the area's cells.</param>
/// <param name="Tags">Tag texts in the area's tag order; a bad tag index reads <c>&lt;bad tag N&gt;</c>.</param>
/// <param name="Rank">
/// Position among the live areas with the same space and bounds, ordered by depth, then id (0 = first); the
/// overlay grows the box by the rank, so identical boxes nest visibly.
/// </param>
public sealed record AreaOverlayItem(int AreaId, int SpaceId, int Depth, LilBox Bounds, IReadOnlyList<string> Tags, int Rank)
{
  /// <summary>Label row text: the tags joined with ", ", or <c>area {id}</c> for an area without tags.</summary>
  public string LabelText => Tags.Count == 0 ? $"area {AreaId}" : string.Join(", ", Tags);
}

/// <summary>
/// Areas sharing one box (same space and bounds): one label block with one row per area.
/// </summary>
/// <param name="SpaceId">Id of the space.</param>
/// <param name="Bounds">The shared bounds.</param>
/// <param name="Rows">The areas, by rank (depth, then id).</param>
public sealed record AreaLabelGroup(int SpaceId, LilBox Bounds, IReadOnlyList<AreaOverlayItem> Rows);

/// <summary>
/// Collects the live areas of a map for the debug overlay (UNDERTAKING_03, E5c) and groups those that share a box,
/// so their wireframes and labels never lie on top of each other. Engine-free.
/// </summary>
public static class AreaOverlay
{
  /// <summary>
  /// Collects the live areas: not removed and owning cells (bounds set).
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Areas ordered by space id, then depth, then id; ranks set per shared box.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static IReadOnlyList<AreaOverlayItem> Collect(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);

    var live = map.Areas
      .Where(area => !area.Removed && area.Bounds.HasValue)
      .OrderBy(area => area.SpaceId).ThenBy(area => area.Depth).ThenBy(area => area.Id)
      .ToList();

    var ranks = new Dictionary<(int SpaceId, LilBox Bounds), int>();
    var result = new List<AreaOverlayItem>(live.Count);
    foreach (LilMapArea area in live)
    {
      if (area.Bounds is not { } bounds) continue; // filtered above; keeps the compiler informed
      var boxKey = (area.SpaceId, bounds);
      int rank = ranks.GetValueOrDefault(boxKey);
      ranks[boxKey] = rank + 1;

      string[] tags = area.Tags.Select(tag => TagText(map, tag)).ToArray();
      result.Add(new AreaOverlayItem(area.Id, area.SpaceId, area.Depth, bounds, tags, rank));
    }
    return result;
  }

  /// <summary>
  /// Groups areas sharing a box into label groups.
  /// </summary>
  /// <param name="items">Areas from <see cref="Collect"/>.</param>
  /// <returns>Groups in the order of their first area; rows by rank.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
  public static IReadOnlyList<AreaLabelGroup> GroupLabels(IReadOnlyList<AreaOverlayItem> items)
  {
    ArgumentNullException.ThrowIfNull(items);

    var order = new List<(int SpaceId, LilBox Bounds)>();
    var rows = new Dictionary<(int SpaceId, LilBox Bounds), List<AreaOverlayItem>>();
    foreach (AreaOverlayItem item in items)
    {
      var boxKey = (item.SpaceId, item.Bounds);
      if (!rows.TryGetValue(boxKey, out List<AreaOverlayItem>? list))
      {
        list = [];
        rows[boxKey] = list;
        order.Add(boxKey);
      }
      list.Add(item);
    }

    return order
      .Select(boxKey => new AreaLabelGroup(boxKey.SpaceId, boxKey.Bounds, rows[boxKey].OrderBy(item => item.Rank).ToArray()))
      .ToArray();
  }

  /// <summary>
  /// Text of a tag string id.
  /// </summary>
  /// <param name="map">The map holding the string table.</param>
  /// <param name="tag">String id.</param>
  /// <returns>The string; a placeholder naming the bad index when it is out of range.</returns>
  private static string TagText(LilMap map, int tag)
    => tag >= 0 && tag < map.Strings.Count ? map.Strings[tag] : $"<bad tag {tag}>";
}
