using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="MapObjectBounds"/> with a hand-made map. Expected values are Stride coordinates: library
/// (x, y, z) is (x, z, −y).
/// </summary>
public sealed class MapObjectBoundsTests
{
  /// <summary>Door in the plane y = 5: x from 2 to 3, z from 0 to 2.</summary>
  private static readonly LilFaceRect DoorFaces = FacesOn(EnDimension.Y, 5, new LilPoint(2, 5, 0), new LilPoint(1, 1, 2));

  /// <summary>Extent of <see cref="DoorFaces"/>.</summary>
  private static readonly BoundingBox DoorBounds = new(new Vector3(2, 0, -5), new Vector3(3, 2, -5));

  /// <summary>Extent of the stairs, from (4, 0, 0) to (6, 1, 3) in the library's frame.</summary>
  private static readonly BoundingBox StairsBounds = new(new Vector3(4, 0, -1), new Vector3(6, 3, 0));

  /// <summary>Map under test.</summary>
  private readonly LilMap _map = new()
  {
    Areas =
    [
      new LilMapArea { Id = 1, Bounds = new LilBox(new LilPoint(1, 2, 3), new LilPoint(4, 5, 6)) },
      new LilMapArea { Id = 2 },
      new LilMapArea { Id = 3, Bounds = new LilBox(new LilPoint(10, 2, 3), new LilPoint(1, 1, 1)) },
    ],
    Openings = [new LilOpening { Id = 1, Rect = DoorFaces }, new LilOpening { Id = 2, Rect = DoorFaces with { Plane = 50 }, Removed = true }],
    Features = [new LilFeature { Id = 1, Box = new LilBox(new LilPoint(4, 0, 0), new LilPoint(2, 1, 3)) }],
  };

  /// <summary>
  /// Finds the face rectangle that covers one side of a box of cells.
  /// </summary>
  /// <param name="axis">Axis across the faces.</param>
  /// <param name="plane">Their plane.</param>
  /// <param name="min">First cell behind the faces.</param>
  /// <param name="size">Size of the cells.</param>
  /// <returns>Rectangle.</returns>
  private static LilFaceRect FacesOn(EnDimension axis, int plane, LilPoint min, LilPoint size)
  {
    // U and V are found by trying, so the test does not repeat the library's rule for them.
    var cells = new LilBox(min, size);
    int[] numbers = [min.X, min.Y, min.Z], sizes = [size.X, size.Y, size.Z];
    for (int u = 0; u < 3; u++)
    {
      for (int v = 0; v < 3; v++)
      {
        var rect = new LilFaceRect(axis, plane, numbers[u], numbers[v], sizes[u], sizes[v]);
        if (rect.GetCells(EnFaceSide.B) == cells || rect.GetCells(EnFaceSide.A) == cells) return rect;
      }
    }
    throw new InvalidOperationException("No such rectangle.");
  }

  /// <summary>
  /// An area is where its cells are.
  /// </summary>
  [Fact]
  public void Area_ItsCells()
  {
    // Act + Assert: One that owns no cells has no place.
    Assert.Equal(new BoundingBox(new Vector3(1, 3, -7), new Vector3(5, 9, -2)), MapObjectBounds.Of(_map, _map.Areas[0]));
    Assert.Null(MapObjectBounds.Of(_map, _map.Areas[1]));
  }

  /// <summary>
  /// A space is where its cells are.
  /// </summary>
  [Fact]
  public void Space_ItsCells()
  {
    // Act + Assert: An empty space has no place.
    Assert.Null(MapObjectBounds.Of(_map, new LilSpace()));
  }

  /// <summary>
  /// Openings and portals are flat, in the plane of their faces. For a portal its entry counts, not its exit.
  /// </summary>
  [Fact]
  public void OpeningAndPortal_FlatInTheirPlane()
  {
    // Arrange: A portal whose exit is far away.
    var portal = new LilPortal { From = new LilPortalEnd(1, DoorFaces, EnFaceSide.A), To = new LilPortalEnd(1, DoorFaces with { Plane = 900 }, EnFaceSide.A) };

    // Act + Assert: The door's faces.
    Assert.Equal(DoorBounds, MapObjectBounds.Of(_map, _map.Openings[0]));
    Assert.Equal(DoorBounds, MapObjectBounds.Of(_map, portal));
  }

  /// <summary>
  /// An opening lies in the plane of its faces, whatever axis they are across.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void Opening_OnEveryAxis(EnDimension axis)
  {
    // Arrange: One cell behind the faces, so its near side is the extent.
    LilFaceRect rect = LilFaceRect.FromFace(new LilFaceRef(new LilPoint(3, 4, 5), axis));

    // Act
    BoundingBox bounds = Assert.NotNull(MapObjectBounds.Of(_map, new LilOpening { Rect = rect }));

    // Assert: From the cell's minimum corner, one long except across the plane.
    Vector3 size = LevelCoordinates.ToStrideScale(new NumVector3(
      axis == EnDimension.X ? 0 : 1, axis == EnDimension.Y ? 0 : 1, axis == EnDimension.Z ? 0 : 1));
    Assert.Equal(size, bounds.Maximum - bounds.Minimum);
    Assert.Equal((3f, 5f, -4f), (bounds.Minimum.X, bounds.Minimum.Y, bounds.Maximum.Z));
  }

