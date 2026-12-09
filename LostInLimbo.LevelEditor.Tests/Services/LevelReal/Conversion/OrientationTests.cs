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
    Assert.True(Vector3.Distance(expected, rotated) < 1e-3f, $"Expected {expected}, got {rotated}.");
  }

  /// <summary>
  /// Nearly opposite directions (inside the opposite threshold) snap to a half turn: the result is off by at most the
  /// threshold's angle (about 0.8 degrees), never wildly wrong.
  /// </summary>
  [Fact]
  public void FromTo_NearlyOpposite_SnapsToHalfTurnWithinThreshold()
  {
    // Arrange: About 0.06 degrees short of opposite.
    Vector3 target = Vector3.Normalize(new Vector3(0.001f, 0f, -1f));

    // Act
    Quaternion rotation = Orientation.FromTo(Vector3.UnitZ, target);

    // Assert: Lands on the exact opposite, within the threshold's chord length sqrt(2 * (1 - 0.9999)).
    Vector3 rotated = Vector3.Transform(Vector3.UnitZ, rotation);
    Assert.True(Vector3.Distance(-Vector3.UnitZ, rotated) < 1e-4f, $"Expected the half turn, got {rotated}.");
    Assert.True(Vector3.Distance(target, rotated) < MathF.Sqrt(2f * 0.0001f));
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
