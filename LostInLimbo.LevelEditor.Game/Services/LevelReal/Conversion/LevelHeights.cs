using System;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Heights a level spans, in cells, and the rules for hiding what lies above one of them. Engine-free.
/// </summary>
/// <remarks>
/// A height limit hides everything whose base (<see cref="PieceBase"/>) is at the limit or above it; null hides nothing. The limit
/// <see cref="Top"/> still differs from null: it hides the ceiling or roof, whose base it is.
/// </remarks>
/// <param name="Bottom">Z coordinate of the lowest cell in use.</param>
/// <param name="Top">Z coordinate right above the highest cell in use; greater than <paramref name="Bottom"/>.</param>
public sealed record LevelHeights(int Bottom, int Top)
{
  /// <summary>Lowest limit: one layer of cells stays visible.</summary>
  public int LowestLimit => Bottom + 1;

  /// <summary>Highest limit that is a number.</summary>
  public int HighestLimit => Top;

  /// <summary>
  /// Finds the heights of a map: those of the cells in use in all its spaces.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>The heights; null when no cell is in use.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static LevelHeights? Of(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    LevelHeights? heights = null;
    foreach (LilSpace space in map.Spaces)
    {
      if (space.Removed || space.Bounds is not { IsValid: true } bounds) continue;
      heights = heights == null
        ? new LevelHeights(bounds.Min.Z, bounds.Max.Z)
        : new LevelHeights(Math.Min(heights.Bottom, bounds.Min.Z), Math.Max(heights.Top, bounds.Max.Z));
    }
    return heights;
  }

  /// <summary>
  /// Fits a chosen limit to this level. The choice may come from a level of other heights.
  /// </summary>
  /// <param name="limit">Chosen limit; null for none.</param>
  /// <returns>The limit to use: none when the level ends below it, the lowest one when the level starts above it.</returns>
  public int? Fit(int? limit) => limit is not { } height || height > HighestLimit ? null : Math.Max(height, LowestLimit);

  /// <summary>
  /// Tells whether something is shown.
  /// </summary>
  /// <param name="baseHeight">Its base.</param>
  /// <param name="limit">Limit in use; null for none.</param>
  /// <returns>True when it is.</returns>
  public static bool IsShown(int baseHeight, int? limit) => limit is not { } height || baseHeight < height;
}
