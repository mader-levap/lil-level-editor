using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Pitch and axis math of the free-look camera (<see cref="BasicCameraController"/>). Engine-free, so it can be
/// tested; robust against slightly non-unit directions and vertical views.
/// </summary>
public static class CameraLookMath
{
  /// <summary>
  /// Squared length below which the view direction counts as parallel to the up axis (about 0.06° off vertical).
  /// </summary>
  private const float ParallelLengthSquared = 1e-6f;

  /// <summary>
  /// Measures the pitch of a view direction: its elevation above the plane perpendicular to <paramref name="up"/>.
  /// </summary>
  /// <param name="forward">View direction; need not be unit length. Zero gives level pitch.</param>
  /// <param name="up">World up direction, unit length.</param>
  /// <returns>Pitch in radians, from -π/2 (straight down) to π/2 (straight up); never NaN for finite input.</returns>
  public static float PitchOf(Vector3 forward, Vector3 up)
  {
    // Stride's Normalize leaves a zero vector zero. The clamp guards rounding just past ±1, where Asin is NaN.
    forward.Normalize();
    float dot = Math.Clamp(Vector3.Dot(forward, up), -1.0f, 1.0f);
    return MathF.Asin(dot);
  }

  /// <summary>
  /// Limits a pitch change so the pitch stays within ±<paramref name="maximumPitch"/>. A pitch that is already past
  /// the limit is never pulled back; only moving further past it is blocked.
  /// </summary>
  /// <param name="currentPitch">Current pitch, radians.</param>
  /// <param name="requestedDelta">Requested change, radians.</param>
  /// <param name="maximumPitch">Largest allowed absolute pitch, radians.</param>
  /// <returns>The allowed change, radians.</returns>
  public static float ClampPitchDelta(float currentPitch, float requestedDelta, float maximumPitch)
  {
    float upper = Math.Max(maximumPitch, currentPitch);
    float lower = Math.Min(-maximumPitch, currentPitch);
    return Math.Clamp(currentPitch + requestedDelta, lower, upper) - currentPitch;
  }

  /// <summary>
  /// Gives the camera's horizontal right axis, the pitch rotation axis.
  /// </summary>
  /// <param name="forward">View direction.</param>
  /// <param name="up">World up direction, unit length.</param>
  /// <param name="fallbackRight">Axis used when the view is (nearly) vertical and the cross product is zero; normally
  /// the camera's own right axis.</param>
  /// <returns>A unit right axis.</returns>
  public static Vector3 RightAxis(Vector3 forward, Vector3 up, Vector3 fallbackRight)
  {
    forward.Normalize();
    Vector3 right = Vector3.Cross(forward, up);
    if (right.LengthSquared() < ParallelLengthSquared) right = fallbackRight;
    right.Normalize();
    return right;
  }
}
