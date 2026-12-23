using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="LevelCoordinates"/>: library Z-up to Stride Y-up.
/// </summary>
public sealed class LevelCoordinatesTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>
  /// Library rotations used for the rotation tests: identity, a quarter turn about each library axis,
  /// and an arbitrary rotation.
  /// </summary>
  public static TheoryData<NumQuaternion> LibraryRotations => new()
  {
    NumQuaternion.Identity,
    NumQuaternion.CreateFromAxisAngle(NumVector3.UnitX, MathF.PI / 2.0f),
    NumQuaternion.CreateFromAxisAngle(NumVector3.UnitY, MathF.PI / 2.0f),
    NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f),
    NumQuaternion.CreateFromAxisAngle(NumVector3.Normalize(new NumVector3(1.0f, -2.0f, 3.0f)), 0.7f),
  };

  /// <summary>
  /// Asserts that two Stride vectors are equal within <see cref="Tolerance"/>.
  /// </summary>
  /// <param name="expected">Expected vector.</param>
  /// <param name="actual">Actual vector.</param>
  private static void AssertNear(Vector3 expected, Vector3 actual)
  {
    Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");
  }

  /// <summary>
  /// Verifies the axis mapping: library +X → Stride +X, +Y → Stride −Z, +Z (up) → Stride +Y (up).
  /// </summary>
  [Fact]
  public void ToStridePosition_Axes_MapZUpToYUp()
  {
    // Arrange: Library unit axes.
    // Act: Convert each axis.
    Vector3 x = LevelCoordinates.ToStridePosition(NumVector3.UnitX);
    Vector3 y = LevelCoordinates.ToStridePosition(NumVector3.UnitY);
    Vector3 z = LevelCoordinates.ToStridePosition(NumVector3.UnitZ);

    // Assert: X stays, Y goes to -Z, Z (up) goes to Y (up).
    AssertNear(Vector3.UnitX, x);
    AssertNear(-Vector3.UnitZ, y);
    AssertNear(Vector3.UnitY, z);
  }

  /// <summary>
  /// Verifies that a general position maps to (x, z, −y).
  /// </summary>
  [Fact]
  public void ToStridePosition_GeneralPoint_IsXZMinusY()
  {
    // Arrange: A library point.
    var point = new NumVector3(1.25f, -2.5f, 3.75f);

    // Act: Convert it.
    Vector3 result = LevelCoordinates.ToStridePosition(point);

    // Assert: (x, z, -y).
    AssertNear(new Vector3(1.25f, 3.75f, 2.5f), result);
  }

  /// <summary>
  /// Verifies that the conversion keeps handedness: converting a cross product equals the cross product of the converted vectors.
  /// </summary>
  [Fact]
  public void ToStridePosition_CrossProduct_IsPreserved()
  {
    // Arrange: Two non-parallel library vectors.
    var a = new NumVector3(1.0f, 2.0f, 3.0f);
    var b = new NumVector3(-4.0f, 0.5f, 2.0f);

    // Act: Convert the cross product, and cross the converted vectors.
    Vector3 convertedCross = LevelCoordinates.ToStridePosition(NumVector3.Cross(a, b));
    Vector3 crossOfConverted = Vector3.Cross(LevelCoordinates.ToStridePosition(a), LevelCoordinates.ToStridePosition(b));

    // Assert: Same result (right-handed to right-handed, no mirroring).
    AssertNear(convertedCross, crossOfConverted);
  }

  /// <summary>
  /// Verifies that converting to Stride and back gives the same position.
  /// </summary>
  [Fact]
  public void ToLevelPosition_IsInverseOfToStridePosition()
  {
    // Arrange: A general library point.
    var level = new NumVector3(1.5f, -2.25f, 3f);

    // Act: To Stride and back; and Stride up converted alone.
    NumVector3 roundTrip = LevelCoordinates.ToLevelPosition(LevelCoordinates.ToStridePosition(level));
    NumVector3 up = LevelCoordinates.ToLevelPosition(Vector3.UnitY);

    // Assert: Same point; Stride +Y (up) is library +Z (up).
    Assert.Equal(level, roundTrip);
    Assert.Equal(NumVector3.UnitZ, up);
  }

  /// <summary>
  /// Verifies the center of cell (1, 2, 3): library (1.5, 2.5, 3.5) → Stride (1.5, 3.5, −2.5).
  /// </summary>
  [Fact]
  public void CellCenter_Cell123_IsAtExpectedStridePosition()
  {
    // Arrange: A cell with a different number on every axis.
    var cell = new LilPoint(1, 2, 3);

    // Act: Get its center.
    Vector3 center = LevelCoordinates.CellCenter(cell);

    // Assert: Center 3.5 m up, 1.5 m along +X, 2.5 m along library +Y (Stride -Z).
    AssertNear(new Vector3(1.5f, 3.5f, -2.5f), center);
  }

  /// <summary>
  /// Verifies the center of the origin cell.
  /// </summary>
  [Fact]
  public void CellCenter_Origin_IsHalfCellAway()
  {
    // Arrange: The origin cell.
    var cell = new LilPoint(0, 0, 0);

    // Act: Get its center.
    Vector3 center = LevelCoordinates.CellCenter(cell);

    // Assert: Half a cell along each library axis.
    AssertNear(new Vector3(0.5f, 0.5f, -0.5f), center);
  }

  /// <summary>
  /// Verifies that the identity rotation stays the identity.
  /// </summary>
  [Fact]
  public void ToStrideRotation_Identity_IsIdentity()
  {
    // Arrange: Library identity.
    // Act: Convert it.
    Quaternion result = LevelCoordinates.ToStrideRotation(NumQuaternion.Identity);

    // Assert: Stride identity.
    Assert.Equal(Quaternion.Identity, result);
  }

  /// <summary>
  /// Verifies that rotating in the library frame and then converting equals converting and then rotating in Stride.
  /// </summary>
  /// <param name="libraryRotation">Library rotation.</param>
  [Theory]
  [MemberData(nameof(LibraryRotations))]
  public void ToStrideRotation_RotatesConsistentlyWithPositions(NumQuaternion libraryRotation)
  {
    // Arrange: A library vector off every axis.
    var vector = new NumVector3(0.3f, -1.2f, 2.0f);

    // Act: Rotate then convert; convert then rotate.
    Vector3 rotatedThenConverted = LevelCoordinates.ToStridePosition(NumVector3.Transform(vector, libraryRotation));
    Vector3 convertedThenRotated = Vector3.Transform(LevelCoordinates.ToStridePosition(vector), LevelCoordinates.ToStrideRotation(libraryRotation));

    // Assert: Same result.
    AssertNear(rotatedThenConverted, convertedThenRotated);
  }

  /// <summary>
  /// Verifies that converted rotations stay unit quaternions.
  /// </summary>
  /// <param name="libraryRotation">Library rotation.</param>
  [Theory]
  [MemberData(nameof(LibraryRotations))]
  public void ToStrideRotation_KeepsUnitLength(NumQuaternion libraryRotation)
  {
    // Arrange: A unit library rotation (from the data).
    // Act: Convert it.
    Quaternion result = LevelCoordinates.ToStrideRotation(libraryRotation);

    // Assert: Length 1.
    Assert.InRange(result.Length(), 1.0f - Tolerance, 1.0f + Tolerance);
  }

  /// <summary>
  /// Verifies that scale only reorders axes (library local Y becomes Stride local Z) and stays positive.
  /// </summary>
  [Fact]
  public void ToStrideScale_ReordersAxes()
  {
    // Arrange: A per-axis library scale.
    var scale = new NumVector3(2.0f, 3.0f, 4.0f);

    // Act: Convert it.
    Vector3 result = LevelCoordinates.ToStrideScale(scale);

    // Assert: (x, z, y), no negation.
    AssertNear(new Vector3(2.0f, 4.0f, 3.0f), result);
  }
}
