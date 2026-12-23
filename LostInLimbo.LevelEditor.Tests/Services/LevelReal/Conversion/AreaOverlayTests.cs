using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="AreaOverlay"/> on hand-built maps shaped like the placeholder map: <c>outside</c>
/// (root) with the children <c>inside</c> (the room) and <c>outside.rest</c> (same bounds as <c>outside</c>).
/// </summary>
public sealed class AreaOverlayTests
{
  /// <summary>Bounds of the outside box (and of outside.rest).</summary>
  private static readonly LilBox OutsideBounds = new(new LilPoint(-2, -2, -1), new LilPoint(10, 9, 5));

  /// <summary>Bounds of the room.</summary>
  private static readonly LilBox InsideBounds = new(new LilPoint(0, 0, 0), new LilPoint(6, 5, 3));

  /// <summary>
  /// Builds the placeholder-shaped map; areas are added in the order given (ids 1, 2, 3...).
  /// </summary>
  /// <param name="areas">Areas to add as (depth, bounds, tags).</param>
  /// <returns>The map.</returns>
  private static LilMap BuildMap(params (int Depth, LilBox? Bounds, string[] Tags)[] areas)
  {
    var map = new LilMap();
    int id = 1;
    foreach ((int depth, LilBox? bounds, string[] tags) in areas)
    {
      var area = new LilMapArea { Id = id++, SpaceId = 1, Depth = depth, Bounds = bounds };
      foreach (string tag in tags)
      {
        int index = map.Strings.IndexOf(tag);
        if (index < 0)
        {
          map.Strings.Add(tag);
          index = map.Strings.Count - 1;
        }
        area.Tags.Add(index);
      }
      map.Areas.Add(area);
    }
    return map;
  }

  /// <summary>The placeholder map: outside (1), inside (2), outside.rest (3).</summary>
  private static LilMap PlaceholderMap() => BuildMap(
    (0, OutsideBounds, ["s.outside"]),
    (1, InsideBounds, ["s.inside"]),
    (1, OutsideBounds, ["s.outside.rest"]));

  /// <summary>
  /// Areas sharing a box are ranked by depth, then id; an area with its own box has rank 0.
  /// </summary>
  [Fact]
  public void Collect_PlaceholderMap_RanksSharedBoxes()
  {
    // Act: Collect.
    IReadOnlyList<AreaOverlayItem> items = AreaOverlay.Collect(PlaceholderMap());

    // Assert: Ordered by depth, then id; outside rank 0, outside.rest rank 1 (same box), inside rank 0.
    Assert.Equal([1, 2, 3], items.Select(item => item.AreaId));
    Assert.Equal([0, 0, 1], items.Select(item => item.Rank));
    Assert.Equal(["s.outside", "s.inside", "s.outside.rest"], items.Select(item => item.LabelText));
  }

  /// <summary>
  /// Removed areas and areas without cells are not drawn, and do not take a rank.
  /// </summary>
  [Fact]
  public void Collect_RemovedAndEmptyAreas_Skipped()
  {
    // Arrange: The outside area, an empty area, and a removed area with the box of the outside.
    LilMap map = BuildMap((0, OutsideBounds, ["s.outside"]), (1, null, ["s.empty"]), (1, OutsideBounds, ["s.gone"]));
    map.Areas[2].Removed = true;

    // Act: Collect.
    IReadOnlyList<AreaOverlayItem> items = AreaOverlay.Collect(map);

    // Assert: Only outside, rank 0.
    AreaOverlayItem item = Assert.Single(items);
    Assert.Equal(1, item.AreaId);
    Assert.Equal(0, item.Rank);
  }

  /// <summary>
  /// An area without tags is labeled by its id; a bad tag index is shown, not thrown.
  /// </summary>
  [Fact]
  public void Collect_NoTagsAndBadTag_ReadableText()
  {
    // Arrange: An untagged area and one with an out-of-range tag index.
    LilMap map = BuildMap((0, OutsideBounds, []), (1, InsideBounds, []));
    map.Areas[1].Tags.Add(99);

    // Act: Collect.
    IReadOnlyList<AreaOverlayItem> items = AreaOverlay.Collect(map);

    // Assert: "area 1" and the bad index named.
    Assert.Equal("area 1", items[0].LabelText);
    Assert.Equal("<bad tag 99>", items[1].LabelText);
  }

  /// <summary>
  /// Several tags are joined into one row.
  /// </summary>
  [Fact]
  public void LabelText_SeveralTags_Joined()
  {
    // Arrange: An area with two tags.
    LilMap map = BuildMap((0, OutsideBounds, ["s.storey", "f.bathroom"]));

    // Act: Collect.
    AreaOverlayItem item = Assert.Single(AreaOverlay.Collect(map));

    // Assert: Joined with ", " in tag order.
    Assert.Equal("s.storey, f.bathroom", item.LabelText);
  }

  /// <summary>
  /// Label groups: one per shared box, one row per area in rank order.
  /// </summary>
  [Fact]
  public void GroupLabels_PlaceholderMap_OneGroupPerBox()
  {
    // Arrange: The placeholder areas.
    IReadOnlyList<AreaOverlayItem> items = AreaOverlay.Collect(PlaceholderMap());

    // Act: Group.
    IReadOnlyList<AreaLabelGroup> groups = AreaOverlay.GroupLabels(items);

    // Assert: Outside box with rows outside, outside.rest; inside box with one row.
    Assert.Equal(2, groups.Count);
    Assert.Equal(OutsideBounds, groups[0].Bounds);
    Assert.Equal(["s.outside", "s.outside.rest"], groups[0].Rows.Select(row => row.LabelText));
    Assert.Equal(InsideBounds, groups[1].Bounds);
    Assert.Equal(["s.inside"], groups[1].Rows.Select(row => row.LabelText));
  }

  /// <summary>
  /// The result does not depend on the order of the area list.
  /// </summary>
  [Fact]
  public void Collect_AreaListOrder_DoesNotChangeResult()
  {
    // Arrange: The placeholder map with its area list reversed.
    LilMap map = PlaceholderMap();
    map.Areas.Reverse();

    // Act: Collect.
    IReadOnlyList<AreaOverlayItem> items = AreaOverlay.Collect(map);

    // Assert: Same order and ranks as the unreversed map.
    Assert.Equal([1, 2, 3], items.Select(item => item.AreaId));
    Assert.Equal([0, 0, 1], items.Select(item => item.Rank));
  }
}
