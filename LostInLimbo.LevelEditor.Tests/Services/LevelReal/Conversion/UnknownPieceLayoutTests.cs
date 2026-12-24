using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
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

  /// <summary>Lays out the box of a piece at <see cref="Pivot"/> that was made for nothing the map knows.</summary>
  private static LevelBox Layout(NumQuaternion rotation, NumVector3 scale, EnPieceSource source) =>
    UnknownPieceLayout.Layout(new LilMap(), new LilPiece { Position = Pivot, Rotation = rotation, Scale = scale, Source = new LilPieceSource(source, null, null, 1) });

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
    (NumVector3 min, NumVector3 max) = Bounds(Layout(rotation, scale, EnPieceSource.Opening));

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
    (NumVector3 min, NumVector3 max) = Bounds(Layout(NumQuaternion.Identity, scale, EnPieceSource.Cells));

    // Assert: Minimum corner at the pivot, maximum at pivot + scale.
    Assert.Equal(Pivot.X, min.X, Tolerance);
    Assert.Equal(Pivot.Y, min.Y, Tolerance);
    Assert.Equal(Pivot.Z, min.Z, Tolerance);
    Assert.Equal(Pivot.X + 0.1f, max.X, Tolerance);
    Assert.Equal(Pivot.Y + 0.2f, max.Y, Tolerance);
    Assert.Equal(Pivot.Z + 3.0f, max.Z, Tolerance);
  }

  /// <summary>
  /// The box of an entity's piece is that of its type in the map, turned with the piece.
  /// </summary>
  [Fact]
  public void Layout_EntitySource_IsTheTypesBox()
  {
    // Arrange: A thing on the ceiling, whose pivot is at its top, a quarter turn around Z.
    var editor = new LevelMapEditor(new LilMap(), 1L);
    int space = editor.AddSpace();
    ushort type = editor.AddEntityType(new LilEntityTypeSpec { Key = "test.unknown", BoxMin = new NumVector3(-0.1f, -0.2f, -0.6f), BoxMax = new NumVector3(0.1f, 0.4f, 0), Occupancy = EnOccupancy.Body });
    editor.FillOwners(space, new LilBox(new LilPoint(-1, -1, -1), new LilPoint(2, 2, 2)), editor.AddArea(new LilAreaSpec { SpaceId = space }));
    NumQuaternion rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2);
    int entity = editor.AddEntity(new LilEntitySpec { Kind = EnEntityKind.Prop, Type = type, SpaceId = space, Position = new NumVector3(0.5f), Rotation = rotation, Anchor = default, Mount = EnMount.None });
    var piece = new LilPiece { SpaceId = space, Position = Pivot, Rotation = rotation, Source = new LilPieceSource(EnPieceSource.Entity, null, null, entity) };

    // Act
    (NumVector3 min, NumVector3 max) = Bounds(UnknownPieceLayout.Layout(editor.Map, piece));

    // Assert: Local +Y looks along −X.
    Assert.True(NumVector3.Distance(Pivot + new NumVector3(-0.4f, -0.1f, -0.6f), min) < Tolerance, $"Minimum {min}.");
    Assert.True(NumVector3.Distance(Pivot + new NumVector3(0.2f, 0.1f, 0), max) < Tolerance, $"Maximum {max}.");
  }

  /// <summary>
  /// The box of a feature's piece starts at the middle of its lower edge at −Y.
  /// </summary>
  [Fact]
  public void Layout_FeatureSource_StartsAtItsFoot()
  {
    // Act
    (NumVector3 min, NumVector3 max) = Bounds(Layout(NumQuaternion.Identity, new NumVector3(1, 2, 4), EnPieceSource.Feature));

    // Assert
    Assert.Equal((Pivot + new NumVector3(-0.5f, 0, 0), Pivot + new NumVector3(0.5f, 2, 4)), (min, max));
  }

  /// <summary>
  /// The box of a piece whose entity the map doesn't know is centered on its pivot.
  /// </summary>
  [Fact]
  public void Layout_UnknownEntity_CentredOnPivot()
  {
    // Act
    (NumVector3 min, NumVector3 max) = Bounds(Layout(NumQuaternion.Identity, new NumVector3(1, 2, 4), EnPieceSource.Entity));

    // Assert: Half the scale on each side of the pivot.
    Assert.Equal((Pivot - new NumVector3(0.5f, 1, 2), Pivot + new NumVector3(0.5f, 1, 2)), (min, max));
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
    (NumVector3 min, NumVector3 max) = Bounds(Layout(NumQuaternion.Identity, scale, EnPieceSource.Cells));

    // Assert: A unit box from the pivot.
    Assert.Equal(Pivot + NumVector3.One, max);
    Assert.Equal(Pivot, min);
  }
}