  /// <summary>
  /// A passage is where the openings, features and portals that realize it are; else where it is planned; else where its
  /// areas are.
  /// </summary>
  [Fact]
  public void Passage_WhatRealizesIt_ElseRegion_ElseAreas()
  {
    // Act + Assert: Everything that is there; a removed or missing part is skipped.
    var passage = new LilPassage { AreaA = 1, AreaB = 3, Region = DoorFaces, OpeningIds = [1, 2, 99], FeatureIds = [1] };
    Assert.Equal(BoundingBox.Merge(DoorBounds, StairsBounds), MapObjectBounds.Of(_map, passage));

    // Act + Assert: Not realized: the faces planned for it.
    Assert.Equal(DoorBounds, MapObjectBounds.Of(_map, passage with { OpeningIds = [], FeatureIds = [] }));

    // Act + Assert: No plan either: both areas; without a place for any of them there is none.
    LilPassage bare = passage with { OpeningIds = [2], FeatureIds = [], Region = null };
    Assert.Equal(new BoundingBox(new Vector3(1, 3, -7), new Vector3(11, 9, -2)), MapObjectBounds.Of(_map, bare));
    Assert.Null(MapObjectBounds.Of(_map, bare with { AreaA = 2, AreaB = 0 }));
  }

  /// <summary>
  /// An entity is where the box of its type is, turned with the entity.
  /// </summary>
  [Fact]
  public void Entity_BoxOfItsType_Turned()
  {
    // Arrange: 3 m long to its right, turned a quarter to the left, so it reaches along +Y.
    _map.Strings.Add("ent.bench");
    _map.EntityTypes.Add(new LilEntityType { Id = 1, Key = 1, Box = new(NumVector3.Zero, new NumVector3(3, 1, 2)), InnerBox = new(NumVector3.Zero, new NumVector3(3, 1, 2)) });
    var entity = new LilEntity
    {
      Id = 1, Type = 1, Position = new NumVector3(10, 20, 30), Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2),
    };

    // Act
    BoundingBox bounds = Assert.NotNull(MapObjectBounds.Of(_map, entity));

    // Assert: The straight box around the turned one.
    Assert.True(Vector3.Distance(new Vector3(9, 30, -23), bounds.Minimum) < 1e-3f, $"{bounds}");
    Assert.True(Vector3.Distance(new Vector3(10, 32, -20), bounds.Maximum) < 1e-3f, $"{bounds}");
  }

  /// <summary>
  /// An entity whose type can't be read gets a box of 1 m around its position.
  /// </summary>
  [Fact]
  public void Entity_UnknownType_AroundItsPosition()
  {
    // Act + Assert: Half a meter to every side.
    Assert.Equal(new BoundingBox(new Vector3(0.5f, 2.5f, -2.5f), new Vector3(1.5f, 3.5f, -1.5f)),
                 MapObjectBounds.Of(_map, new LilEntity { Id = 1, Type = 7, Position = new NumVector3(1, 2, 3) }));
  }

  /// <summary>
  /// An object link spans both of its ends; a missing end is skipped.
  /// </summary>
  [Fact]
  public void ObjectLink_BothEnds()
  {
    // Act + Assert: Both ends, then only the one that exists.
    var link = new LilObjectLink { A = LilMapObjectRef.Opening(1), B = LilMapObjectRef.Feature(1) };
    Assert.Equal(BoundingBox.Merge(DoorBounds, StairsBounds), MapObjectBounds.Of(_map, link));
    Assert.Equal(StairsBounds, MapObjectBounds.Of(_map, link with { A = LilMapObjectRef.Entity(5) }));
  }

  /// <summary>
  /// A piece is where the thing it was made from is.
  /// </summary>
  [Fact]
  public void Piece_ItsSource()
  {
    // Arrange
    BoundingBox? Of(LilPieceSource source) => MapObjectBounds.Of(_map, new LilPiece { Source = source });

    // Act + Assert: Each kind of source; a missing one gives none.
    Assert.Equal(StairsBounds, Of(new LilPieceSource(EnPieceSource.Cells, _map.Features[0].Box, null, 0)));
    Assert.Equal(DoorBounds, Of(new LilPieceSource(EnPieceSource.Faces, null, DoorFaces, 0)));
    Assert.Equal(DoorBounds, Of(new LilPieceSource(EnPieceSource.Opening, null, null, 1)));
    Assert.Equal(StairsBounds, Of(new LilPieceSource(EnPieceSource.Feature, null, null, 1)));
    Assert.Null(Of(new LilPieceSource(EnPieceSource.Entity, null, null, 1)));
  }

  /// <summary>
  /// Anything that isn't a map object with a place is refused.
  /// </summary>
  [Fact]
  public void SomethingElse_Throws()
  {
    // Act + Assert: Refused.
    Assert.Throws<ArgumentException>(() => MapObjectBounds.Of(_map, "door"));
  }
}
