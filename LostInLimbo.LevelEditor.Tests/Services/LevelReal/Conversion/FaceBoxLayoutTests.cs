using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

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
  /// Each half spans the whole 1 × 1 face from the pivot and half the thickness across it.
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
  /// Edge extensions widen a half on exactly their edges: U− and V+ here, on side B only.
  /// </summary>
  [Theory]
  [MemberData(nameof(Faces))]
  public void Layout_Extensions_WidenOnlyTheirEdges(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Arrange
    const float uMin = 0.1f, vMax = 0.3f;
    var extensions = new FaceExtensions(EdgeExtensions.None, new EdgeExtensions(uMin, 0.0f, 0.0f, vMax));
    (EnDimension u, EnDimension v) = FaceJoins.InPlaneAxes(axis);

    // Act
    FaceBoxes boxes = FaceBoxLayout.Layout(pivot, rotation, axis, Thickness, extensions);

    // Assert: Side B spans [start − 0.1, start + 1] along U and [start, start + 1.3] along V; side A is unchanged.
    (NumVector3 minB, NumVector3 maxB) = LibraryBounds(boxes.SideB);
    Assert.Equal(Along(pivot, u) - uMin, Along(minB, u), Tolerance);
    Assert.Equal(Along(pivot, u) + 1.0f, Along(maxB, u), Tolerance);
    Assert.Equal(Along(pivot, v), Along(minB, v), Tolerance);
    Assert.Equal(Along(pivot, v) + 1.0f + vMax, Along(maxB, v), Tolerance);

    (NumVector3 minA, NumVector3 maxA) = LibraryBounds(boxes.SideA);
    Assert.Equal(Along(pivot, u), Along(minA, u), Tolerance);
    Assert.Equal(Along(pivot, v) + 1.0f, Along(maxA, v), Tolerance);
  }

  /// <summary>
  /// World bounds of a box, in the library frame.
  /// </summary>
  /// <param name="box">Stride box.</param>
  /// <returns>Library-frame minimum and maximum.</returns>
  private static (NumVector3 Min, NumVector3 Max) LibraryBounds(LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    // Library y = −Stride z, so the Stride z extremes swap.
    return (ToLibrary(new Vector3(bounds.Minimum.X, bounds.Minimum.Y, bounds.Maximum.Z)),
            ToLibrary(new Vector3(bounds.Maximum.X, bounds.Maximum.Y, bounds.Minimum.Z)));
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
