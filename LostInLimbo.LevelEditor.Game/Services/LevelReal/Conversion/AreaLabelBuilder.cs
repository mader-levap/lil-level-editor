using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Builds the debug overlay's area labels. Engine-free (Stride math only).
/// </summary>
public static class AreaLabelBuilder
{
  /// <summary>
  /// Builds one label per box shared by areas (see <see cref="AreaOverlay.GroupLabels"/>): one row per area in rank
  /// order, tinted with its area's depth color, anchored at the top corner of the outermost (highest-rank) grown box.
  /// </summary>
  /// <param name="areas">Live areas from <see cref="AreaOverlay.Collect"/>.</param>
  /// <returns>Labels, in the order of the groups; empty when there are no areas.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="areas"/> is null.</exception>
  public static IReadOnlyList<OverlayLabel> Build(IReadOnlyList<AreaOverlayItem> areas)
  {
    ArgumentNullException.ThrowIfNull(areas);

    var labels = new List<OverlayLabel>();
    foreach (AreaLabelGroup group in AreaOverlay.GroupLabels(areas))
    {
      int outermostRank = group.Rows[^1].Rank;
      Vector3 anchor = AreaOverlayLayout.LabelAnchor(group.Bounds, AreaOverlayLayout.Grow(outermostRank));
      OverlayLabelRow[] rows = group.Rows
        .Select(area => new OverlayLabelRow(area.LabelText, LevelRealColors.AreaColor(area.Depth)))
        .ToArray();
      labels.Add(new OverlayLabel(anchor, rows, group.Bounds.Min.Z));
    }
    return labels;
  }
}
