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
/// Headless tests for <see cref="CollisionBoxes"/> on maps built with the library's map editor.
/// </summary>
public sealed class CollisionBoxesTests
{
  /// <summary>Key of the test type.</summary>
  private const string ToiletKey = "test.toilet";

  /// <summary>Cells per side of the owned test floor (x and y from 0, z = 0).</summary>
  private const int FloorSize = 4;

  /// <summary>Tolerance for float comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Box of the test type: 0.4 × 0.6 × 0.8 m, standing on its pivot.</summary>
  private static readonly LilLocalBox Body = new(new NumVector3(-0.2f, -0.3f, 0.0f), new NumVector3(0.2f, 0.3f, 0.8f));

  /// <summary>Solid collision box of the test type: smaller than what is drawn.</summary>
  private static readonly LilMapCollision Solid = new(new NumVector3(-0.1f, -0.3f, 0.0f), new NumVector3(0.1f, 0.3f, 0.5f));

  /// <summary>Clear collision box of the test type: room in front (+Y).</summary>
  private static readonly LilMapCollision Clear = new(new NumVector3(-0.3f, 0.3f, 0.0f), new NumVector3(0.3f, 0.9f, 1.8f), Clear: true);

  /// <summary>A map with one space whose floor cells are owned by an area.</summary>
  private readonly LilMap _map = new();

  /// <summary>The library's map editor on the map.</summary>
  private readonly LevelMapEditor _editor;

  /// <summary>Id of the space.</summary>
  private readonly int _spaceId;

  /// <summary>
  /// Creates the map, its space and the owned floor.
  /// </summary>
  public CollisionBoxesTests()
  {
    _editor = new LevelMapEditor(_map, 1L);
    _spaceId = _editor.AddSpace();
    int areaId = _editor.AddArea(new LilAreaSpec { SpaceId = _spaceId });
    for (int x = 0; x < FloorSize; x++)
    {
      for (int y = 0; y < FloorSize; y++) _editor.SetOwner(_spaceId, new LilPoint(x, y, 0), areaId);
    }
  }

  /// <summary>Adds the test type.</summary>
  /// <param name="collisions">Its map collision boxes.</param>
  /// <returns>Type index.</returns>
  private ushort AddType(params LilMapCollision[] collisions) =>
    _editor.AddEntityType(new LilEntityTypeSpec { Key = ToiletKey, Box = Body, MapCollisions = collisions, Occupancy = EnOccupancy.Body });

