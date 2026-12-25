using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="ViewTargets"/>. Expected values are Stride coordinates: library (x, y, z) is (x, z, −y).
/// </summary>
public sealed class ViewTargetsTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Checks that two vectors are nearly equal.</summary>
  private static void AssertNear(Vector3 expected, Vector3? actual) =>
    Assert.True(actual is { } point && Vector3.Distance(expected, point) < Tolerance, $"Expected {expected}, got {actual}.");

  /// <summary>Finds the corners of a box that isn't turned.</summary>
  private static (Vector3 Min, Vector3 Max) CornersOf(LevelBox box) => (box.Center - box.Scale / 2.0f, box.Center + box.Scale / 2.0f);

  /// <summary>
  /// An entity is its type's box, turned with it, and looks where its local +Y points.
  /// </summary>
  [Fact]
  public void Of_Entity_IsItsTurnedBox()
  {
    // Arrange: A quarter turn to the left: +Y points to -X.
    var map = new LilMap
    {
      Strings = ["", "test.sofa"],
      EntityTypes = [new LilEntityType(), new LilEntityType { Id = 1, Key = 1, BoxMin = new NumVector3(-1, -0.4f, 0), BoxMax = new NumVector3(1, 0.4f, 0.8f) }],
      Entities = [new LilEntity { Id = 1, Type = 1, Position = new NumVector3(5, 6, 0), Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2) }],
    };

    // Act
    ViewTarget target = ViewTargets.Of(map, map.Entities[0], null);

    // Assert
    AssertNear(new Vector3(5, 0.4f, -6), target.Box.Center);
    AssertNear(new Vector3(2, 0.8f, 0.8f), target.Box.Scale);
    AssertNear(-Vector3.UnitX, target.Front);
    // Assert: Its long side runs along the map's Y, which is Stride's Z.
    AssertNear(Vector3.UnitZ, Vector3.Transform(Vector3.UnitX, target.Box.Rotation) * -1.0f);

    // Act + Assert: Drawn elsewhere, it is looked at there; a place that makes no sense is ignored.
    var drawn = new LilPiece { Position = new NumVector3(5, 6.1f, 0), Rotation = NumQuaternion.Identity };
    AssertNear(new Vector3(5, 0.4f, -6.1f), ViewTargets.Of(map, map.Entities[0], drawn).Box.Center);
    AssertNear(-Vector3.UnitZ, ViewTargets.Of(map, map.Entities[0], drawn).Front);
    AssertNear(target.Box.Center, ViewTargets.Of(map, map.Entities[0], drawn with { Position = new NumVector3(float.NaN) }).Box.Center);
  }

  /// <summary>
  /// An entity whose type can't be read is a small box around its position, without a front.
  /// </summary>
  [Fact]
  public void Of_EntityOfUnknownType_IsASmallBox()
  {
    // Arrange
    var map = new LilMap { Entities = [new LilEntity { Id = 1, Type = 9, Position = new NumVector3(1, 2, 3) }] };

    // Act
    ViewTarget target = ViewTargets.Of(map, map.Entities[0], null);

    // Assert
    AssertNear(new Vector3(1, 3, -2), target.Box.Center);
    Assert.Null(target.Front);
  }

  /// <summary>
  /// An opening is its clear area, flat in the wall, and its front follows the side it names.
  /// </summary>
  [Theory]
  [InlineData(EnFaceSide.A, 1.0f)] // toward -Y of the map, +Z of Stride
  [InlineData(EnFaceSide.B, -1.0f)]
  public void Of_Opening_IsItsClearArea(EnFaceSide front, float frontZ)
  {
    // Arrange: In the plane y = 5, x from 2 to 3, z from 0 to 2.
    var opening = new LilOpening
    {
      Id = 1, Rect = new LilFaceRect(EnDimension.Y, 5, 2, 0, 1, 2), Inset = new LilInset(0.1f, 0, 0.2f, 0.3f), Front = front,
    };

    // Act
    ViewTarget target = ViewTargets.Of(opening);

    // Assert
    (Vector3 min, Vector3 max) = CornersOf(target.Box);
    AssertNear(new Vector3(2.1f, 0, -5), min);
    AssertNear(new Vector3(2.8f, 1.7f, -5), max);
    AssertNear(new Vector3(0, 0, frontZ), target.Front);
  }

  /// <summary>
  /// A trapdoor has no level front. An inset that leaves nothing is ignored.
  /// </summary>
  [Fact]
  public void Of_Trapdoor_HasNoFront()
  {
    // Arrange: In the plane z = 3, x from 1 to 2, y from 4 to 6.
    var opening = new LilOpening { Id = 1, Rect = new LilFaceRect(EnDimension.Z, 3, 1, 4, 1, 2), Inset = new LilInset(1, 0, 1, 0) };

    // Act
    ViewTarget target = ViewTargets.Of(opening);

    // Assert
    (Vector3 min, Vector3 max) = CornersOf(target.Box);
    AssertNear(new Vector3(1, 3, -6), min);
    AssertNear(new Vector3(2, 3, -4), max);
    Assert.Null(target.Front);
  }

  /// <summary>
  /// Stairs are their outer box, or without a usable one their cells. Their front is where they start.
  /// </summary>
  [Fact]
  public void Of_Stairs_FrontIsWhereTheyStart()
  {
    // Arrange: Up toward +X.
    var stairs = new LilFeature
    {
      Id = 1, Kind = EnFeatureKind.Stairs, Box = new LilBox(new LilPoint(4, 0, 0), new LilPoint(3, 1, 3)), Direction = EnDir.E,
      OuterMin = new NumVector3(0, 0.1f, 0), OuterMax = new NumVector3(3, 0.9f, 3),
    };

    // Act
    ViewTarget target = ViewTargets.Of(new LilMap(), stairs, null, null);
    ViewTarget whole = ViewTargets.Of(new LilMap(), stairs with { OuterMax = NumVector3.Zero }, null, null);

    // Assert
    (Vector3 min, Vector3 max) = CornersOf(target.Box);
    AssertNear(new Vector3(4, 0, -0.9f), min);
    AssertNear(new Vector3(7, 3, -0.1f), max);
    AssertNear(-Vector3.UnitX, target.Front);
    AssertNear(new Vector3(3, 3, 1), whole.Box.Scale);
    Assert.Null(ViewTargets.Of(new LilMap(), stairs with { Direction = null }, null, null).Front);
  }

  /// <summary>
  /// Stairs that are drawn are the box of their piece.
  /// </summary>
  [Fact]
  public void Of_DrawnStairs_IsTheBoxOfTheirPiece()
  {
    // Arrange: Up toward +Y, and shifted by 5 cm. The asset is 1 m wide around its pivot, 1 m long and high.
    var stairs = new LilFeature { Id = 1, SpaceId = 1, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 3, 3)), Direction = EnDir.N };
    var map = new LilMap { Spaces = [new LilSpace { Id = 1 }], Features = [stairs] };
    var piece = new LilPiece
    {
      SpaceId = 1, Position = new NumVector3(0.55f, 0, 0), Scale = new NumVector3(0.8f, 3, 3), Source = new LilPieceSource(EnPieceSource.Feature, null, null, 1),
    };

    // Act
    ViewTarget target = ViewTargets.Of(map, stairs, piece, TestCatalogs.Surfaces().Assets.Assets[TestCatalogs.StairsKey]);

    // Assert
    (Vector3 min, Vector3 max) = CornersOf(target.Box);
    AssertNear(new Vector3(0.15f, 0, -3), min);
    AssertNear(new Vector3(0.95f, 3, 0), max);
    AssertNear(Vector3.UnitZ, target.Front);
  }
}
