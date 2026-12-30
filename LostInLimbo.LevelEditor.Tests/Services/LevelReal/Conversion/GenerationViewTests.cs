using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="GenerationView"/> with made-up boxes, Stride coordinates.
/// </summary>
public sealed class GenerationViewTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-2f;

  /// <summary>Lens like that of the editor.</summary>
  private static readonly ViewLens Lens = new(MathUtil.PiOverFour, 16.0f / 9.0f, 0.1f);

  /// <summary>A room-sized level, and one far too large for the limit.</summary>
  private static readonly BoundingBox Small = new(new Vector3(0, 0, -6), new Vector3(8, 3, 0)), Large = new(new Vector3(0, 0, -90), new Vector3(90, 12, 0));

  /// <summary>A door in the wall toward +Z of both levels.</summary>
  private static readonly OutsideDoor Door = new(1, new ViewTarget(Box(new Vector3(3, 0, 0), new Vector3(4, 2, 0)), Vector3.UnitZ));

  /// <summary>Makes a straight box from its corners.</summary>
  private static LevelBox Box(Vector3 min, Vector3 max) => new((min + max) / 2.0f, Quaternion.Identity, max - min);

  /// <summary>Makes an obstacle from its corners.</summary>
  private static ViewObstacle Obstacle(Vector3 min, Vector3 max) => new(Box(min, max), GenerationView.OtherOwner);

  /// <summary>Chooses a view; everywhere is outside unless a test says otherwise.</summary>
  private static GenerationViewResult Choose(BoundingBox bounds, OutsideDoor? door = null, int? limit = null, Func<Vector3, bool>? isOutside = null,
                                             params ViewObstacle[] obstacles) =>
    GenerationView.Choose(new GenerationViewRequest(bounds, limit, door, Lens, () => obstacles, isOutside ?? (_ => true)));

  /// <summary>The view as it was before doors counted.</summary>
  private static CameraPlacement Usual(BoundingBox bounds) => CameraFraming.Frame(bounds, Lens.VerticalFieldOfView, Lens.AspectRatio);

  /// <summary>Direction a camera looks in.</summary>
  private static Vector3 ForwardOf(CameraPlacement placement) => Vector3.Transform(-Vector3.UnitZ, placement.Rotation);

  /// <summary>Visible share of the door.</summary>
  private static float ShareOf(CameraPlacement placement, params ViewObstacle[] obstacles)
  {
    (float yaw, float pitch) = CameraLookMath.AnglesOf(placement.Rotation);
    return ViewFinder.VisibleShare(Door.Target, obstacles, Lens, placement.Position, yaw, pitch);
  }

  /// <summary>
  /// The camera stands before the door, at an angle, and still sees the whole level.
  /// </summary>
  [Fact]
  public void Door_IsSeenAtAnAngle()
  {
    // Act
    GenerationViewResult view = Choose(Small, Door);

    // Assert
    Vector3 away = view.Placement.Position - Small.Center;
    Assert.True(view.IsFree);
    Assert.True(view.Placement.Position.Z > 0 && MathF.Abs(away.X) > 1.0f && away.Y > 0);
    Assert.Equal(1.0f, ShareOf(view.Placement), Tolerance);
    Assert.Equal(Vector3.Distance(Usual(Small).Position, Small.Center), away.Length(), Tolerance);
  }

  /// <summary>
  /// With something beside the door, the camera goes to the other side.
  /// </summary>
  [Fact]
  public void Door_HiddenFromOneSide_IsSeenFromTheOther()
  {
    // Arrange: A wall that sticks out, on the side the camera would be.
    float side = MathF.Sign(Choose(Small, Door).Placement.Position.X - Small.Center.X);
    ViewObstacle wall = side > 0 ? Obstacle(new Vector3(4.2f, 0, 0), new Vector3(4.4f, 3, 5)) : Obstacle(new Vector3(2.6f, 0, 0), new Vector3(2.8f, 3, 5));

    // Act
    CameraPlacement placement = Choose(Small, Door, obstacles: wall).Placement;

    // Assert
    Assert.Equal(-side, MathF.Sign(placement.Position.X - Small.Center.X));
    Assert.True(ShareOf(placement, wall) >= 0.5f);
  }

  /// <summary>
  /// Without a door, or with one that can't be seen from anywhere, the view is the usual one.
  /// </summary>
  [Fact]
  public void NoVisibleDoor_GivesUsualView()
  {
    // Arrange: A box around the space before the door.
    ViewObstacle[] around = [Obstacle(new Vector3(2, -1, 0.1f), new Vector3(5, 3, 1))];

    // Act + Assert
    Assert.Equal(Usual(Small), Choose(Small).Placement);
    Assert.Equal(Usual(Small), Choose(Small, Door, obstacles: around).Placement);
  }

  /// <summary>
  /// With the top hidden, the camera looks down steeply, and only at what is left.
  /// </summary>
  [Fact]
  public void HeightLimit_LooksFromAbove()
  {
    // Arrange: A tower.
    var tower = new BoundingBox(new Vector3(0, 0, -6), new Vector3(8, 30, 0));

    // Act
    CameraPlacement placement = Choose(tower, Door, limit: 3).Placement;

    // Assert
    Assert.True(ForwardOf(placement).Y < -0.9f);
    Vector3 toCenter = Vector3.Normalize(Small.Center - placement.Position);
    Assert.True(Vector3.Distance(toCenter, ForwardOf(placement)) < Tolerance);
    Assert.Equal(Vector3.Distance(Usual(Small).Position, Small.Center), Vector3.Distance(placement.Position, Small.Center), Tolerance);
  }

  /// <summary>
  /// What starts below the limit is shown whole, so the picture has room for a door that stands out above it.
  /// </summary>
  [Fact]
  public void HeightLimit_TallPiece_FitsThePicture()
  {
    // Arrange: A pillar at the edge, higher than the limit.
    ViewObstacle pillar = Obstacle(new Vector3(7.5f, 0, -6), new Vector3(8, 3, -5.5f));

    // Act
    CameraPlacement placement = Choose(Small, limit: 1, obstacles: pillar).Placement;

    // Assert
    Assert.Equal(Choose(Small, limit: 3).Placement, placement);
    Assert.NotEqual(Choose(Small, limit: 1).Placement, placement);
  }

  /// <summary>
  /// A large level never sends the camera farther than the limit. With a door, it looks at that.
  /// </summary>
  [Theory]
  [InlineData(false, null)]
  [InlineData(true, null)]
  [InlineData(false, 3)]
  public void LargeLevel_StaysNearTheOrigin(bool hasDoor, int? limit)
  {
    // Act
    GenerationViewResult view = Choose(Large, hasDoor ? Door : null, limit);

    // Assert
    Assert.True(view.IsFree);
    Assert.InRange(view.Placement.Position.Length(), 0.0f, GenerationView.MaximumDistance + Tolerance);
    if (hasDoor) Assert.Equal(1.0f, ShareOf(view.Placement), Tolerance);
  }

  /// <summary>
  /// A place in a wall, or too close to one, is avoided.
  /// </summary>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void LargeLevel_PlaceInGeometry_IsAvoided(bool hasDoor)
  {
    // Arrange: A block where the camera would be, just beside it.
    OutsideDoor? door = hasDoor ? Door : null;
    Vector3 first = Choose(Large, door).Placement.Position;
    ViewObstacle block = Obstacle(first + new Vector3(0.05f, -1, -1), first + new Vector3(2, 1, 1));

    // Act
    GenerationViewResult view = Choose(Large, door, obstacles: block);

    // Assert
    Assert.True(view.IsFree);
    Assert.True(new SightBox(block.Box).DistanceTo(view.Placement.Position) >= ViewFinder.ClearanceOf(Lens));
  }

  /// <summary>
  /// A place in a closed room is avoided, though nothing solid is there; from above too.
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData(12)]
  public void LargeLevel_PlaceInRoom_IsAvoided(int? limit)
  {
    // Arrange: A room around the place that would be taken.
    Vector3 first = Choose(Large, limit: limit).Placement.Position;
    Func<Vector3, bool> isOutside = position => Vector3.Distance(position, first) > 4.0f;

    // Act
    GenerationViewResult view = Choose(Large, limit: limit, isOutside: isOutside);

    // Assert
    Assert.True(view.IsFree);
    Assert.True(isOutside(view.Placement.Position));
    Assert.InRange(view.Placement.Position.Length(), 0.0f, GenerationView.MaximumDistance + Tolerance);
  }

  /// <summary>
  /// When no place is free, the first choice is kept and said not to be free.
  /// </summary>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void LargeLevel_NothingFree_KeepsFirstChoice(bool hasDoor)
  {
    // Arrange
    OutsideDoor? door = hasDoor ? Door : null;

    // Act
    GenerationViewResult view = Choose(Large, door, isOutside: _ => false);

    // Assert
    Assert.False(view.IsFree);
    Assert.Equal(Choose(Large, door).Placement, view.Placement);
  }

  /// <summary>
  /// A level far from the origin is looked at from the edge of the allowed sphere.
  /// </summary>
  [Fact]
  public void FarLevel_IsLookedAtFromTheLimit()
  {
    // Arrange
    var far = new BoundingBox(new Vector3(300, 0, 200), new Vector3(310, 3, 210));

    // Act
    CameraPlacement placement = Choose(far).Placement;

    // Assert
    Assert.Equal(GenerationView.MaximumDistance, placement.Position.Length(), Tolerance);
    Assert.True(Vector3.Distance(Vector3.Normalize(far.Center - placement.Position), ForwardOf(placement)) < Tolerance);
  }
}