  /// <summary>Adds a free-standing entity.</summary>
  /// <param name="type">Type index.</param>
  /// <param name="position">Pivot position.</param>
  /// <param name="rotation">Rotation; identity when null.</param>
  /// <param name="kind">Entity kind.</param>
  /// <returns>Entity id.</returns>
  private int AddEntity(ushort type, NumVector3 position, NumQuaternion? rotation = null, EnEntityKind kind = EnEntityKind.Prop) =>
    _editor.AddEntity(new LilEntitySpec
    {
      Kind = kind,
      Type = type,
      SpaceId = _spaceId,
      Position = position,
      Rotation = rotation ?? NumQuaternion.Identity,
      Anchor = new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z)),
      Mount = EnMount.None,
    });

  /// <summary>Asserts that a drawn box covers a box given in library axes, up to the few millimeters it is drawn off it.</summary>
  /// <param name="min">Expected minimum corner, library frame.</param>
  /// <param name="max">Expected maximum corner, library frame.</param>
  /// <param name="actual">The drawn box.</param>
  private static void AssertCovers(NumVector3 min, NumVector3 max, LevelBox actual)
  {
    float slack = OverlayLayout.ReservedBoxInset + Tolerance;
    Vector3 half = actual.Scale / 2.0f;
    BoundingBox drawn = BoundingBox.Empty;
    for (int corner = 0; corner < 8; corner++)
    {
      var local = new Vector3((corner & 1) == 0 ? -half.X : half.X, (corner & 2) == 0 ? -half.Y : half.Y, (corner & 4) == 0 ? -half.Z : half.Z);
      Vector3 point = actual.Center + Vector3.Transform(local, actual.Rotation);
      drawn = BoundingBox.Merge(drawn, new BoundingBox(point, point));
    }
    Vector3 one = LevelCoordinates.ToStridePosition(min), other = LevelCoordinates.ToStridePosition(max);
    (Vector3 expectedMin, Vector3 expectedMax) = (Vector3.Min(one, other), Vector3.Max(one, other));
    Assert.True(Vector3.Distance(expectedMin, drawn.Minimum) <= slack * 2 && Vector3.Distance(expectedMax, drawn.Maximum) <= slack * 2,
                $"Expected {expectedMin}..{expectedMax}, got {drawn.Minimum}..{drawn.Maximum}.");
  }

  /// <summary>
  /// A type with collision boxes of its own gives these, solid and clear ones told apart, and not the box it is drawn in.
  /// </summary>
  [Fact]
  public void Collect_OwnBoxes_InTheirOrder()
  {
    // Arrange
    int id = AddEntity(AddType(Solid, Clear), new NumVector3(1.5f, 1.5f, 0.0f));

    // Act
    CollisionBoxesResult result = CollisionBoxes.Collect(_map);

    // Assert: Both boxes at the entity's place.
    Assert.Empty(result.Problems);
    Assert.Equal([(_spaceId, id, ToiletKey, false), (_spaceId, id, ToiletKey, true)],
                 result.Boxes.Select(box => (box.SpaceId, box.EntityId, box.Key, box.Clear)));
    AssertCovers(new NumVector3(1.4f, 1.2f, 0.0f), new NumVector3(1.6f, 1.8f, 0.5f), result.Boxes[0].Box);
    AssertCovers(new NumVector3(1.2f, 1.8f, 0.0f), new NumVector3(1.8f, 2.4f, 1.8f), result.Boxes[1].Box);
  }

  /// <summary>
  /// A type without collision boxes gives its box as a solid one.
  /// </summary>
  [Fact]
  public void Collect_NoOwnBoxes_GivesTheTypesBox()
  {
    // Arrange
    AddEntity(AddType(), new NumVector3(1.5f, 1.5f, 0.0f));

    // Act
    CollisionBoxesResult result = CollisionBoxes.Collect(_map);

    // Assert
    CollisionBox box = Assert.Single(result.Boxes);
    Assert.False(box.Clear);
    AssertCovers(new NumVector3(1.3f, 1.2f, 0.0f), new NumVector3(1.7f, 1.8f, 0.8f), box.Box);
  }

  /// <summary>
  /// The boxes turn with their entity.
  /// </summary>
  [Fact]
  public void Collect_TurnedEntity_BoxesFollow()
  {
    // Arrange: A quarter turn about Z takes the front from +Y to -X.
    AddEntity(AddType(Solid, Clear), new NumVector3(2.5f, 1.5f, 0.0f), NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f));

    // Act
    CollisionBoxesResult result = CollisionBoxes.Collect(_map);

    // Assert
    AssertCovers(new NumVector3(2.2f, 1.4f, 0.0f), new NumVector3(2.8f, 1.6f, 0.5f), result.Boxes[0].Box);
    AssertCovers(new NumVector3(1.6f, 1.2f, 0.0f), new NumVector3(2.2f, 1.8f, 1.8f), result.Boxes[1].Box);
  }

  /// <summary>
  /// The boxes are where the entity is drawn, which may be off its place in the map; pieces of others don't matter.
  /// </summary>
  [Fact]
  public void Collect_ShiftedPiece_BoxesAtThePiece()
  {
    // Arrange: The piece is 0.1 m off along X. A feature with the same id is elsewhere.
    int id = AddEntity(AddType(), new NumVector3(1.5f, 1.5f, 0.0f));
    _map.Pieces.Add(new LilPiece { Position = new NumVector3(9.0f, 9.0f, 0.0f), Source = new LilPieceSource(EnPieceSource.Feature, null, null, id) });
    _map.Pieces.Add(new LilPiece { Position = new NumVector3(1.6f, 1.5f, 0.0f), Source = new LilPieceSource(EnPieceSource.Entity, null, null, id) });

    // Act
    CollisionBoxesResult result = CollisionBoxes.Collect(_map);

    // Assert
    AssertCovers(new NumVector3(1.4f, 1.2f, 0.0f), new NumVector3(1.8f, 1.8f, 0.8f), Assert.Single(result.Boxes).Box);
  }

  /// <summary>
  /// Removed entities, reservations and what takes no space have none.
  /// </summary>
  [Fact]
  public void Collect_WhatDoesNotCollide_LeftOut()
  {
    // Arrange
    ushort type = AddType();
    ushort marker = _editor.AddEntityType(new LilEntityTypeSpec { Key = "test.marker", Box = Body, Occupancy = EnOccupancy.None });
    int removed = AddEntity(type, new NumVector3(0.5f, 0.5f, 0.0f));
    _map.Entities[removed - 1].Removed = true;
    AddEntity(type, new NumVector3(1.5f, 0.5f, 0.0f), kind: EnEntityKind.Reserve);
    AddEntity(marker, new NumVector3(2.5f, 0.5f, 0.0f));

    // Act
    CollisionBoxesResult result = CollisionBoxes.Collect(_map);

    // Assert
    Assert.Empty(result.Boxes);
    Assert.Empty(result.Problems);
  }

  /// <summary>
  /// An entity that can't be read is reported, not drawn; the others are.
  /// </summary>
  /// <param name="breakage">How it is broken: 0 = type none, 1 = empty box, 2 = NaN position, 3 = empty collision box, 4 = NaN in one.</param>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  [InlineData(4)]
  public void Collect_BrokenEntity_Reported(int breakage)
  {
    // Arrange: A sound entity and one that is broken behind the editor's back.
    int sound = AddEntity(_editor.AddEntityType(new LilEntityTypeSpec { Key = "test.sound", Box = Body, Occupancy = EnOccupancy.Body }),
                          new NumVector3(2.5f, 2.5f, 0.0f));
    ushort type = AddType(Solid, Clear);
    int id = AddEntity(type, new NumVector3(0.5f, 0.5f, 0.0f));
    LilEntity entity = _map.Entities[id - 1];
    switch (breakage)
    {
      case 0:
        entity.Type = 0;
        break;
      case 1:
        _map.EntityTypes[type].Box = LilLocalBox.Zero;
        break;
      case 2:
        entity.Position = new NumVector3(float.NaN, 0.5f, 0.0f);
        break;
      case 3:
        _map.EntityTypes[type].MapCollisions[1] = new LilMapCollision(Clear.Min, Clear.Max with { Z = 0.0f });
        break;
      default:
        _map.EntityTypes[type].MapCollisions[1] = new LilMapCollision(Clear.Min, Clear.Max with { X = float.NaN });
        break;
    }

    // Act
    CollisionBoxesResult result = CollisionBoxes.Collect(_map);

    // Assert
    Assert.Equal(sound, Assert.Single(result.Boxes).EntityId);
    Assert.Contains($"entity {id}", Assert.Single(result.Problems));
  }

  /// <summary>
  /// The outline of a solid box stands off it at the sides and the top, and its lower lines are above the floor, so that all are seen;
  /// a flat one isn't turned inside out.
  /// </summary>
  /// <param name="height">Height of the box, meters.</param>
  [Theory]
  [InlineData(0.8f)]
  [InlineData(0.002f)]
  public void CollisionBox_Solid_LinesOffTheEntity(float height)
  {
    // Act
    LevelBox box = OverlayLayout.CollisionBox(NumVector3.Zero, NumQuaternion.Identity, new NumVector3(-0.2f, -0.3f, 0.0f),
                                              new NumVector3(0.2f, 0.3f, height), clear: false);

    // Assert: Stride's Y is up.
    Assert.True(box.Scale.X > 0.4f && box.Scale.Z > 0.6f, $"Sides are not outside: {box.Scale}.");
    Assert.True(box.Center.Y + box.Scale.Y / 2.0f > height, "The top is not outside.");
    Assert.True(box.Center.Y - box.Scale.Y / 2.0f > 0.0f, "The bottom is hidden by the floor.");
    Assert.True(box.Scale.Y > 0.0f, "The box is inside out.");
  }
}
