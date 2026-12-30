using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="ViewFinder"/> with a few boxes. The target is a cabinet of 1 m on the floor whose front looks toward
/// +Z (Stride), unless a test says otherwise.
/// </summary>
public sealed class ViewFinderTests
{
  /// <summary>Owners of the obstacles.</summary>
  private const int Wall = 1, Table = 2, Room = 3;

  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-3f;

  /// <summary>Lens like that of the editor.</summary>
  private static readonly ViewLens Lens = new(MathUtil.PiOverFour, 16.0f / 9.0f, 0.1f);

  /// <summary>The cabinet.</summary>
  private static readonly ViewTarget Cabinet = new(Box(new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 1, 0.5f)), Vector3.UnitZ);

  /// <summary>Makes a straight box from its corners.</summary>
  private static LevelBox Box(Vector3 min, Vector3 max) => new((min + max) / 2.0f, Quaternion.Identity, max - min);

  /// <summary>Makes the floor, ceiling and four walls of a room, 10 cm thick, around its inside.</summary>
  private static ViewObstacle[] RoomAround(Vector3 min, Vector3 max)
  {
    const float thickness = 0.1f;
    Vector3 low = min - new Vector3(thickness), high = max + new Vector3(thickness);
    return
    [
      new ViewObstacle(Box(low, new Vector3(min.X, high.Y, high.Z)), Room), new ViewObstacle(Box(new Vector3(max.X, low.Y, low.Z), high), Room),
      new ViewObstacle(Box(low, new Vector3(high.X, min.Y, high.Z)), Room), new ViewObstacle(Box(new Vector3(low.X, max.Y, low.Z), high), Room),
      new ViewObstacle(Box(low, new Vector3(high.X, high.Y, min.Z)), Room), new ViewObstacle(Box(new Vector3(low.X, low.Y, max.Z), high), Room),
    ];
  }

  /// <summary>Direction a view looks in.</summary>
  private static Vector3 ForwardOf(ObjectView view) => Vector3.Transform(-Vector3.UnitZ, CameraLookMath.RotationOf(view.Yaw, view.Pitch));

  /// <summary>
  /// With nothing around it, the front is best, and all of it is seen, looking at its middle.
  /// </summary>
  [Fact]
  public void Find_FreeTarget_FrontIsBest()
  {
    // Act
    ViewSearch found = ViewFinder.Find(Cabinet, [], Lens, 3);

    // Assert: The front, whole and without anything in the way.
    ObjectView best = found.Views[0];
    Assert.Equal(EnViewSide.Front, best.Side);
    Assert.Equal(1.0f, best.Visible, Tolerance);
    Assert.Empty(best.HiddenBy);
    Assert.Empty(found.HiddenBy);
    Assert.InRange(best.PictureHeight, 0.4f, 1.0f);

    // Assert: The camera stands before it and looks at its middle.
    Assert.True(best.Position.Z > 0.5f);
    Vector3 toMiddle = Cabinet.Box.Center - best.Position;
    toMiddle.Normalize();
    Assert.True(Vector3.Distance(toMiddle, ForwardOf(best)) < Tolerance);
  }

  /// <summary>
  /// The sides are named after the target's own front: its right is where a camera at its front sees the left.
  /// </summary>
  [Fact]
  public void Find_AllDirections_SidesAreNamed()
  {
    // Act: As many views as fit, 45° apart.
    IReadOnlyList<ObjectView> views = ViewFinder.Find(Cabinet, [], Lens, 8).Views;

    // Assert: Facing +Z with Y up, the right hand is at -X.
    Assert.Equal(8, views.Count);
    foreach (ObjectView view in views)
    {
      Vector3 place = view.Position - Cabinet.Box.Center;
      bool isAlongFront = MathF.Abs(place.Z) >= MathF.Abs(place.X) - Tolerance;
      EnViewSide expected = isAlongFront ? place.Z > 0 ? EnViewSide.Front : EnViewSide.Back : place.X < 0 ? EnViewSide.Right : EnViewSide.Left;
      Assert.Equal(expected, view.Side);
    }
    Assert.Contains(views, view => view.Side == EnViewSide.Left);
    Assert.Contains(views, view => view.Side == EnViewSide.Right);
  }

  /// <summary>
  /// Views are at least 45° apart, and never more than asked for.
  /// </summary>
  [Theory]
  [InlineData(1)]
  [InlineData(3)]
  [InlineData(8)]
  public void Find_SeveralViews_AreFromDifferentDirections(int limit)
  {
    // Act
    IReadOnlyList<ObjectView> views = ViewFinder.Find(Cabinet, [], Lens, limit).Views;

    // Assert
    Assert.Equal(limit, views.Count);
    for (int one = 0; one < views.Count; one++)
    {
      for (int other = 0; other < one; other++)
      {
        float difference = MathF.Abs(MathF.IEEERemainder(views[one].Yaw - views[other].Yaw, MathUtil.TwoPi));
        Assert.True(difference > MathUtil.PiOverFour - 0.01f, $"{one} and {other}: {difference}");
      }
    }
  }

  /// <summary>
  /// A wall close to the back leaves no view from behind it.
  /// </summary>
  [Fact]
  public void Find_WallBehind_NoViewThroughIt()
  {
    // Arrange: Far to all sides; there is no floor.
    var wall = new ViewObstacle(Box(new Vector3(-20, -20, -0.7f), new Vector3(20, 20, -0.5f)), Wall);

    // Act
    IReadOnlyList<ObjectView> views = ViewFinder.Find(Cabinet, [wall], Lens, 8).Views;

    // Assert
    Assert.NotEmpty(views);
    Assert.All(views, view => Assert.True(view.Position.Z > -0.5f, $"{view.Position}"));
    Assert.Equal(1.0f, views[0].Visible, Tolerance);
  }

  /// <summary>
  /// A wall right before the front leads to another side.
  /// </summary>
  [Fact]
  public void Find_FrontBlocked_AnotherSideIsBest()
  {
    // Arrange: A wide wall at arm's length.
    var wall = new ViewObstacle(Box(new Vector3(-20, -1, 0.7f), new Vector3(20, 20, 0.9f)), Wall);

    // Act
    ObjectView best = ViewFinder.Find(Cabinet, [wall], Lens, 1).Views[0];

    // Assert
    Assert.NotEqual(EnViewSide.Front, best.Side);
    Assert.True(best.Position.Z < 0.7f);
    Assert.True(best.Visible > 0.9f, $"{best}");
  }

  /// <summary>
  /// A view that something covers in part tells what, and how much.
  /// </summary>
  [Fact]
  public void Find_PartlyHidden_TellsByWhat()
  {
    // Arrange: A corridor leaves only the front; a low table covers the lower part there.
    ViewObstacle[] obstacles =
    [
      .. RoomAround(new Vector3(-0.52f, 0, -0.52f), new Vector3(0.52f, 1.02f, 20)),
      new ViewObstacle(Box(new Vector3(-0.52f, 0, 0.6f), new Vector3(0.52f, 0.5f, 0.8f)), Table),
    ];

    // Act
    ObjectView best = ViewFinder.Find(Cabinet, obstacles, Lens, 1).Views[0];

    // Assert: The table covers roughly half, and both shares fit together.
    ViewHiding table = Assert.Single(best.HiddenBy, part => part.Owner == Table);
    Assert.InRange(table.Share, 0.2f, 0.8f);
    Assert.True(best.Visible + best.HiddenBy.Sum(part => part.Share) < 1.0f + Tolerance);
    Assert.InRange(best.Visible, 0.2f, 0.8f);
  }

  /// <summary>
  /// In a room that is too small for the usual distance the camera comes closer and stays inside.
  /// </summary>
  [Fact]
  public void Find_NarrowRoom_CameraComesCloser()
  {
    // Arrange
    Vector3 min = new(-1.5f, 0, -0.52f), max = new(1.5f, 2.5f, 2.2f);

    // Act
    ObjectView free = ViewFinder.Find(Cabinet, [], Lens, 1).Views[0];
    ObjectView best = ViewFinder.Find(Cabinet, RoomAround(min, max), Lens, 1).Views[0];

    // Assert
    Assert.True(Vector3.Distance(best.Position, Cabinet.Box.Center) <= Vector3.Distance(free.Position, Cabinet.Box.Center) + Tolerance);
    Assert.True(best.Position.X > min.X && best.Position.X < max.X && best.Position.Y > min.Y && best.Position.Y < max.Y
                && best.Position.Z > min.Z && best.Position.Z < max.Z, $"{best.Position}");
    Assert.True(best.Visible > 0.8f, $"{best}");
  }

  /// <summary>
  /// A lamp close under the ceiling is seen from below; the ceiling it touches doesn't hide it.
  /// </summary>
  [Fact]
  public void Find_LampUnderCeiling_IsSeenFromBelow()
  {
    // Arrange: Flat, at the top of a room of 2.6 m.
    var lamp = new ViewTarget(Box(new Vector3(-0.2f, 2.45f, -0.2f), new Vector3(0.2f, 2.6f, 0.2f)), Vector3.UnitZ);

    // Act
    ObjectView best = ViewFinder.Find(lamp, RoomAround(new Vector3(-3, 0, -3), new Vector3(3, 2.6f, 3)), Lens, 1).Views[0];

    // Assert
    Assert.True(best.Pitch > 0.0f && best.Position.Y < 2.45f, $"{best}");
    Assert.Equal(1.0f, best.Visible, Tolerance);
  }

  /// <summary>
  /// A target shut in completely has no view, and the answer tells what is in the way.
  /// </summary>
  [Fact]
  public void Find_ShutIn_NoViewButWhatHidesIt()
  {
    // Act
    ViewSearch found = ViewFinder.Find(Cabinet, RoomAround(new Vector3(-0.51f, -0.01f, -0.51f), new Vector3(0.51f, 1.01f, 0.51f)), Lens, 3);

    // Assert
    Assert.Empty(found.Views);
    ViewHiding room = Assert.Single(found.HiddenBy);
    Assert.Equal(Room, room.Owner);
    Assert.InRange(room.Share, 0.8f, 1.0f + Tolerance); // the rest lies outside the picture
  }

  /// <summary>
  /// A camera is never placed inside something or so close that it would be cut open.
  /// </summary>
  [Fact]
  public void Find_CrowdedPlace_CameraKeepsClear()
  {
    // Arrange: Pillars all around, some of them where cameras would stand.
    ViewObstacle[] pillars = Enumerable.Range(0, 40).Select(index =>
    {
      float angle = index * MathUtil.TwoPi / 40, distance = 1.5f + index % 4 * 0.5f;
      var middle = new Vector3(MathF.Sin(angle) * distance, 1.0f, MathF.Cos(angle) * distance);
      return new ViewObstacle(new LevelBox(middle, Quaternion.RotationY(angle), new Vector3(0.2f, 2, 0.2f)), Table);
    }).ToArray();

    // Act
    IReadOnlyList<ObjectView> views = ViewFinder.Find(Cabinet, pillars, Lens, 8).Views;

    // Assert
    Assert.NotEmpty(views);
    Assert.All(views, view => Assert.All(pillars, pillar => Assert.True(new SightBox(pillar.Box).DistanceTo(view.Position) >= Lens.NearPlane)));
  }

  /// <summary>
  /// Something flat, such as a door in the middle of its wall, is seen from both sides, also when the wall is around it. It has no
  /// other side.
  /// </summary>
  [Fact]
  public void Find_FlatTarget_SeenFromFrontAndBack()
  {
    // Arrange: An opening of 1 x 2 m in a wall of 20 cm.
    var door = new ViewTarget(Box(new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 2, 0)), Vector3.UnitZ);
    ViewObstacle[] wall =
    [
      new(Box(new Vector3(-9, 0, -0.1f), new Vector3(-0.5f, 3, 0.1f)), Wall), new(Box(new Vector3(0.5f, 0, -0.1f), new Vector3(9, 3, 0.1f)), Wall),
      new(Box(new Vector3(-0.5f, 2, -0.1f), new Vector3(0.5f, 3, 0.1f)), Wall),
    ];

    // Act
    IReadOnlyList<ObjectView> views = ViewFinder.Find(door, wall, Lens, 8).Views;

    // Assert
    Assert.Equal(EnViewSide.Front, views[0].Side);
    Assert.Equal(1.0f, views[0].Visible, Tolerance);
    Assert.Contains(views, view => view.Side == EnViewSide.Back && view.Visible > 0.99f);
  }

  /// <summary>
  /// A target without a front has no named sides, but is found as well.
  /// </summary>
  [Fact]
  public void Find_NoFront_NoSide()
  {
    // Act
    IReadOnlyList<ObjectView> views = ViewFinder.Find(Cabinet with { Front = null }, [], Lens, 8).Views;

    // Assert
    Assert.Equal(8, views.Count);
    Assert.All(views, view => Assert.Null(view.Side));
  }

  /// <summary>
  /// A small thing is looked at from close by, so that it isn't lost in the picture; the camera stays off it.
  /// </summary>
  [Fact]
  public void Find_SmallTarget_CameraIsClose()
  {
    // Arrange: A book.
    var book = new ViewTarget(Box(new Vector3(0, 1, 0), new Vector3(0.04f, 1.25f, 0.18f)), Vector3.UnitZ);

    // Act
    ObjectView best = ViewFinder.Find(book, [], Lens, 1).Views[0];

    // Assert
    Assert.InRange(Vector3.Distance(best.Position, book.Box.Center), 0.2f, 1.0f);
    Assert.True(best.PictureHeight > 0.3f, $"{best}");
  }

  /// <summary>
  /// The same question gets the same answer.
  /// </summary>
  [Fact]
  public void Find_Twice_SameAnswer()
  {
    // Arrange
    ViewObstacle[] room = RoomAround(new Vector3(-2, 0, -1), new Vector3(1, 2.5f, 3));

    // Act
    ViewSearch one = ViewFinder.Find(Cabinet, room, Lens, 8), other = ViewFinder.Find(Cabinet, room, Lens, 8);

    // Assert
    Assert.Equal(one.Views.Select(view => (view.Position, view.Yaw, view.Pitch, view.Visible)),
                 other.Views.Select(view => (view.Position, view.Yaw, view.Pitch, view.Visible)));
  }

  /// <summary>
  /// Numbers that make no sense are refused.
  /// </summary>
  [Fact]
  public void Find_BadNumbers_Throws()
  {
    // Act + Assert
    Assert.Throws<ArgumentOutOfRangeException>(() => ViewFinder.Find(Cabinet, [], Lens, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => ViewFinder.Find(Cabinet, [], Lens with { AspectRatio = float.NaN }, 1));
    Assert.Throws<ArgumentOutOfRangeException>(() => ViewFinder.Find(Cabinet, [], Lens with { VerticalFieldOfView = 0 }, 1));
  }

  /// <summary>
  /// From one given place, all of the target is seen, a part, or nothing: behind a wall or with the camera turned away.
  /// </summary>
  [Fact]
  public void VisibleShare_OfOnePlace()
  {
    // Arrange: The camera looks along -Z.
    var position = new Vector3(0, 0.5f, 4);
    var half = new ViewObstacle(Box(new Vector3(-3, -1, 1), new Vector3(0, 3, 1.1f)), Wall);
    var whole = new ViewObstacle(Box(new Vector3(-3, -1, 1), new Vector3(3, 3, 1.1f)), Wall);

    // Act + Assert
    Assert.Equal(1.0f, ViewFinder.VisibleShare(Cabinet, [], Lens, position, 0.0f, 0.0f), Tolerance);
    Assert.Equal(0.5f, ViewFinder.VisibleShare(Cabinet, [half], Lens, position, 0.0f, 0.0f), Tolerance);
    Assert.Equal(0.0f, ViewFinder.VisibleShare(Cabinet, [whole], Lens, position, 0.0f, 0.0f), Tolerance);
    Assert.Equal(0.0f, ViewFinder.VisibleShare(Cabinet, [], Lens, position, MathUtil.Pi, 0.0f), Tolerance);
  }
}
