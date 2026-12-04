using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Rotations that turn one direction onto another, robust also for opposite directions. Engine-free.
/// </summary>
public static class Orientation
{
  /// <summary>Dot product below which two unit directions count as opposite.</summary>
  private const float OppositeThreshold = -0.9999f;

  /// <summary>
  /// Shortest rotation turning <paramref name="from"/> onto <paramref name="to"/>.
  /// </summary>
  /// <param name="from">Source direction (need not be unit length, must not be zero).</param>
  /// <param name="to">Target direction (need not be unit length, must not be zero).</param>
  /// <returns>Unit rotation; a half turn about an axis perpendicular to <paramref name="from"/> when they are opposite.</returns>
  /// <exception cref="ArgumentException">A direction is zero or not finite.</exception>
  public static Quaternion FromTo(Vector3 from, Vector3 to)
  {
    Vector3 source = Normalized(from, nameof(from));
    Vector3 target = Normalized(to, nameof(to));

    float dot = Vector3.Dot(source, target);
    if (dot < OppositeThreshold)
    {
      // Opposite: half turn about any axis perpendicular to the source.
      Vector3 axis = Vector3.Cross(source, Vector3.UnitX);
      if (axis.LengthSquared() < 1e-6f) axis = Vector3.Cross(source, Vector3.UnitY);
      return Quaternion.RotationAxis(Vector3.Normalize(axis), MathUtil.Pi);
    }

    // Half-angle construction: q = (cross, 1 + dot), normalised.
    Vector3 cross = Vector3.Cross(source, target);
    var rotation = new Quaternion(cross.X, cross.Y, cross.Z, 1.0f + dot);
    rotation.Normalize();
    return rotation;
  }

  /// <summary>
  /// Normalises a direction, rejecting zero and non-finite vectors.
  /// </summary>
  private static Vector3 Normalized(Vector3 direction, string name)
  {
    float length = direction.Length();
    if (!float.IsFinite(length) || length < 1e-6f)
    {
      throw new ArgumentException("Direction must be finite and non-zero.", name);
    }
    return direction / length;
  }
}
