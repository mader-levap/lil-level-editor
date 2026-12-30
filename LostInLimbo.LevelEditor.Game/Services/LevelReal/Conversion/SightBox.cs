using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// A box that may stand in the line of sight, prepared for many questions about it. Engine-free, immutable.
/// </summary>
public readonly struct SightBox
{
  /// <summary>Smallest movement along an axis, meters, that counts as moving toward the sides across it.</summary>
  private const float ParallelTolerance = 1e-9f;

  /// <summary>Directions of the box's own axes, unit length.</summary>
  private readonly Vector3 _axisX, _axisY, _axisZ;

  /// <summary>Half the size along each of its own axes.</summary>
  private readonly Vector3 _half;

  /// <summary>
  /// Prepares a box.
  /// </summary>
  /// <param name="box">Box; it may be turned and flat.</param>
  /// <exception cref="ArgumentNullException"><paramref name="box"/> is null.</exception>
  public SightBox(LevelBox box)
  {
    ArgumentNullException.ThrowIfNull(box);
    Center = box.Center;
    _half = box.Scale / 2.0f;
    _axisX = Vector3.Transform(Vector3.UnitX, box.Rotation);
    _axisY = Vector3.Transform(Vector3.UnitY, box.Rotation);
    _axisZ = Vector3.Transform(Vector3.UnitZ, box.Rotation);
    Radius = _half.Length();
  }

  /// <summary>Center of the box.</summary>
  public Vector3 Center { get; }

  /// <summary>Radius of the sphere around it.</summary>
  public float Radius { get; }

  /// <summary>Height of its highest point.</summary>
  public float Top => Center.Y + MathF.Abs(_axisX.Y) * _half.X + MathF.Abs(_axisY.Y) * _half.Y + MathF.Abs(_axisZ.Y) * _half.Z;

  /// <summary>
  /// Finds where a straight line enters the box.
  /// </summary>
  /// <param name="start">Start of the line.</param>
  /// <param name="end">End of the line.</param>
  /// <returns>Share of the line in front of the box, 0 to 1; 0 when it starts inside. Null when the line misses the box.</returns>
  public float? EntryOf(Vector3 start, Vector3 end)
  {
    Vector3 from = ToLocal(start - Center), along = ToLocal(end - start);
    float entry = 0.0f, exit = 1.0f;
    return Clip(from.X, along.X, _half.X, ref entry, ref exit) && Clip(from.Y, along.Y, _half.Y, ref entry, ref exit)
        && Clip(from.Z, along.Z, _half.Z, ref entry, ref exit)
      ? entry
      : null;
  }

  /// <summary>
  /// Measures how far a point is from the box.
  /// </summary>
  /// <param name="point">Point.</param>
  /// <returns>Distance; 0 inside.</returns>
  public float DistanceTo(Vector3 point)
  {
    Vector3 local = ToLocal(point - Center);
    var outside = new Vector3(
      MathF.Max(MathF.Abs(local.X) - _half.X, 0.0f), MathF.Max(MathF.Abs(local.Y) - _half.Y, 0.0f), MathF.Max(MathF.Abs(local.Z) - _half.Z, 0.0f));
    return outside.Length();
  }

  /// <summary>Turns an offset or direction into the box's own axes.</summary>
  private Vector3 ToLocal(Vector3 direction) =>
    new(Vector3.Dot(direction, _axisX), Vector3.Dot(direction, _axisY), Vector3.Dot(direction, _axisZ));

  /// <summary>
  /// Cuts a line down to the part between two opposite sides.
  /// </summary>
  /// <param name="from">Start, along the axis across the sides.</param>
  /// <param name="along">Whole way along that axis.</param>
  /// <param name="half">Distance of the sides from the center.</param>
  /// <param name="entry">Start of the part that is left, as a share of the line.</param>
  /// <param name="exit">End of the part that is left.</param>
  /// <returns>False when nothing is left.</returns>
  private static bool Clip(float from, float along, float half, ref float entry, ref float exit)
  {
    if (MathF.Abs(along) < ParallelTolerance) return MathF.Abs(from) <= half;
    float one = (-half - from) / along, other = (half - from) / along;
    entry = MathF.Max(entry, MathF.Min(one, other));
    exit = MathF.Min(exit, MathF.Max(one, other));
    return entry <= exit;
  }
}
