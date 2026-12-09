using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchWaypoint"/> and its factories.
/// </summary>
public sealed class MchWaypointTests
{
  /// <summary>A look-at waypoint's forward (local −Z) points at the target, and it has no roll (right stays horizontal).</summary>
  [Fact]
  public void FromLookAt_ForwardPointsAtTarget_NoRoll()
  {
    // Arrange: Camera above and beside the target.
    var position = new Vector3(10f, 2.6f, -10f);
    var target = new Vector3(0f, 1f, 0f);

    // Act: Build the waypoint.
    MchWaypoint waypoint = MchWaypoint.FromLookAt(1f, position, target);

    // Assert: Forward points at the target; right has no vertical part.
    MchTestHelpers.AssertNear(Vector3.Normalize(target - position), MchTestHelpers.Forward(waypoint.Rotation));
    Vector3 right = Vector3.Transform(Vector3.UnitX, waypoint.Rotation);
    Assert.Equal(0f, right.Y, MchTestHelpers.Tolerance);
  }

  /// <summary>Looking along −Z gives the identity rotation (Stride's default camera orientation).</summary>
  [Fact]
  public void FromLookAt_AlongNegativeZ_IsIdentity()
  {
    // Act: Look straight along −Z.
    MchWaypoint waypoint = MchWaypoint.FromLookAt(0f, Vector3.Zero, new Vector3(0f, 0f, -5f));

    // Assert: Identity rotation.
    MchTestHelpers.AssertSameRotation(Quaternion.Identity, waypoint.Rotation);
  }

  /// <summary>Looking straight up has no defined roll and is rejected.</summary>
  [Fact]
  public void FromLookAt_StraightUp_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => MchWaypoint.FromLookAt(0f, Vector3.Zero, new Vector3(0f, 3f, 0f)));
  }

  /// <summary>Yaw/pitch/roll in degrees match Stride's RotationYawPitchRoll in radians.</summary>
  [Fact]
  public void FromYawPitchRoll_MatchesStride()
  {
    // Act: Build from degrees.
    MchWaypoint waypoint = MchWaypoint.FromYawPitchRoll(0f, Vector3.Zero, 30f, -15f, 5f);

    // Assert: Same as Stride with radians.
    Quaternion expected = Quaternion.RotationYawPitchRoll(
      MathUtil.DegreesToRadians(30f), MathUtil.DegreesToRadians(-15f), MathUtil.DegreesToRadians(5f));
    MchTestHelpers.AssertSameRotation(expected, waypoint.Rotation);
  }

  /// <summary>The rotation is stored normalized.</summary>
  [Fact]
  public void Constructor_NormalizesRotation()
  {
    // Act: Pass a scaled quaternion.
    var waypoint = new MchWaypoint(0f, Vector3.Zero, new Quaternion(0f, 0f, 0f, 3f));

    // Assert: Unit length.
    Assert.Equal(1f, waypoint.Rotation.Length(), MchTestHelpers.Tolerance);
  }

  /// <summary>A zero quaternion is no rotation and is rejected.</summary>
  [Fact]
  public void Constructor_ZeroRotation_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => new MchWaypoint(0f, Vector3.Zero, new Quaternion(0f, 0f, 0f, 0f)));
  }
}
