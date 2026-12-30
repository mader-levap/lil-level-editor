using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="CameraFraming"/>.
/// </summary>
public sealed class CameraFramingTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-3f;

  /// <summary>Vertical field of view used by the tests (45°).</summary>
  private static readonly float FieldOfView = MathUtil.PiOverFour;

  /// <summary>A room-sized box.</summary>
  private static readonly BoundingBox Room = new(new Vector3(0, 0, -6), new Vector3(8, 3, 0));

  /// <summary>
  /// Forward direction of a camera rotation (local −Z).
  /// </summary>
  /// <param name="rotation">Rotation.</param>
  /// <returns>Forward unit vector.</returns>
  private static Vector3 Forward(Quaternion rotation) => Vector3.Transform(-Vector3.UnitZ, rotation);

  /// <summary>
  /// The camera looks straight at the box center, from above.
  /// </summary>
  [Fact]
  public void Frame_LooksAtCentreFromAbove()
  {
    // Act
    CameraPlacement placement = CameraFraming.Frame(Room, FieldOfView, 16.0f / 9.0f);

    // Assert: Direction to the center equals forward; camera is above the center.
    Vector3 toCenter = Room.Center - placement.Position;
    Assert.True(Vector3.Distance(Vector3.Normalize(toCenter), Forward(placement.Rotation)) < Tolerance);
    Assert.True(placement.Position.Y > Room.Center.Y);
  }

  /// <summary>
  /// The bounding sphere fits the narrower half angle, for wide and tall windows.
  /// </summary>
  [Theory]
  [InlineData(16.0f / 9.0f)]
  [InlineData(9.0f / 16.0f)]
  public void Frame_BoundingSphereFits(float aspectRatio)
  {
    // Act
    CameraPlacement placement = CameraFraming.Frame(Room, FieldOfView, aspectRatio);

    // Assert: Angle subtended by the sphere is within the narrower half field of view.
    float distance = Vector3.Distance(placement.Position, Room.Center);
    float halfVertical = FieldOfView / 2.0f;
    float halfAngle = MathF.Min(halfVertical, MathF.Atan(MathF.Tan(halfVertical) * aspectRatio));
    float sphereAngle = MathF.Asin(Room.Extent.Length() / distance);
    Assert.True(sphereAngle < halfAngle, $"Sphere angle {sphereAngle} exceeds {halfAngle}.");
  }

  /// <summary>
  /// A bigger box puts the camera further away.
  /// </summary>
  [Fact]
  public void Frame_BiggerBox_FurtherAway()
  {
    // Arrange
    var bigger = new BoundingBox(Room.Minimum * 2.0f, Room.Maximum * 2.0f);

    // Act
    float near = Vector3.Distance(CameraFraming.Frame(Room, FieldOfView, 1.5f).Position, Room.Center);
    float far = Vector3.Distance(CameraFraming.Frame(bigger, FieldOfView, 1.5f).Position, bigger.Center);

    // Assert: Distance grows.
    Assert.True(far > near);
  }

  /// <summary>
  /// An invalid field of view is rejected.
  /// </summary>
  [Fact]
  public void Frame_InvalidFieldOfView_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => CameraFraming.Frame(Room, 0.0f, 1.0f));
  }

  /// <summary>
  /// Zoom-out check: only a placement strictly farther from the target than the camera counts.
  /// </summary>
  [Fact]
  public void IsFarther_ComparesDistancesToTarget()
  {
    // Arrange: A target at the origin and placements at 10 m and 20 m.
    Vector3 target = Vector3.Zero;
    var near = new CameraPlacement(new Vector3(0, 0, 10), Quaternion.Identity, 100.0f);
    var far = new CameraPlacement(new Vector3(0, 20, 0), Quaternion.Identity, 100.0f);
    var camera = new Vector3(15, 0, 0);

    // Act + Assert: Farther moves, closer and equal do not.
    Assert.True(CameraFraming.IsFarther(camera, far, target));
    Assert.False(CameraFraming.IsFarther(camera, near, target));
    Assert.False(CameraFraming.IsFarther(new Vector3(0, 0, 10), near, target));
  }

  /// <summary>
  /// The required far plane reaches the far side of the box's bounding sphere, so nothing of the framed level is
  /// clipped.
  /// </summary>
  [Fact]
  public void Frame_RequiredFarPlane_ReachesFarSide()
  {
    // Arrange: A level so large that Stride's default far plane (1000 m) would clip it.
    var level = new BoundingBox(new Vector3(-400, 0, -300), new Vector3(400, 10, 300));
    float radius = level.Extent.Length();

    // Act
    CameraPlacement placement = CameraFraming.Frame(level, FieldOfView, 16.0f / 9.0f);

    // Assert: Distance to the center plus the radius, beyond the default.
    float distance = Vector3.Distance(placement.Position, level.Center);
    Assert.Equal(distance + radius, placement.RequiredFarPlane, 0.01f);
    Assert.True(placement.RequiredFarPlane > 1000.0f);
  }

  /// <summary>
  /// Non-finite bounds are rejected instead of giving a NaN camera.
  /// </summary>
  /// <param name="value">Bad coordinate.</param>
  [Theory]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void Frame_NonFiniteBounds_Throws(float value)
  {
    // Arrange
    var bounds = new BoundingBox(Vector3.Zero, new Vector3(1, value, 1));

    // Act + Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => CameraFraming.Frame(bounds, FieldOfView, 1.5f));
  }

  /// <summary>
  /// Another direction still shows the center, from the same distance; one that is not given is the usual one.
  /// </summary>
  [Fact]
  public void Frame_OtherDirection_SameDistance()
  {
    // Act
    CameraPlacement usual = CameraFraming.Frame(Room, FieldOfView, 1.5f);
    CameraPlacement top = CameraFraming.Frame(Room, FieldOfView, 1.5f, pitch: -MathUtil.PiOverTwo);
    CameraPlacement turned = CameraFraming.Frame(Room, FieldOfView, 1.5f, yaw: 0.0f);

    // Assert: Straight above the center; and in front of it with the usual pitch.
    float distance = Vector3.Distance(usual.Position, Room.Center);
    Assert.True(Vector3.Distance(Room.Center + Vector3.UnitY * distance, top.Position) < 0.01f, $"{top.Position}");
    Assert.Equal(distance, Vector3.Distance(turned.Position, Room.Center), Tolerance);
    Assert.Equal(Room.Center.X, turned.Position.X, Tolerance);
    Assert.Equal(usual.Position.Y, turned.Position.Y, Tolerance);
  }

  /// <summary>
  /// The camera may go back until it leaves the sphere; for a target outside, it has to go back into it first. Null when it never gets there.
  /// </summary>
  [Theory]
  [InlineData(0, 0, 0.0f, 50.0f)]
  [InlineData(30, 0, 0.0f, 80.0f)]
  [InlineData(-30, 0, 0.0f, 20.0f)]
  [InlineData(80, 0, 30.0f, 130.0f)]
  [InlineData(80, 30, 40.0f, 120.0f)]
  [InlineData(-80, 0, null, null)]
  [InlineData(80, 60, null, null)]
  public void DistancesWithin_LimitsTheWayBack(float x, float y, float? nearest, float? farthest)
  {
    // Act: Looking along +X, so going back means -X.
    (float Nearest, float Farthest)? way = CameraFraming.DistancesWithin(new Vector3(x, y, 0), Vector3.UnitX, 50.0f);

    // Assert
    Assert.Equal(nearest != null, way != null);
    if (way is not { } found) return;
    Assert.Equal(nearest!.Value, found.Nearest, Tolerance);
    Assert.Equal(farthest!.Value, found.Farthest, Tolerance);
  }

  /// <summary>
  /// On the sphere, the camera still looks at its target.
  /// </summary>
  [Fact]
  public void OnSphere_LooksAtTarget()
  {
    // Arrange
    var target = new Vector3(80, 60, 5);

    // Act
    CameraPlacement placement = CameraFraming.OnSphere(new Vector3(0, 90, 0), target, 50.0f, 4.0f);

    // Assert
    Assert.True(Vector3.Distance(new Vector3(0, 50, 0), placement.Position) < Tolerance);
    Assert.True(Vector3.Distance(Vector3.Normalize(target - placement.Position), Forward(placement.Rotation)) < Tolerance);
    Assert.Equal(Vector3.Distance(target, placement.Position) + 4.0f, placement.RequiredFarPlane, Tolerance);
  }
}
