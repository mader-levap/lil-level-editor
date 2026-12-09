using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="Orientation"/>: the shortest rotation between two directions.
/// </summary>
public sealed class OrientationTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>
  /// Direction pairs: general, perpendicular, same and exactly opposite (also along X, which needs the fallback axis),
  /// with unnormalized inputs.
  /// </summary>
  public static TheoryData<Vector3, Vector3> DirectionPairs => new()
  {
    { new Vector3(1f, 2f, 3f), new Vector3(-2f, 0.5f, 1f) },
    { Vector3.UnitY, Vector3.UnitX },
    { new Vector3(0f, 5f, 0f), Vector3.UnitY },
    { Vector3.UnitY, -Vector3.UnitY },
    { Vector3.UnitX * 3f, -Vector3.UnitX },
    { new Vector3(1f, 1f, 0f), new Vector3(-1f, -1f, 0f) },
  };

  /// <summary>
  /// The rotation turns the source direction onto the target direction and has unit length.
  /// </summary>
  /// <param name="from">Source direction.</param>
  /// <param name="to">Target direction.</param>
  [Theory]
  [MemberData(nameof(DirectionPairs))]
  public void FromTo_RotatesSourceOntoTarget(Vector3 from, Vector3 to)
  {
    // Act
    Quaternion rotation = Orientation.FromTo(from, to);

    // Assert: Unit quaternion that maps the normalized source onto the normalized target.
    Assert.Equal(1f, rotation.Length(), 4);
    Vector3 rotated = Vector3.Transform(Vector3.Normalize(from), rotation);
    Vector3 expected = Vector3.Normalize(to);
    Assert.True(Vector3.Distance(expected, rotated) < 1e-5f, $"Expected {expected}, got {rotated}.");
  }

  /// <summary>
  /// Nearly opposite directions are turned onto precisely, however close to opposite they are, and by the shortest
  /// rotation (its angle is the angle between the directions).
  /// </summary>
  /// <param name="offset">Angle short of opposite, in radians.</param>
  /// <param name="axis">Axis of the source direction: 0 = X, 1 = Y, 2 = Z, 3 = slanted.</param>
  [Theory]
  [InlineData(1e-1f, 0)]
  [InlineData(1e-2f, 1)]
  [InlineData(1e-3f, 2)]
  [InlineData(1e-3f, 3)]
  [InlineData(1e-4f, 1)]
  [InlineData(1e-5f, 0)]
  [InlineData(1e-5f, 3)]
  public void FromTo_NearlyOpposite_Precise(float offset, int axis)
  {
    // Arrange: The source and a target turned from its opposite by the offset about a perpendicular axis.
    Vector3 source = axis switch
    {
      0 => Vector3.UnitX,
      1 => Vector3.UnitY,
      2 => Vector3.UnitZ,
      _ => Vector3.Normalize(new Vector3(1f, -2f, 3f)),
    };
    Vector3 perpendicular = Vector3.Normalize(Vector3.Cross(source, Math.Abs(source.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
    Vector3 target = Vector3.Transform(-source, Quaternion.RotationAxis(perpendicular, offset));

    // Act
    Quaternion rotation = Orientation.FromTo(source, target);

    // Assert: Lands on the target, and turns by pi minus the offset.
    Vector3 rotated = Vector3.Transform(source, rotation);
    Assert.True(Vector3.Distance(target, rotated) < 1e-5f, $"Expected {target}, got {rotated}.");
    Assert.Equal(1f, rotation.Length(), 5);
    float angle = 2f * MathF.Acos(Math.Clamp(Math.Abs(rotation.W), 0f, 1f));
    Assert.Equal(MathUtil.Pi - offset, angle, 3);
  }

  /// <summary>
  /// Sweep over many directions (fixed seed): every angle, from general to a ten-millionth of a radian short of
  /// opposite, lands on the target precisely with a unit rotation.
  /// </summary>
  [Fact]
  public void FromTo_Sweep_PreciseEverywhere()
  {
    // Arrange: Deterministic random directions and offsets from opposite.
    var random = new Random(1234);
    Vector3 RandomDirection() => Vector3.Normalize(new Vector3(
      (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f));
    float[] offsets = [3f, 1.5f, 0.5f, 1e-1f, 1e-2f, 1e-3f, 1e-4f, 1e-5f, 1e-6f, 1e-7f];
    float worst = 0f;

    for (int sample = 0; sample < 200; sample++)
    {
      Vector3 source = RandomDirection();
      Vector3 perpendicular = Vector3.Normalize(Vector3.Cross(source, RandomDirection()));
      foreach (float offset in offsets)
      {
        Vector3 target = Vector3.Transform(-source, Quaternion.RotationAxis(perpendicular, offset));

        // Act
        Quaternion rotation = Orientation.FromTo(source, target);

        // Assert: Unit rotation; track the largest miss.
        Assert.Equal(1f, rotation.Length(), 4);
        worst = MathF.Max(worst, Vector3.Distance(target, Vector3.Transform(source, rotation)));
      }
    }

    // Assert: No miss beyond float rounding.
    Assert.True(worst < 1e-5f, $"Largest miss {worst}.");
  }

  /// <summary>
  /// Directions opposite within float precision still give a valid half turn onto the target.
  /// </summary>
  [Fact]
  public void FromTo_OppositeWithinPrecision_ValidHalfTurn()
  {
    // Arrange: A target a hundred-millionth of a radian short of opposite (indistinguishable in floats).
    Vector3 target = Vector3.Normalize(new Vector3(1e-8f, 0f, -1f));

    // Act
    Quaternion rotation = Orientation.FromTo(Vector3.UnitZ, target);

    // Assert: A unit rotation landing on the target.
    Assert.Equal(1f, rotation.Length(), 5);
    Vector3 rotated = Vector3.Transform(Vector3.UnitZ, rotation);
    Assert.True(Vector3.Distance(target, rotated) < 1e-5f, $"Expected {target}, got {rotated}.");
  }

  /// <summary>
  /// The same direction gives the identity rotation.
  /// </summary>
  [Fact]
  public void FromTo_SameDirection_Identity()
  {
    // Act
    Quaternion rotation = Orientation.FromTo(Vector3.UnitZ, Vector3.UnitZ * 2f);

    // Assert: No turn.
    Assert.True(Math.Abs(Math.Abs(rotation.W) - 1f) < Tolerance, $"Expected identity, got {rotation}.");
  }

  /// <summary>
  /// A zero, NaN or infinite direction is rejected.
  /// </summary>
  /// <param name="x">X of the bad direction.</param>
  [Theory]
  [InlineData(0f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void FromTo_BadDirection_Throws(float x)
  {
    // Arrange
    var bad = new Vector3(x, 0f, 0f);

    // Act + Assert: Either argument is checked.
    Assert.Throws<ArgumentException>(() => Orientation.FromTo(bad, Vector3.UnitY));
    Assert.Throws<ArgumentException>(() => Orientation.FromTo(Vector3.UnitY, bad));
  }
}
