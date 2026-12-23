using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Rectangles of one chunk, collected by finish: each finish is drawn as one group. Engine-free.
/// </summary>
public sealed class ChunkRectangles
{
  /// <summary>Rectangles by finish key; no list is empty.</summary>
  private readonly SortedDictionary<string, List<LevelRectangle>> _byFinish = new(StringComparer.Ordinal);

  /// <summary>The rectangles by finish key (empty for no finish), ordered by key; within a finish in the order added.</summary>
  public IReadOnlyDictionary<string, List<LevelRectangle>> ByFinish => _byFinish;

  /// <summary>
  /// Adds one side of a box.
  /// </summary>
  /// <param name="finishKey">Finish of the side; empty for no finish.</param>
  /// <param name="box">A box accepted by <see cref="BoxSides.CanConvert"/>.</param>
  /// <param name="side">Exactly one side, along the piece's axes.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The box or side is not accepted by <see cref="BoxSides.Append"/>.</exception>
  public void Add(string finishKey, LevelBox box, EnPieceSides side)
  {
    ArgumentNullException.ThrowIfNull(finishKey);
    if (_byFinish.TryGetValue(finishKey, out List<LevelRectangle>? rectangles))
    {
      BoxSides.Append(box, side, rectangles);
      return;
    }
    rectangles = [];
    BoxSides.Append(box, side, rectangles);
    _byFinish.Add(finishKey, rectangles);
  }
}
