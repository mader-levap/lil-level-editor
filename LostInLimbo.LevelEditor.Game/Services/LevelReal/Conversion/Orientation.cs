using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Rotations that turn one direction onto another, precise also for nearly opposite directions. Engine-free.
/// </summary>
public static class Orientation
{
  /// <summary>
  /// Length of the cross product of two unit directions below which opposite directions count as exactly opposite
  /// (the sine of their angle from opposite, about 2e-4 degrees): below it, float rounding hides which way the target
  /// leans, so any half turn is as good as the exact rotation.
  /// </summary>
  private const float OppositeCrossLength = 1e-6f;

  /// <summary>Length squared below which a fallback axis is too close to parallel to the source to use.</summary>
  private const float ParallelAxisLengthSquared = 1e-6f;

  /// <summary>
  /// Shortest rotation turning <paramref name="from"/> onto <paramref name="to"/>.
  /// </summary>
  /// <param name="from">Source direction (need not be unit length, must not be zero).</param>
  /// <param name="to">Target direction (need not be unit length, must not be zero).</param>
  /// <returns>
  /// Unit rotation, precise for any angle; a half turn about an axis perpendicular to <paramref name="from"/> when they
  /// are opposite within float precision.
  /// </returns>
  /// <exception cref="ArgumentException">A direction is zero or not finite.</exception>
  public static Quaternion FromTo(Vector3 from, Vector3 to)
  {
    Vector3 source = Normalized(from, nameof(from));
    Vector3 target = Normalized(to, nameof(to));

    float dot = Vector3.Dot(source, target);
    Vector3 cross = Vector3.Cross(source, target);
    // Remove the rounding noise along the source: near opposite the cross product is tiny, so that noise would tilt
    // the axis noticeably, and a near half turn about a tilted axis moves the source off target.
    cross -= source * Vector3.Dot(cross, source);
    float crossLengthSquared = cross.LengthSquared();

    if (dot < 0.0f && crossLengthSquared < OppositeCrossLength * OppositeCrossLength)
    {
      // Opposite within float precision: half turn about any axis perpendicular to the source.
      Vector3 axis = Vector3.Cross(source, Vector3.UnitX);
      if (axis.LengthSquared() < ParallelAxisLengthSquared) axis = Vector3.Cross(source, Vector3.UnitY);
      return Quaternion.RotationAxis(Vector3.Normalize(axis), MathUtil.Pi);
    }

    // Half-angle construction: q = (cross, 1 + cos), normalised. Near opposite, 1 + dot cancels almost all its digits;
    // there 1 + cos = sin^2 / (1 - cos) is used instead, where both sin^2 (the cross length squared) and 1 - cos are
    // accurate.
    float w = dot >= 0.0f ? 1.0f + dot : crossLengthSquared / (1.0f - dot);
    var rotation = new Quaternion(cross.X, cross.Y, cross.Z, w);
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
