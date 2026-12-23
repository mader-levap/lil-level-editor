using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="FaceBoxLayout"/>, using the library's panel rotations
/// (identity for Y faces, +90° about Z for X faces, −90° about X for Z faces).
/// </summary>
public sealed class FaceBoxLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Wall thickness used by the tests.</summary>
  private const float Thickness = 0.2f;

  /// <summary>
  /// Faces of cell (2, 3, 4) on each axis: axis, piece pivot (min corner of the face), panel rotation.
  /// </summary>
  public static TheoryData<EnDimension, NumVector3, NumQuaternion> Faces => new()
  {
    { EnDimension.X, new NumVector3(2, 3, 4), NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f) },
    { EnDimension.Y, new NumVector3(2, 3, 4), NumQuaternion.Identity },
    { EnDimension.Z, new NumVector3(2, 3, 4), NumQuaternion.CreateFromAxisAngle(NumVector3.UnitX, -MathF.PI / 2.0f) },
  };

  /// <summary>
  /// Converts a Stride position back to the library frame: (x, y, z) → (x, −z, y).
  /// </summary>
  /// <param name="stride">Stride position.</param>
  /// <returns>Library position.</returns>
  private static NumVector3 ToLibrary(Vector3 stride) => new(stride.X, -stride.Z, stride.Y);

  /// <summary>
  /// Component of a library vector along an axis.
  /// </summary>
  /// <param name="vector">Vector.</param>
  /// <param name="axis">Axis.</param>
  /// <returns>The component.</returns>
  private static float Along(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>
  /// Side B lies a quarter thickness on the plus side of the plane, side A on the minus side.
  /// </summary>
  [Theory]
  [MemberData(nameof(Faces))]
  public void Layout_SidesLieOnTheirSideOfThePlane(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Act
    FaceBoxes boxes = FaceBoxLayout.Layout(pivot, rotation, axis, Thickness);

    // Assert: Plane is at the pivot's coordinate; halves sit at ± thickness / 4.
    float plane = Along(pivot, axis);
    Assert.Equal(plane + Thickness / 4.0f, Along(ToLibrary(boxes.SideB.Center), axis), Tolerance);
    Assert.Equal(plane - Thickness / 4.0f, Along(ToLibrary(boxes.SideA.Center), axis), Tolerance);
  }

  /// <summary>
  /// A half (here side B's) spans the whole 1 × 1 face from the pivot and half the thickness across it.
  /// </summary>
  [Theory]
  [MemberData(nameof(Faces))]
  public void Layout_HalfCoversFaceAndHalfThickness(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Act
    FaceBoxes boxes = FaceBoxLayout.Layout(pivot, rotation, axis, Thickness);

    // Assert: The world box of side B spans [pivot, pivot + 1] in-plane and thickness / 2 across.
    LevelBox box = boxes.SideB;
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    NumVector3 min = ToLibrary(new Vector3(bounds.Minimum.X, bounds.Minimum.Y, bounds.Maximum.Z));
    NumVector3 max = ToLibrary(new Vector3(bounds.Maximum.X, bounds.Maximum.Y, bounds.Minimum.Z));

    foreach (EnDimension other in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      float start = Along(pivot, other);
      if (other == axis)
      {
        Assert.Equal(start, Along(min, other), Tolerance);
        Assert.Equal(start + Thickness / 2.0f, Along(max, other), Tolerance);
      }
      else
      {
        Assert.Equal(start, Along(min, other), Tolerance);
        Assert.Equal(start + 1.0f, Along(max, other), Tolerance);
      }
    }
  }

  /// <summary>
  /// A non-positive thickness is rejected.
  /// </summary>
  [Fact]
  public void Layout_ZeroThickness_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => FaceBoxLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, EnDimension.Y, 0.0f));
  }
}
