using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// The extent the camera frames. Engine-free (Stride maths only).
/// </summary>
public static class FramingBounds
{
  /// <summary>
  /// Merges what is drawn: all piece chunks, or, while no chunk is drawn (the early, areas-only steps), the live
  /// areas.
  /// </summary>
  /// <param name="chunkBounds">Bounds of every drawn chunk, Stride coordinates.</param>
  /// <param name="areas">Live areas from <see cref="AreaOverlay.Collect"/>.</param>
  /// <returns>Merged bounds, Stride coordinates; <see cref="BoundingBox.Empty"/> when nothing can be framed.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static BoundingBox Of(IReadOnlyCollection<BoundingBox> chunkBounds, IReadOnlyList<AreaOverlayItem> areas)
  {
    ArgumentNullException.ThrowIfNull(chunkBounds);
    ArgumentNullException.ThrowIfNull(areas);

    BoundingBox bounds = BoundingBox.Empty;
    if (chunkBounds.Count > 0)
    {
      foreach (BoundingBox chunk in chunkBounds)
      {
        bounds = BoundingBox.Merge(bounds, chunk);
      }
      return bounds;
    }

    foreach (AreaOverlayItem area in areas)
    {
      bounds = BoundingBox.Merge(bounds, OverlayLayout.CellBounds(area.Bounds));
    }
    return bounds;
  }
}
