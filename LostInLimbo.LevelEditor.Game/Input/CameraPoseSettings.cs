using System;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Converts the main camera pose (position and rotation) to and from its settings section. Engine-free: uses only
/// Stride's math types, so it can be tested headless.
/// </summary>
public static class CameraPoseSettings
{
  /// <summary>
  /// Smallest squared quaternion length still treated as a rotation; shorter ones cannot be normalized reliably.
  /// </summary>
  private const float MinimumRotationLengthSquared = 1e-6f;

  /// <summary>
  /// Captures a camera pose for saving.
  /// </summary>
  /// <param name="position">Camera position, world space.</param>
  /// <param name="rotation">Camera rotation, world space.</param>
  /// <returns>Settings section.</returns>
  public static DatCameraPose Capture(Vector3 position, Quaternion rotation) => new()
  {
    Position = new DatVector3(position.X, position.Y, position.Z),
    Rotation = new DatQuaternion(rotation.X, rotation.Y, rotation.Z, rotation.W),
  };

  /// <summary>
  /// Reads a saved camera pose.
  /// </summary>
  /// <param name="pose">Settings section.</param>
  /// <param name="position">Saved position; zero when the pose cannot be used.</param>
  /// <param name="rotation">Saved rotation, normalized; identity when the pose cannot be used.</param>
  /// <returns>
  /// True when a whole pose was saved and it is usable; false when it is missing, has a non-finite component or a
  /// rotation that cannot be normalized (hand-edited or corrupt file).
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="pose"/> is null.</exception>
  public static bool TryRestore(DatCameraPose pose, out Vector3 position, out Quaternion rotation)
  {
    ArgumentNullException.ThrowIfNull(pose);
    position = Vector3.Zero;
    rotation = Quaternion.Identity;

    if (pose.Position is not { } savedPosition || pose.Rotation is not { } savedRotation) return false; // never saved

    var candidatePosition = new Vector3(savedPosition.X, savedPosition.Y, savedPosition.Z);
    var candidateRotation = new Quaternion(savedRotation.X, savedRotation.Y, savedRotation.Z, savedRotation.W);
    if (!IsFinite(candidatePosition) || !IsFinite(candidateRotation)) return false;
    // Huge components overflow the length to infinity; normalizing would then give zeros.
    float lengthSquared = candidateRotation.LengthSquared();
    if (!float.IsFinite(lengthSquared) || lengthSquared < MinimumRotationLengthSquared) return false;

    // A non-unit rotation would scale the view.
    candidateRotation.Normalize();
    position = candidatePosition;
    rotation = candidateRotation;
    return true;
  }

  /// <summary>Whether every component of a vector is finite.</summary>
  /// <param name="value">Vector to check.</param>
  /// <returns>True when no component is NaN or infinite.</returns>
  private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

  /// <summary>Whether every component of a quaternion is finite.</summary>
  /// <param name="value">Quaternion to check.</param>
  /// <returns>True when no component is NaN or infinite.</returns>
  private static bool IsFinite(Quaternion value)
    => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
}
