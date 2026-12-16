using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="ReservedBoxes"/> on maps built with the library's map editor.
/// </summary>
public sealed class ReservedBoxesTests
{
  /// <summary>Key of the test door clearance type.</summary>
  private const string DoorClearanceKey = "debug.ent.reserve.clearance.door";

  /// <summary>Key of the test wardrobe clearance type.</summary>
  private const string WardrobeClearanceKey = "debug.ent.reserve.clearance.wardrobe";

  /// <summary>Cells per side of the owned test floor (x and y from 0, z = 0).</summary>
  private const int FloorSize = 4;

  /// <summary>
  /// A map with one space whose floor cells are owned by an area, so entities may stand in them.
  /// </summary>
  private sealed class TestMap
  {
    /// <summary>Creates the map, its editor, one space and the owned floor.</summary>
    public TestMap()
    {
      Map = new LilMap();
      Editor = new LevelMapEditor(Map, 1L);
      SpaceId = Editor.AddSpace();
      int areaId = Editor.AddArea(new LilAreaSpec { SpaceId = SpaceId });
      for (int x = 0; x < FloorSize; x++)
      {
        for (int y = 0; y < FloorSize; y++)
        {
          Editor.SetOwner(SpaceId, new LilPoint(x, y, 0), areaId);
        }
      }
    }

    /// <summary>The map.</summary>
    public LilMap Map { get; }

    /// <summary>The library's map editor on <see cref="Map"/>.</summary>
    public LevelMapEditor Editor { get; }

    /// <summary>Id of the space.</summary>
    public int SpaceId { get; }

