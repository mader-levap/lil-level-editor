using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Geometry of the debug overlay's area wireframes: each area box grown outward, drawn as 12 thick bars, plus the
/// anchor of its label. Engine-free.
/// </summary>
/// <remarks>
/// Boxes are grown so the bars sit outside the walls and slabs centered on the box planes (0.15 m walls, 0.2 m slabs
/// in the placeholder room; bars along its 0.5 m wall lie inside that wall), and grown further per rank so areas with
/// identical bounds nest visibly.
/// </remarks>
public static class AreaOverlayLayout
{
  /// <summary>How far every area box is grown on each side, meters: more than half the thickest slab.</summary>
  public const float AreaBoundsMargin = 0.15f;

  /// <summary>Extra growth per rank among areas with identical bounds, meters.</summary>
  public const float AreaRankStep = 0.1f;

  /// <summary>Side of the square cross-section of a wireframe bar, meters.</summary>
  public const float AreaBarThickness = 0.04f;

  /// <summary>Edges of a box.</summary>
  public const int BarCount = 12;

  /// <summary>
  /// Growth of an area box on each side.
  /// </summary>
  /// <param name="rank">Rank among areas with identical bounds (0 = first).</param>
  /// <returns>Growth in meters.</returns>
  public static float Grow(int rank) => AreaBoundsMargin + rank * AreaRankStep;

  /// <summary>
  /// The 12 bars of an area box grown by <paramref name="grow"/>: for each axis, one bar per edge parallel to it,
  /// centered on the edge, its length the box size plus the bar thickness so the corners close.
  /// </summary>
  /// <param name="bounds">Area bounds, cells.</param>
  /// <param name="grow">Growth on each side, meters.</param>
  /// <returns>Bars, Stride coordinates, axis-aligned.</returns>
  public static IReadOnlyList<LevelBox> Bars(LilBox bounds, float grow)
  {
    (NumVector3 min, NumVector3 max) = GrownBox(bounds, grow);
    float half = AreaBarThickness / 2.0f;
    var bars = new List<LevelBox>(BarCount);
    float[] xs = [min.X, max.X], ys = [min.Y, max.Y], zs = [min.Z, max.Z];

    foreach (float a in ys) // edges along X
    {
      foreach (float b in zs)
      {
        bars.Add(Bar(new NumVector3(min.X - half, a - half, b - half), new NumVector3(max.X + half, a + half, b + half)));
      }
    }
    foreach (float a in xs) // edges along Y
    {
      foreach (float b in zs)
      {
        bars.Add(Bar(new NumVector3(a - half, min.Y - half, b - half), new NumVector3(a + half, max.Y + half, b + half)));
      }
    }
    foreach (float a in xs) // edges along Z
    {
      foreach (float b in ys)
      {
        bars.Add(Bar(new NumVector3(a - half, b - half, min.Z - half), new NumVector3(a + half, b + half, max.Z + half)));
      }
    }
    return bars;
  }

  /// <summary>
  /// Anchor of an area box's label: its top corner at minimum X and Y (library frame) of the grown box.
  /// </summary>
  /// <param name="bounds">Area bounds, cells.</param>
  /// <param name="grow">Growth on each side, meters.</param>
  /// <returns>Anchor, Stride coordinates.</returns>
  public static Vector3 LabelAnchor(LilBox bounds, float grow)
  {
    (NumVector3 min, NumVector3 max) = GrownBox(bounds, grow);
    return LevelCoordinates.ToStridePosition(new NumVector3(min.X, min.Y, max.Z));
  }

  /// <summary>
  /// Corners of an area box grown on each side, library frame.
  /// </summary>
  /// <param name="bounds">Area bounds, cells.</param>
  /// <param name="grow">Growth on each side, meters.</param>
  /// <returns>Minimum and maximum corner.</returns>
  private static (NumVector3 Min, NumVector3 Max) GrownBox(LilBox bounds, float grow)
  {
    var margin = new NumVector3(grow);
    LilPoint max = bounds.Max;
    return (new NumVector3(bounds.Min.X, bounds.Min.Y, bounds.Min.Z) - margin, new NumVector3(max.X, max.Y, max.Z) + margin);
  }

  /// <summary>
  /// An axis-aligned bar between two corners, library frame.
  /// </summary>
  /// <param name="min">Minimum corner.</param>
  /// <param name="max">Maximum corner.</param>
  /// <returns>Stride box.</returns>
  private static LevelBox Bar(NumVector3 min, NumVector3 max) => LocalFrame.ToStrideBox(NumVector3.Zero, NumQuaternion.Identity, min, max);
}
