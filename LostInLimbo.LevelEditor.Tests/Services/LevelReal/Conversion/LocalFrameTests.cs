using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="LocalFrame"/>: a local box in a library frame to a Stride box.
/// </summary>
public sealed class LocalFrameTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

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
  /// Without rotation the box is centered between its corners, offset by the position.
  /// </summary>
  [Fact]
  public void ToStrideBox_Unrotated_CentredAndSized()
  {
    // Act: Local box (0,0,0)..(2,1,4) at library (10,20,30).
    LevelBox box = LocalFrame.ToStrideBox(new NumVector3(10f, 20f, 30f), NumQuaternion.Identity,
                                          NumVector3.Zero, new NumVector3(2f, 1f, 4f));

    // Assert: Library center (11, 20.5, 32) maps to Stride (11, 32, -20.5); scale axes reorder.
    AssertNear(new Vector3(11f, 32f, -20.5f), box.Center);
    AssertNear(new Vector3(2f, 4f, 1f), box.Scale);
    Assert.Equal(Quaternion.Identity, box.Rotation);
  }

  /// <summary>
  /// A rotated frame rotates the local center about the position, but not the local scale.
  /// </summary>
  [Fact]
  public void ToStrideBox_Rotated_CentreRotatesScaleStaysLocal()
  {
    // Arrange: A quarter turn about library Z (up): local (x, y) goes to (-y, x).
    var rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f);

    // Act
    LevelBox box = LocalFrame.ToStrideBox(new NumVector3(10f, 20f, 30f), rotation,
                                          NumVector3.Zero, new NumVector3(2f, 1f, 4f));

    // Assert: Local center (1, 0.5, 2) turns to (-0.5, 1, 2); library (9.5, 21, 32) is Stride (9.5, 32, -21).
    AssertNear(new Vector3(9.5f, 32f, -21f), box.Center);
    AssertNear(new Vector3(2f, 4f, 1f), box.Scale);
    Assert.Equal(LevelCoordinates.ToStrideRotation(rotation), box.Rotation);
  }
}