    /// <summary>Adds an entity type with a body box.</summary>
    /// <param name="key">Type key.</param>
    /// <param name="boxMin">Minimum corner of the local box.</param>
    /// <param name="boxMax">Maximum corner of the local box.</param>
    /// <returns>Type index.</returns>
    public ushort AddType(string key, NumVector3 boxMin, NumVector3 boxMax) => Editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = key,
      BoxMin = boxMin,
      BoxMax = boxMax,
      Occupancy = EnOccupancy.Body,
    });

    /// <summary>Adds a 1 × 1 × 1 m type centred on its pivot in X and Y, standing on it.</summary>
    /// <param name="key">Type key.</param>
    /// <returns>Type index.</returns>
    public ushort AddCellType(string key) => AddType(key, new NumVector3(-0.5f, -0.5f, 0.0f), new NumVector3(0.5f, 0.5f, 1.0f));

    /// <summary>Adds a free-standing entity.</summary>
    /// <param name="kind">Entity kind.</param>
    /// <param name="type">Type index.</param>
    /// <param name="position">Pivot position.</param>
    /// <param name="rotation">Rotation; identity when null.</param>
    /// <returns>Entity id.</returns>
    public int AddEntity(EnEntityKind kind, ushort type, NumVector3 position, NumQuaternion? rotation = null)
    {
      var anchor = new LilPoint((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z));
      return Editor.AddEntity(new LilEntitySpec
      {
        Kind = kind,
        Type = type,
        SpaceId = SpaceId,
        Position = position,
        Rotation = rotation ?? NumQuaternion.Identity,
        Anchor = anchor,
        Mount = EnMount.None,
      });
    }
  }

  /// <summary>Tolerance for float comparisons, metres.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Asserts two vectors are equal within <see cref="Tolerance"/>.</summary>
  /// <param name="expected">Expected vector.</param>
  /// <param name="actual">Actual vector.</param>
  private static void AssertNear(NumVector3 expected, NumVector3 actual) =>
    Assert.True(NumVector3.Distance(expected, actual) <= Tolerance, $"Expected {expected}, got {actual}.");

  /// <summary>
  /// An inset clearance (as the placeholder's, 0.15 m in from its cell) gives its own world box, not the whole cell
  /// (UNDERTAKING_03a C2: the box is what other entities' drawn boxes must keep out of).
  /// </summary>
  [Fact]
  public void Collect_InsetClearance_GivesItsWorldBox()
  {
    // Arrange: A 0.7 × 0.7 × 0.85 m clearance centred in cell (1, 1, 0).
    var test = new TestMap();
    ushort door = test.AddType(DoorClearanceKey, new NumVector3(-0.35f, -0.35f, 0.0f), new NumVector3(0.35f, 0.35f, 0.85f));
    int id = test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(1.5f, 1.5f, 0.0f));

    // Act: Collect.
    ReservedBoxesResult result = ReservedBoxes.Collect(test.Map);

    // Assert: One box at (1.15, 1.15, 0)..(1.85, 1.85, 0.85), with its id, key and cell; no problems.
    ReservedBox box = Assert.Single(result.Boxes);
    Assert.Equal((test.SpaceId, id, DoorClearanceKey, new LilPoint(1, 1, 0)), (box.SpaceId, box.EntityId, box.Key, box.FirstCell));
    AssertNear(new NumVector3(1.15f, 1.15f, 0.0f), box.Min);
    AssertNear(new NumVector3(1.85f, 1.85f, 0.85f), box.Max);
    Assert.Empty(result.Problems);
  }

  /// <summary>
  /// Two reservations over the same cell each give their own box, even of the same type.
  /// </summary>
  [Fact]
  public void Collect_ReservationsShareCell_OneBoxEach()
  {
    // Arrange: A wardrobe clearance and two door clearances in cell (1, 1, 0).
    var test = new TestMap();
    ushort door = test.AddCellType(DoorClearanceKey);
    ushort wardrobe = test.AddCellType(WardrobeClearanceKey);
    int first = test.AddEntity(EnEntityKind.Reserve, wardrobe, new NumVector3(1.5f, 1.5f, 0.0f));
    int second = test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(1.5f, 1.5f, 0.0f));
    int third = test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(1.5f, 1.5f, 0.0f));

    // Act: Collect.
    ReservedBoxesResult result = ReservedBoxes.Collect(test.Map);

    // Assert: Three boxes in id order, with their keys.
    Assert.Equal([first, second, third], result.Boxes.Select(box => box.EntityId));
    Assert.Equal([WardrobeClearanceKey, DoorClearanceKey, DoorClearanceKey], result.Boxes.Select(box => box.Key));
  }

  /// <summary>
  /// A reservation spanning several cells gives one box; its first cell is the footprint's minimum cell.
  /// </summary>
  [Fact]
  public void Collect_WideReservation_OneBoxFromItsMinimumCell()
  {
    // Arrange: A 2 m wide clearance along X over cells (1, 0, 0) and (2, 0, 0).
    var test = new TestMap();
    ushort wide = test.AddType(DoorClearanceKey, new NumVector3(-1.0f, -0.5f, 0.0f), new NumVector3(1.0f, 0.5f, 1.0f));
    test.AddEntity(EnEntityKind.Reserve, wide, new NumVector3(2.0f, 0.5f, 0.0f));

    // Act: Collect.
    ReservedBoxesResult result = ReservedBoxes.Collect(test.Map);

    // Assert: One box (1, 0, 0)..(3, 1, 1), filed under cell (1, 0, 0).
    ReservedBox box = Assert.Single(result.Boxes);
    Assert.Equal(new LilPoint(1, 0, 0), box.FirstCell);
    AssertNear(new NumVector3(1.0f, 0.0f, 0.0f), box.Min);
    AssertNear(new NumVector3(3.0f, 1.0f, 1.0f), box.Max);
  }

  /// <summary>
  /// A quarter-turned reservation's box follows its rotation.
  /// </summary>
  [Fact]
  public void Collect_RotatedReservation_BoxFollowsRotation()
  {
    // Arrange: A 2 × 1 × 1 m type turned 90° about Z: long along Y.
    var test = new TestMap();
    ushort wide = test.AddType(DoorClearanceKey, new NumVector3(-1.0f, -0.5f, 0.0f), new NumVector3(1.0f, 0.5f, 1.0f));
    test.AddEntity(EnEntityKind.Reserve, wide, new NumVector3(3.5f, 2.0f, 0.0f),
                   NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f));

    // Act: Collect.
    ReservedBoxesResult result = ReservedBoxes.Collect(test.Map);

    // Assert: (3, 1, 0)..(4, 3, 1), first cell (3, 1, 0).
    ReservedBox box = Assert.Single(result.Boxes);
    Assert.Equal(new LilPoint(3, 1, 0), box.FirstCell);
    AssertNear(new NumVector3(3.0f, 1.0f, 0.0f), box.Min);
    AssertNear(new NumVector3(4.0f, 3.0f, 1.0f), box.Max);
  }

  /// <summary>
  /// Only reservations count: other entity kinds are ignored.
  /// </summary>
  [Fact]
  public void Collect_PropEntity_Ignored()
  {
    // Arrange: A prop and a reservation in different cells.
    var test = new TestMap();
    ushort chair = test.AddCellType(DebugAssetCatalog.ChairKey);
    ushort door = test.AddCellType(DoorClearanceKey);
    test.AddEntity(EnEntityKind.Prop, chair, new NumVector3(0.5f, 0.5f, 0.0f));
    int id = test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(2.5f, 2.5f, 0.0f));

    // Act: Collect.
    ReservedBoxesResult result = ReservedBoxes.Collect(test.Map);

    // Assert: Only the reservation.
    ReservedBox box = Assert.Single(result.Boxes);
    Assert.Equal(id, box.EntityId);
  }

  /// <summary>
  /// Removed reservations are skipped.
  /// </summary>
  [Fact]
  public void Collect_RemovedReservation_Skipped()
  {
    // Arrange: One reservation, marked removed.
    var test = new TestMap();
    ushort door = test.AddCellType(DoorClearanceKey);
    int id = test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(0.5f, 0.5f, 0.0f));
    test.Map.Entities[id - 1].Removed = true;

    // Act: Collect.
    ReservedBoxesResult result = ReservedBoxes.Collect(test.Map);

    // Assert: Nothing, no problems.
    Assert.Empty(result.Boxes);
    Assert.Empty(result.Problems);
  }

  /// <summary>
  /// A reservation whose type cannot be read, or whose position is broken, is reported, not drawn.
  /// </summary>
  /// <param name="breakage">How it is broken: 0 = type none, 1 = type out of range, 2 = empty box, 3 = NaN position.</param>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  public void Collect_BrokenReservation_Reported(int breakage)
  {
    // Arrange: One reservation, then break it behind the editor's back.
    var test = new TestMap();
    ushort door = test.AddCellType(DoorClearanceKey);
    int id = test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(0.5f, 0.5f, 0.0f));
    LilEntity entity = test.Map.Entities[id - 1];
    switch (breakage)
    {
      case 0:
        entity.Type = 0;
        break;
      case 1:
        entity.Type = (ushort)test.Map.EntityTypes.Count;
        break;
      case 2:
        test.Map.EntityTypes[door].BoxMax = test.Map.EntityTypes[door].BoxMin;
        break;
      default:
        entity.Position = new NumVector3(float.NaN, 0.5f, 0.0f);
        break;
    }

    // Act: Collect.
    ReservedBoxesResult result = ReservedBoxes.Collect(test.Map);

    // Assert: No boxes, one problem naming the reservation.
    Assert.Empty(result.Boxes);
    string problem = Assert.Single(result.Problems);
    Assert.Contains($"reservation {id}", problem);
  }
}
