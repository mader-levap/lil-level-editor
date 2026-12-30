using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="OutsideDoors"/> and <see cref="OutsideCells"/>. Directions are Stride's: the map's +Y is -Z.
/// </summary>
public sealed class OutsideDoorsTests
{
  /// <summary>Finds the door of a map.</summary>
  private static OutsideDoor? Find(DoorMap map) => OutsideDoors.FindClosest(map.Map, new OutsideCells(map.Map));

  /// <summary>A map with one room of 4 × 4 × 3 cells at the origin.</summary>
  private static DoorMap OneRoom()
  {
    var map = new DoorMap();
    map.AddArea(new LilPoint(0, 0, 0), new LilPoint(4, 4, 3));
    return map;
  }

  /// <summary>
  /// In each of the four walls, the direction leads out of the room, whatever the opening's own front is.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X, 0, 1, -1, 0)]
  [InlineData(EnDimension.X, 4, 1, 1, 0)]
  [InlineData(EnDimension.Y, 1, 0, 0, 1)]
  [InlineData(EnDimension.Y, 1, 4, 0, -1)]
  public void FindClosest_EachWall_LeadsOutward(EnDimension axis, int x, int y, float outwardX, float outwardZ)
  {
    // Arrange
    DoorMap map = OneRoom();
    int id = map.AddOpening(axis, new LilPoint(x, y, 0));

    // Act
    OutsideDoor? door = Find(map);

    // Assert
    Assert.Equal(id, door?.OpeningId);
    Assert.Equal(new Vector3(outwardX, 0, outwardZ), door!.Target.Front);
  }

  /// <summary>
  /// An area outside by its tag counts like one without an owner; a similar tag doesn't.
  /// </summary>
  [Theory]
  [InlineData("s.outside", true)]
  [InlineData("s.outside.rest", true)]
  [InlineData("s.outsider", false)]
  [InlineData("f.room", false)]
  public void FindClosest_AreaBehind_CountsByItsTag(string tag, bool isFound)
  {
    // Arrange
    DoorMap map = OneRoom();
    map.AddArea(new LilPoint(4, 0, 0), new LilPoint(4, 4, 3), tag);
    map.AddOpening(EnDimension.X, new LilPoint(4, 1, 0));

    // Act + Assert
    Assert.Equal(isFound, Find(map) != null);
  }

  /// <summary>
  /// Only doors and archways that exist count.
  /// </summary>
  [Theory]
  [InlineData(EnOpeningKind.Doorway, false, true)]
  [InlineData(EnOpeningKind.Arch, false, true)]
  [InlineData(EnOpeningKind.Window, false, false)]
  [InlineData(EnOpeningKind.Hole, false, false)]
  [InlineData(EnOpeningKind.Doorway, true, false)]
  public void FindClosest_KindOfOpening(EnOpeningKind kind, bool isRemoved, bool isFound)
  {
    // Arrange
    DoorMap map = OneRoom();
    int id = map.AddOpening(EnDimension.X, new LilPoint(4, 1, 0), kind);
    map.Map.Openings[id - 1].Removed = isRemoved;

    // Act + Assert
    Assert.Equal(isFound, Find(map) != null);
  }

  /// <summary>
  /// The closest one to the origin is taken; among equal ones, the first.
  /// </summary>
  [Fact]
  public void FindClosest_SeveralDoors()
  {
    // Arrange: One far away, then two at the same distance.
    DoorMap map = OneRoom();
    map.AddOpening(EnDimension.X, new LilPoint(4, 3, 0));
    int near = map.AddOpening(EnDimension.X, new LilPoint(0, 1, 0));
    map.AddOpening(EnDimension.Y, new LilPoint(1, 0, 0));

    // Act + Assert
    Assert.Equal(near, Find(map)?.OpeningId);
  }

  /// <summary>
  /// A position is outside when no room and nothing solid is there, or when that part is hidden.
  /// </summary>
  [Theory]
  [InlineData(1.5f, 1.5f, null, false)]
  [InlineData(1.5f, 3.5f, null, true)]
  [InlineData(-0.5f, 1.5f, null, true)]
  [InlineData(900.0f, 1.5f, null, true)]
  [InlineData(1.5f, 1.5f, 1, true)]
  [InlineData(1.5f, 0.5f, 1, false)]
  [InlineData(6.5f, 0.5f, null, false)]
  public void Contains_Position(float x, float height, int? limit, bool expected)
  {
    // Arrange: The room, and a solid block beside it.
    DoorMap map = OneRoom();
    map.Editor.FillCells(1, new LilBox(new LilPoint(6, 0, 0), new LilPoint(2, 4, 1)), LilCell.Solid(0));

    // Act + Assert
    Assert.Equal(expected, new OutsideCells(map.Map).Contains(new Vector3(x, height, -1.5f), limit));
  }
}
