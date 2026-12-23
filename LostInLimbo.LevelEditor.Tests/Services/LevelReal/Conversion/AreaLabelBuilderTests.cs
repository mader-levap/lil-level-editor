using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="AreaLabelBuilder"/>, with areas shaped like the placeholder map: <c>outside</c>
/// (root) and <c>outside.rest</c> share a box; <c>inside</c> has its own.
/// </summary>
public sealed class AreaLabelBuilderTests
{
  /// <summary>Bounds of the outside box (and of outside.rest).</summary>
  private static readonly LilBox OutsideBounds = new(new LilPoint(-2, -2, -1), new LilPoint(10, 9, 5));

  /// <summary>Bounds of the room.</summary>
  private static readonly LilBox InsideBounds = new(new LilPoint(0, 0, 0), new LilPoint(6, 5, 3));

  /// <summary>
  /// Areas as <see cref="AreaOverlay.Collect"/> gives them for the placeholder map.
  /// </summary>
  /// <returns>outside (rank 0), inside (rank 0), outside.rest (rank 1).</returns>
  private static IReadOnlyList<AreaOverlayItem> PlaceholderAreas() =>
  [
    new AreaOverlayItem(1, 1, 0, OutsideBounds, ["s.outside"], 0),
    new AreaOverlayItem(2, 1, 1, InsideBounds, ["s.inside"], 0),
    new AreaOverlayItem(3, 1, 1, OutsideBounds, ["s.outside.rest"], 1),
  ];

  /// <summary>
  /// One label per box; rows in rank order, tinted by depth; anchored on the outermost grown box.
  /// </summary>
  [Fact]
  public void Build_PlaceholderAreas_OneLabelPerBox()
  {
    // Act
    IReadOnlyList<OverlayLabel> labels = AreaLabelBuilder.Build(PlaceholderAreas());

    // Assert: Two labels.
    Assert.Equal(2, labels.Count);

    // Assert: The shared outside box lists outside then outside.rest, anchored where rank 1 is drawn.
    OverlayLabel outside = labels.Single(label => label.Rows.Count == 2);
    Assert.Equal(["s.outside", "s.outside.rest"], outside.Rows.Select(row => row.Text));
    Assert.Equal([LevelRealColors.AreaColor(0), LevelRealColors.AreaColor(1)], outside.Rows.Select(row => row.Color));
    Assert.Equal(AreaOverlayLayout.LabelAnchor(OutsideBounds, AreaOverlayLayout.Grow(1)), outside.Anchor);

    // Assert: The room has one row, anchored at rank 0.
    OverlayLabel inside = labels.Single(label => label.Rows.Count == 1);
    Assert.Equal("s.inside", inside.Rows[0].Text);
    Assert.Equal(LevelRealColors.AreaColor(1), inside.Rows[0].Color);
    Assert.Equal(AreaOverlayLayout.LabelAnchor(InsideBounds, AreaOverlayLayout.Grow(0)), inside.Anchor);
  }

  /// <summary>
  /// The labels follow <see cref="AreaOverlay.GroupLabels"/>: same groups, same order.
  /// </summary>
  [Fact]
  public void Build_FollowsGroupOrder()
  {
    // Arrange
    IReadOnlyList<AreaOverlayItem> areas = PlaceholderAreas();

    // Act
    IReadOnlyList<OverlayLabel> labels = AreaLabelBuilder.Build(areas);

    // Assert: One label per group, rows matching the group's rows.
    IReadOnlyList<AreaLabelGroup> groups = AreaOverlay.GroupLabels(areas);
    Assert.Equal(groups.Count, labels.Count);
    for (int index = 0; index < groups.Count; index++)
    {
      Assert.Equal(groups[index].Rows.Select(area => area.LabelText), labels[index].Rows.Select(row => row.Text));
    }
  }

  /// <summary>
  /// No areas, no labels.
  /// </summary>
  [Fact]
  public void Build_NoAreas_Empty()
  {
    // Act + Assert: No labels.
    Assert.Empty(AreaLabelBuilder.Build([]));
  }
}
