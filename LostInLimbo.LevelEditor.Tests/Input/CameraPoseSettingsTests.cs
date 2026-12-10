using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Input;

/// <summary>
/// Headless tests for <see cref="CameraPoseSettings"/>.
/// </summary>
public sealed class CameraPoseSettingsTests
{
  /// <summary>Tolerance for comparing normalized quaternion components.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>
  /// Verifies that a captured pose restores to the same position and rotation.
  /// </summary>
  [Fact]
  public void CaptureThenRestore_KeepsPose()
  {
    // Arrange: A pose with a non-trivial rotation.
    var position = new Vector3(12.5f, -3f, 40.25f);
    Quaternion rotation = Quaternion.RotationYawPitchRoll(0.7f, -0.3f, 0f);

    // Act: Capture and restore.
    DatCameraPose pose = CameraPoseSettings.Capture(position, rotation);
    bool restored = CameraPoseSettings.TryRestore(pose, out Vector3 restoredPosition, out Quaternion restoredRotation);

    // Assert: Same pose back.
    Assert.True(restored);
    Assert.True(pose.HasPose);
    Assert.Equal(position, restoredPosition);
    Assert.Equal(rotation.X, restoredRotation.X, Tolerance);
    Assert.Equal(rotation.Y, restoredRotation.Y, Tolerance);
    Assert.Equal(rotation.Z, restoredRotation.Z, Tolerance);
    Assert.Equal(rotation.W, restoredRotation.W, Tolerance);
  }

  /// <summary>
  /// Verifies that a pose never saved (or saved only in part) is not restored.
  /// </summary>
  [Fact]
  public void TryRestore_MissingParts_ReturnsFalse()
  {
    // Arrange: Nothing, position only, rotation only.
    DatCameraPose[] poses =
    [
      DatCameraPose.Default,
      new() { Position = new DatVector3(1f, 2f, 3f) },
      new() { Rotation = new DatQuaternion(0f, 0f, 0f, 1f) },
    ];

    foreach (DatCameraPose pose in poses)
    {
      // Act: Restore.
      bool restored = CameraPoseSettings.TryRestore(pose, out Vector3 position, out Quaternion rotation);

      // Assert: Not restored, neutral outputs.
      Assert.False(restored);
      Assert.Equal(Vector3.Zero, position);
      Assert.Equal(Quaternion.Identity, rotation);
    }
  }

  /// <summary>
  /// Verifies that non-finite components reject the pose.
  /// </summary>
  /// <param name="badValue">Value placed into one component.</param>
  /// <param name="inPosition">Whether the bad value goes into the position (otherwise into the rotation).</param>
  [Theory]
  [InlineData(float.NaN, true)]
  [InlineData(float.PositiveInfinity, true)]
  [InlineData(float.NaN, false)]
  [InlineData(float.NegativeInfinity, false)]
  public void TryRestore_NonFinite_ReturnsFalse(float badValue, bool inPosition)
  {
    // Arrange: One bad component.
    var pose = new DatCameraPose
    {
      Position = new DatVector3(1f, inPosition ? badValue : 2f, 3f),
      Rotation = new DatQuaternion(0f, inPosition ? 0f : badValue, 0f, 1f),
    };

    // Act: Restore.
    bool restored = CameraPoseSettings.TryRestore(pose, out _, out _);

    // Assert: Rejected.
    Assert.False(restored);
  }

  /// <summary>
  /// Verifies that rotations that cannot be normalized (zero, or overflowing length) reject the pose.
  /// </summary>
  /// <param name="component">Value of every rotation component.</param>
  [Theory]
  [InlineData(0f)]
  [InlineData(float.MaxValue)]
  public void TryRestore_UnnormalizableRotation_ReturnsFalse(float component)
  {
    // Arrange: Degenerate rotation.
    var pose = new DatCameraPose
    {
      Position = new DatVector3(1f, 2f, 3f),
      Rotation = new DatQuaternion(component, component, component, component),
    };

    // Act: Restore.
    bool restored = CameraPoseSettings.TryRestore(pose, out _, out _);

    // Assert: Rejected.
    Assert.False(restored);
  }

  /// <summary>
  /// Verifies that a non-unit rotation (for example hand-edited) comes back normalized.
  /// </summary>
  [Fact]
  public void TryRestore_NonUnitRotation_IsNormalized()
  {
    // Arrange: Identity scaled by 2.
    var pose = new DatCameraPose
    {
      Position = new DatVector3(0f, 0f, 0f),
      Rotation = new DatQuaternion(0f, 0f, 0f, 2f),
    };

    // Act: Restore.
    bool restored = CameraPoseSettings.TryRestore(pose, out _, out Quaternion rotation);

    // Assert: Unit identity.
    Assert.True(restored);
    Assert.Equal(1f, rotation.Length(), Tolerance);
    Assert.Equal(1f, rotation.W, Tolerance);
  }
}
