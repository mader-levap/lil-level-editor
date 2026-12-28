using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Rectangles of one layer of a chunk, collected by surface: each surface is drawn as one group. Engine-free.
/// </summary>
public sealed class ChunkRectangles
{
  /// <summary>
  /// How far the parts of a divided strip reach over one another, meters, so no pixels shine through between them. The overlap
  /// can't be seen: along a strip, patterns follow the world position.
  /// </summary>
  public const float StripOverlap = 0.01f;

  /// <summary>Rectangles by surface key; no list is empty.</summary>
  private readonly SortedDictionary<string, List<LevelRectangle>> _bySurface = new(StringComparer.Ordinal);

  /// <summary>The rectangles by surface key (see <see cref="SurfacePatterns"/>), ordered by key; within a surface in the order added.</summary>
  public IReadOnlyDictionary<string, List<LevelRectangle>> BySurface => _bySurface;

  /// <summary>
  /// Adds one side of a box.
  /// </summary>
  /// <param name="surfaceKey">Surface of the side; empty for a wall without a material.</param>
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

  /// <summary>
  /// Adds sides whose pattern runs along one axis of the box. A box too long for one rectangle is divided into equal parts,
  /// instead of being cut at whole meters: the pattern runs along the longer side of a rectangle, so no part may be shorter
  /// than wide.
  /// </summary>
  /// <param name="surfaceKey">Surface of the sides.</param>
  /// <param name="box">A box accepted by <see cref="BoxSides.CanConvert"/>.</param>
  /// <param name="along">Axis of the piece along which the pattern runs. The box should be longest along it.</param>
  /// <param name="sides">The sides, one by one; not those at the ends of the axis.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The box or a side is not accepted by <see cref="BoxSides.Append"/>.</exception>
  public void AddStrip(string surfaceKey, LevelBox box, EnDimension along, params ReadOnlySpan<EnPieceSides> sides)
  {
    ArgumentNullException.ThrowIfNull(surfaceKey);
    ArgumentNullException.ThrowIfNull(box);
    // The piece's axes in Stride's frame.
    Vector3 axis = along switch
    {
      EnDimension.X => Vector3.UnitX,
      EnDimension.Y => -Vector3.UnitZ,
      _ => Vector3.UnitY,
    };
    Vector3 size = axis * Vector3.Dot(box.Scale, axis); // along the axis, always positive
    float length = MathF.Abs(Vector3.Dot(box.Scale, axis)), partLength = StripPartLengthOf(length);
    int parts = (int)MathF.Round(length / partLength);
    Vector3 direction = Vector3.Transform(size / length, Quaternion.Normalize(box.Rotation));
    for (int part = 0; part < parts; part++)
    {
      float from = part * partLength - (part > 0 ? StripOverlap / 2.0f : 0.0f);
      float to = (part + 1) * partLength + (part < parts - 1 ? StripOverlap / 2.0f : 0.0f);
      var partBox = new LevelBox(box.Center + direction * ((from + to - length) / 2.0f), box.Rotation, box.Scale + size / length * (to - from - length));
      foreach (EnPieceSides side in sides) Add(surfaceKey, partBox, side);
    }
  }

  /// <summary>
  /// Gets the length of the parts into which a strip is divided, without their overlap.
  /// </summary>
  /// <param name="length">Length of the strip, meters.</param>
  /// <returns>The length itself when one rectangle is enough.</returns>
  public static float StripPartLengthOf(float length) =>
    length <= LevelRectangle.MaxSize ? length : length / MathF.Ceiling(length / (LevelRectangle.MaxSize - StripOverlap));
}
