using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="UnknownPieceLayout"/>: the magenta box follows the pivot convention of the
/// piece's source.
/// </summary>
public sealed class UnknownPieceLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Pivot used by the tests.</summary>
  private static readonly NumVector3 Pivot = new(2, 3, 4);

  /// <summary>
  /// Panel frames on each axis: axis, panel rotation (identity for Y faces, +90° about Z for X faces,
  /// −90° about X for Z faces).
  /// </summary>
  public static TheoryData<EnDimension, NumQuaternion> Panels => new()
  {
    { EnDimension.X, NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f) },
    { EnDimension.Y, NumQuaternion.Identity },
    { EnDimension.Z, NumQuaternion.CreateFromAxisAngle(NumVector3.UnitX, -MathF.PI / 2.0f) },
  };

  /// <summary>
  /// World bounds of a Stride box, in the library frame: minimum and maximum corner.
  /// </summary>
  private static (NumVector3 Min, NumVector3 Max) Bounds(LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    // Library (x, y, z) = Stride (x, −z, y), so the Stride z extremes swap.
    return (new NumVector3(bounds.Minimum.X, -bounds.Maximum.Z, bounds.Minimum.Y),
            new NumVector3(bounds.Maximum.X, -bounds.Minimum.Z, bounds.Maximum.Y));
  }

  /// <summary>Component of a library vector along an axis.</summary>
  private static float Along(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>In-plane axes of a panel: U and V (local X = U, local Z = V).</summary>
  private static (EnDimension U, EnDimension V) InPlaneAxes(EnDimension axis) => axis switch
  {
    EnDimension.X => (EnDimension.Y, EnDimension.Z),
    EnDimension.Y => (EnDimension.X, EnDimension.Z),
    _ => (EnDimension.X, EnDimension.Y),
  };

  /// <summary>
  /// An opening piece's box covers its rect from the pivot (minimum corner), centered across the plane.
  /// </summary>
  [Theory]
  [MemberData(nameof(Panels))]
  public void Layout_OpeningSource_SpansRectFromMinCorner(EnDimension axis, NumQuaternion rotation)
  {
    // Arrange: 2 × 1 rect, scale 1 across the plane.
    var scale = new NumVector3(2.0f, 1.0f, 1.0f);
    (EnDimension u, EnDimension v) = InPlaneAxes(axis);

    // Act
    (NumVector3 min, NumVector3 max) = Bounds(UnknownPieceLayout.Layout(Pivot, rotation, scale, EnPieceSource.Opening));

    // Assert: [pivot, pivot + 2] along U, [pivot, pivot + 1] along V, ±0.5 across.
    Assert.Equal(Along(Pivot, u), Along(min, u), Tolerance);
    Assert.Equal(Along(Pivot, u) + 2.0f, Along(max, u), Tolerance);
    Assert.Equal(Along(Pivot, v), Along(min, v), Tolerance);
    Assert.Equal(Along(Pivot, v) + 1.0f, Along(max, v), Tolerance);
    Assert.Equal(Along(Pivot, axis) - 0.5f, Along(min, axis), Tolerance);
    Assert.Equal(Along(Pivot, axis) + 0.5f, Along(max, axis), Tolerance);
  }

  /// <summary>
  /// A cells piece (notch filler) spans from its pivot (minimum corner) to pivot + scale.
  /// </summary>
  [Fact]
  public void Layout_CellsSource_SpansFromMinCorner()
  {
    // Arrange
    var scale = new NumVector3(0.1f, 0.2f, 3.0f);

    // Act
    (NumVector3 min, NumVector3 max) = Bounds(UnknownPieceLayout.Layout(Pivot, NumQuaternion.Identity, scale, EnPieceSource.Cells));

    // Assert: Minimum corner at the pivot, maximum at pivot + scale.
    Assert.Equal(Pivot.X, min.X, Tolerance);
    Assert.Equal(Pivot.Y, min.Y, Tolerance);
    Assert.Equal(Pivot.Z, min.Z, Tolerance);
    Assert.Equal(Pivot.X + 0.1f, max.X, Tolerance);
    Assert.Equal(Pivot.Y + 0.2f, max.Y, Tolerance);
    Assert.Equal(Pivot.Z + 3.0f, max.Z, Tolerance);
  }

  /// <summary>
  /// An entity piece's box stays centered on its pivot.
  /// </summary>
  [Fact]
  public void Layout_EntitySource_CentredOnPivot()
  {
    // Arrange
    var scale = new NumVector3(1.0f, 2.0f, 4.0f);

    // Act
    (NumVector3 min, NumVector3 max) = Bounds(UnknownPieceLayout.Layout(Pivot, NumQuaternion.Identity, scale, EnPieceSource.Entity));

    // Assert: Half the scale on each side of the pivot.
    Assert.Equal(Pivot.X - 0.5f, min.X, Tolerance);
    Assert.Equal(Pivot.Y + 1.0f, max.Y, Tolerance);
    Assert.Equal(Pivot.Z - 2.0f, min.Z, Tolerance);
  }

  /// <summary>
  /// Non-positive or non-finite scale components count as 1.
  /// </summary>
  [Fact]
  public void Layout_InvalidScale_CountsAsOne()
  {
    // Arrange
    var scale = new NumVector3(0.0f, -2.0f, float.NaN);

    // Act
    (NumVector3 min, NumVector3 max) = Bounds(UnknownPieceLayout.Layout(Pivot, NumQuaternion.Identity, scale, EnPieceSource.Cells));

    // Assert: A unit box from the pivot.
    Assert.Equal(Pivot + NumVector3.One, max);
    Assert.Equal(Pivot, min);
  }
}
