using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Turns the sides of a box into rectangles facing outwards. Engine-free.
/// </summary>
/// <remarks>
/// <para>
/// A side is given along the axes of the piece the box belongs to (<see cref="EnPieceSides"/>, library frame), so the box must
/// have the piece's rotation, as those of <see cref="LocalFrame"/> do.
/// </para>
/// <para>
/// A side longer than <see cref="LevelRectangle.MaxSize"/> is cut at whole metres: there the joints of the 1 × 1 panels beside
/// it lie, and where edges meet one to one, no pixels shine through.
/// </para>
/// </remarks>
public static class BoxSides
{
  /// <summary>Longest box that is turned into rectangles, metres: far above any real one, so corrupt data can't make millions.</summary>
  public const float MaxBoxSize = 256.0f;

  /// <summary>Farthest centre from the origin on each axis, metres; beyond it, whole metres get lost in rounding.</summary>
  public const float MaxCoordinate = 100_000.0f;

  /// <summary>How far each component of a turned axis may be off a world axis through rounding.</summary>
  private const float AxisTolerance = 1e-4f;

  /// <summary>
  /// A whole metre this close to an end isn't cut, metres. Two such ends make a part longer by at most half of what
  /// <see cref="LevelRectangle"/> accepts.
  /// </summary>
  private const double CutTolerance = LevelRectangle.SizeTolerance / 4.0;

  /// <summary>
  /// Whether a box can be turned into rectangles: its sides face along the world's axes, and neither its size nor its position
  /// is out of all bounds.
  /// </summary>
  /// <param name="box">The box.</param>
  /// <returns>True when <see cref="Append"/> accepts it.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="box"/> is null.</exception>
  public static bool CanConvert(LevelBox box)
  {
    ArgumentNullException.ThrowIfNull(box);
    return IsSize(box.Scale.X) && IsSize(box.Scale.Y) && IsSize(box.Scale.Z)
           && MathF.Abs(box.Center.X) <= MaxCoordinate && MathF.Abs(box.Center.Y) <= MaxCoordinate && MathF.Abs(box.Center.Z) <= MaxCoordinate
           && TryTurn(box.Rotation, Vector3.UnitX, out _) && TryTurn(box.Rotation, Vector3.UnitY, out _)
           && TryTurn(box.Rotation, Vector3.UnitZ, out _);
  }

  /// <summary>
  /// Adds the rectangles of one side of a box.
  /// </summary>
  /// <param name="box">A box accepted by <see cref="CanConvert"/>.</param>
  /// <param name="side">Exactly one side.</param>
  /// <param name="target">Receives the rectangles.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The box can't be converted.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not one side.</exception>
  public static void Append(LevelBox box, EnPieceSides side, ICollection<LevelRectangle> target)
  {
    ArgumentNullException.ThrowIfNull(target);
    if (!CanConvert(box)) throw new ArgumentException($"{box} can't be turned into rectangles.", nameof(box));
    TryTurn(box.Rotation, LocalNormal(side), out Vector3 normal);

    // The size along the world's axes. Up and right are world axes too, as the normal is one.
    Vector3 size = Vector3.Zero;
    foreach (Vector3 axis in (ReadOnlySpan<Vector3>)[Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ])
    {
      TryTurn(box.Rotation, axis, out Vector3 turned);
      size += Absolute(turned) * Vector3.Dot(box.Scale, axis);
    }
    Vector3 up = LevelRectangle.UpOf(normal);
    Vector3 across = Absolute(Vector3.Cross(up, normal)), along = Absolute(up);

    Vector3 onNormal = Absolute(normal) * Vector3.Dot(box.Center, Absolute(normal)) + normal * (Vector3.Dot(size, Absolute(normal)) / 2.0f);
    foreach ((float middleAlong, float height) in Parts(Vector3.Dot(box.Center, along), Vector3.Dot(size, along)))
    {
      foreach ((float middleAcross, float width) in Parts(Vector3.Dot(box.Center, across), Vector3.Dot(size, across)))
      {
        target.Add(new LevelRectangle(onNormal + across * middleAcross + along * middleAlong, normal, width, height));
      }
    }
  }

  /// <summary>
  /// Cuts a length at whole metres, unless it is short enough for one rectangle.
  /// </summary>
  /// <param name="center">Middle of the length on a world axis, metres.</param>
  /// <param name="size">Length, metres.</param>
  /// <returns>Middle and length of each part, ascending.</returns>
  private static List<(float Middle, float Length)> Parts(float center, float size)
  {
    if (size <= LevelRectangle.MaxSize + CutTolerance) return [(center, size)];

    // Double, so that neither the ends nor the parts pick up rounding far from the origin.
    double from = center - size / 2.0, to = center + size / 2.0;
    var parts = new List<(float, float)>();
    for (double cut = Math.Floor(from) + 1.0; cut < to - CutTolerance; cut += 1.0)
    {
      if (cut <= from + CutTolerance) continue;
      parts.Add(((float)((from + cut) / 2.0), (float)(cut - from)));
      from = cut;
    }
    parts.Add(((float)((from + to) / 2.0), (float)(to - from)));
    return parts;
  }

  /// <summary>
  /// Turns one of the box's axes into the world, without rounding noise.
  /// </summary>
  /// <param name="rotation">Rotation of the box; its length may be off 1 as far as <see cref="PieceTransformCheck"/> accepts.</param>
  /// <param name="axis">Axis of the box.</param>
  /// <param name="turned">The world axis it lies on.</param>
  /// <returns>False when it lies on none.</returns>
  private static bool TryTurn(Quaternion rotation, Vector3 axis, out Vector3 turned)
  {
    Vector3 exact = Vector3.Transform(axis, Quaternion.Normalize(rotation));
    turned = new Vector3(MathF.Round(exact.X), MathF.Round(exact.Y), MathF.Round(exact.Z));
    Vector3 off = Absolute(exact - turned);
    return off.X <= AxisTolerance && off.Y <= AxisTolerance && off.Z <= AxisTolerance;
  }

  /// <summary>
  /// Outward direction of a side in the box's own Stride frame, where library +Y is −Z and +Z is +Y (see
  /// <see cref="LevelCoordinates"/>).
  /// </summary>
  /// <param name="side">Exactly one side.</param>
  /// <returns>Unit vector.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="side"/> is not one side.</exception>
  private static Vector3 LocalNormal(EnPieceSides side) => side switch
  {
    EnPieceSides.MinX => -Vector3.UnitX,
    EnPieceSides.MaxX => Vector3.UnitX,
    EnPieceSides.MinY => Vector3.UnitZ,
    EnPieceSides.MaxY => -Vector3.UnitZ,
    EnPieceSides.MinZ => -Vector3.UnitY,
    EnPieceSides.MaxZ => Vector3.UnitY,
    _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Exactly one side is needed."),
  };

  /// <summary>Whether a size is above 0 and not out of all bounds.</summary>
  private static bool IsSize(float size) => size > 0.0f && size <= MaxBoxSize;

  /// <summary>The vector without signs.</summary>
  private static Vector3 Absolute(Vector3 vector) => new(MathF.Abs(vector.X), MathF.Abs(vector.Y), MathF.Abs(vector.Z));
}
