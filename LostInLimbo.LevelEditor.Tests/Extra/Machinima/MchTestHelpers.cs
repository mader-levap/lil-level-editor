using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Assertions shared by the machinima tests.
/// </summary>
internal static class MchTestHelpers
{
  /// <summary>Tolerance for float comparisons.</summary>
  public const float Tolerance = 1e-4f;

  /// <summary>
  /// Asserts two vectors are equal within <see cref="Tolerance"/>.
  /// </summary>
  /// <param name="expected">Expected vector.</param>
  /// <param name="actual">Actual vector.</param>
  public static void AssertNear(Vector3 expected, Vector3 actual)
  {
    Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");
  }

  /// <summary>
  /// Asserts two quaternions describe the same rotation (q and −q are equal). <see cref="Tolerance"/> applies to their dot
  /// product, so rotations up to about 1.6° apart pass; use <see cref="AngleDegrees"/> for a stricter check.
  /// </summary>
  /// <param name="expected">Expected rotation.</param>
  /// <param name="actual">Actual rotation.</param>
  public static void AssertSameRotation(Quaternion expected, Quaternion actual)
  {
    float dot = MathF.Abs(Quaternion.Dot(Quaternion.Normalize(expected), Quaternion.Normalize(actual)));
    Assert.True(dot > 1f - Tolerance, $"Expected rotation {expected}, got {actual} (|dot| = {dot}).");
  }

  /// <summary>
  /// Gets the angle between two rotations in degrees (q and −q count as the same rotation).
  /// </summary>
  /// <param name="a">First rotation.</param>
  /// <param name="b">Second rotation.</param>
  /// <returns>Angle in [0, 180].</returns>
  public static float AngleDegrees(Quaternion a, Quaternion b)
  {
    float dot = MathF.Min(1f, MathF.Abs(Quaternion.Dot(Quaternion.Normalize(a), Quaternion.Normalize(b))));
    return MathUtil.RadiansToDegrees(2f * MathF.Acos(dot));
  }

  /// <summary>
  /// Builds a pure yaw rotation from degrees.
  /// </summary>
  /// <param name="degrees">Yaw in degrees; positive turns left (toward −X when looking along −Z).</param>
  /// <returns>Rotation.</returns>
  public static Quaternion Yaw(float degrees) => Quaternion.RotationYawPitchRoll(MathUtil.DegreesToRadians(degrees), 0f, 0f);

  /// <summary>
  /// Gets the forward direction (local −Z) of a rotation in world space.
  /// </summary>
  /// <param name="rotation">Rotation.</param>
  /// <returns>Forward direction.</returns>
  public static Vector3 Forward(Quaternion rotation) => Vector3.Transform(-Vector3.UnitZ, rotation);
}
