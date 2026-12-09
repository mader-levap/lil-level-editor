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
/// Headless tests for <see cref="ReservedCells"/> on maps built with the library's map editor.
/// </summary>
public sealed class ReservedCellsTests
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

  /// <summary>
  /// Two reservations covering the same cell give that cell once, carrying both keys.
  /// </summary>
  [Fact]
  public void Collect_TwoReservationsShareCell_OneEntryWithBothKeys()
  {
    // Arrange: A door clearance and a wardrobe clearance in cell (1, 1, 0).
    var test = new TestMap();
    ushort door = test.AddCellType(DoorClearanceKey);
    ushort wardrobe = test.AddCellType(WardrobeClearanceKey);
    test.AddEntity(EnEntityKind.Reserve, wardrobe, new NumVector3(1.5f, 1.5f, 0.0f));
    test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(1.5f, 1.5f, 0.0f));

    // Act: Collect.
    ReservedCellsResult result = ReservedCells.Collect(test.Map);

    // Assert: One cell, both keys sorted, no problems.
    ReservedCell cell = Assert.Single(result.Cells);
    Assert.Equal(test.SpaceId, cell.SpaceId);
    Assert.Equal(new LilPoint(1, 1, 0), cell.Cell);
    Assert.Equal([DoorClearanceKey, WardrobeClearanceKey], cell.Keys);
    Assert.Empty(result.Problems);
  }

  /// <summary>
  /// Two reservations of the same type in one cell give one entry with the key once.
  /// </summary>
  [Fact]
  public void Collect_SameKeyTwiceInCell_KeyListedOnce()
  {
    // Arrange: Two door clearances in cell (0, 0, 0).
    var test = new TestMap();
    ushort door = test.AddCellType(DoorClearanceKey);
    test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(0.5f, 0.5f, 0.0f));
    test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(0.5f, 0.5f, 0.0f));

    // Act: Collect.
    ReservedCellsResult result = ReservedCells.Collect(test.Map);

    // Assert: One cell with one key.
    ReservedCell cell = Assert.Single(result.Cells);
    Assert.Equal([DoorClearanceKey], cell.Keys);
  }

  /// <summary>
  /// Reservations overlapping in part give every covered cell once.
  /// </summary>
  [Fact]
  public void Collect_PartialOverlap_EachCellOnce()
  {
    // Arrange: Two 2 m wide clearances along X, overlapping in cell (1, 0, 0).
    var test = new TestMap();
    ushort wide = test.AddType(DoorClearanceKey, new NumVector3(-1.0f, -0.5f, 0.0f), new NumVector3(1.0f, 0.5f, 1.0f));
    test.AddEntity(EnEntityKind.Reserve, wide, new NumVector3(1.0f, 0.5f, 0.0f));
    test.AddEntity(EnEntityKind.Reserve, wide, new NumVector3(2.0f, 0.5f, 0.0f));

    // Act: Collect.
    ReservedCellsResult result = ReservedCells.Collect(test.Map);

    // Assert: Cells 0, 1 and 2 along X, each once.
    Assert.Equal([new LilPoint(0, 0, 0), new LilPoint(1, 0, 0), new LilPoint(2, 0, 0)], result.Cells.Select(cell => cell.Cell));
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
    test.AddEntity(EnEntityKind.Reserve, door, new NumVector3(2.5f, 2.5f, 0.0f));

    // Act: Collect.
    ReservedCellsResult result = ReservedCells.Collect(test.Map);

    // Assert: Only the reservation's cell.
    ReservedCell cell = Assert.Single(result.Cells);
    Assert.Equal(new LilPoint(2, 2, 0), cell.Cell);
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
    ReservedCellsResult result = ReservedCells.Collect(test.Map);

    // Assert: Nothing, no problems.
    Assert.Empty(result.Cells);
    Assert.Empty(result.Problems);
  }

  /// <summary>
  /// A reservation 2 m long along its local X covers two cells along X, and along Y after a quarter turn.
  /// </summary>
  [Fact]
  public void Collect_RotatedReservation_CellsFollowRotation()
  {
    // Arrange: The same 2 × 1 × 1 m type, once unrotated, once turned 90° about Z (in another place).
    var test = new TestMap();
    ushort wide = test.AddType(DoorClearanceKey, new NumVector3(-1.0f, -0.5f, 0.0f), new NumVector3(1.0f, 0.5f, 1.0f));
    test.AddEntity(EnEntityKind.Reserve, wide, new NumVector3(1.0f, 0.5f, 0.0f));
    test.AddEntity(EnEntityKind.Reserve, wide, new NumVector3(3.5f, 2.0f, 0.0f),
                   NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f));

    // Act: Collect.
    ReservedCellsResult result = ReservedCells.Collect(test.Map);

    // Assert: (0, 0) and (1, 0) for the first; (3, 1) and (3, 2) for the turned one; sorted by X, then Y.
    Assert.Equal(
      [new LilPoint(0, 0, 0), new LilPoint(1, 0, 0), new LilPoint(3, 1, 0), new LilPoint(3, 2, 0)],
      result.Cells.Select(cell => cell.Cell));
  }

  /// <summary>
  /// A reservation whose type cannot be read is reported, not drawn.
  /// </summary>
  /// <param name="breakage">How the type is broken: 0 = type none, 1 = type out of range, 2 = empty box.</param>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(2)]
  public void Collect_BrokenType_Reported(int breakage)
  {
    // Arrange: One reservation, then break its type behind the editor's back.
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
      default:
        test.Map.EntityTypes[door].BoxMax = test.Map.EntityTypes[door].BoxMin;
        break;
    }

    // Act: Collect.
    ReservedCellsResult result = ReservedCells.Collect(test.Map);

    // Assert: No cells, one problem naming the reservation.
    Assert.Empty(result.Cells);
    string problem = Assert.Single(result.Problems);
    Assert.Contains($"reservation {id}", problem);
  }

  /// <summary>
  /// The result does not depend on the order the reservations were added in.
  /// </summary>
  [Fact]
  public void Collect_OrderOfEntities_DoesNotChangeResult()
  {
    // Arrange: The same three reservations, added in two orders.
    var positions = new[] { new NumVector3(2.5f, 0.5f, 0.0f), new NumVector3(0.5f, 1.5f, 0.0f), new NumVector3(0.5f, 0.5f, 0.0f) };
    var forward = new TestMap();
    var backward = new TestMap();
    ushort forwardType = forward.AddCellType(DoorClearanceKey);
    ushort backwardType = backward.AddCellType(DoorClearanceKey);
    foreach (NumVector3 position in positions) forward.AddEntity(EnEntityKind.Reserve, forwardType, position);
    foreach (NumVector3 position in positions.Reverse()) backward.AddEntity(EnEntityKind.Reserve, backwardType, position);

    // Act: Collect both.
    ReservedCellsResult first = ReservedCells.Collect(forward.Map);
    ReservedCellsResult second = ReservedCells.Collect(backward.Map);

    // Assert: Same cells in the same order: by X, then Y, then Z.
    LilPoint[] expected = [new LilPoint(0, 0, 0), new LilPoint(0, 1, 0), new LilPoint(2, 0, 0)];
    Assert.Equal(expected, first.Cells.Select(cell => cell.Cell));
    Assert.Equal(expected, second.Cells.Select(cell => cell.Cell));
  }
}
