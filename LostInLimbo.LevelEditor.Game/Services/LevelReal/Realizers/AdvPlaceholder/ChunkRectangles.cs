using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Rectangles of one chunk, collected by surface: each surface is drawn as one group. Engine-free.
/// </summary>
public sealed class ChunkRectangles
{
  /// <summary>Rectangles by surface key; no list is empty.</summary>
  private readonly SortedDictionary<string, List<LevelRectangle>> _bySurface = new(StringComparer.Ordinal);

  /// <summary>The rectangles by surface key (see <see cref="SurfacePatterns"/>), ordered by key; within a surface in the order added.</summary>
  public IReadOnlyDictionary<string, List<LevelRectangle>> BySurface => _bySurface;

  /// <summary>
  /// Adds one side of a box.
  /// </summary>
  /// <param name="surfaceKey">Surface of the side; empty for a wall without a finish.</param>
  /// <param name="box">A box accepted by <see cref="BoxSides.CanConvert"/>.</param>
  /// <param name="side">Exactly one side, along the piece's axes.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The box or side is not accepted by <see cref="BoxSides.Append"/>.</exception>
  public void Add(string surfaceKey, LevelBox box, EnPieceSides side)
  {
    ArgumentNullException.ThrowIfNull(surfaceKey);
    if (_bySurface.TryGetValue(surfaceKey, out List<LevelRectangle>? rectangles))
    {
      BoxSides.Append(box, side, rectangles);
      return;
    }
    rectangles = [];
    BoxSides.Append(box, side, rectangles);
    _bySurface.Add(surfaceKey, rectangles);
  }
}
