using System;
using LostInLimbo.LevelEditor.Input;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Camera placement that shows a whole box.
/// </summary>
/// <param name="Position">Camera position, Stride coordinates.</param>
/// <param name="Rotation">Camera rotation (the camera looks along its local −Z).</param>
/// <param name="RequiredFarPlane">Smallest far clip plane distance that still shows the far side of the box.</param>
public sealed record CameraPlacement(Vector3 Position, Quaternion Rotation, float RequiredFarPlane);

/// <summary>
/// Frames a box with the camera, usually from a 3/4 view: from above, diagonally. Engine-free.
/// </summary>
public static class CameraFraming
{
  /// <summary>Usual yaw of the view: 45° turned from looking along −Z.</summary>
  public const float YawRadians = MathUtil.PiOverFour;

  /// <summary>Usual pitch of the view: looking down by 35°.</summary>
  public static readonly float PitchRadians = MathUtil.DegreesToRadians(-35.0f);

  /// <summary>Extra distance factor, so the box does not touch the screen edges.</summary>
  public const float Margin = 1.15f;

  /// <summary>Smallest bounding-sphere radius usually used, so an empty or tiny box still gets a sensible distance.</summary>
  public const float MinimumRadius = 0.5f;

  /// <summary>
  /// Places the camera so the box's bounding sphere fits the view, looking at the box center.
  /// </summary>
  /// <param name="bounds">Box to show, Stride coordinates.</param>
  /// <param name="verticalFieldOfView">Vertical field of view, radians, in (0, π).</param>
  /// <param name="aspectRatio">Width / height, &gt; 0.</param>
  /// <param name="yaw">Yaw to look with, radians (0 looks along −Z, more turns left); null for <see cref="YawRadians"/>.</param>
  /// <param name="pitch">Pitch to look with, radians (negative looks down); null for <see cref="PitchRadians"/>.</param>
  /// <param name="minimumRadius">Smallest radius of the bounding sphere, meters: a smaller box doesn't fill the view.</param>
  /// <returns>Camera placement.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The bounds are not finite, or the field of view or the aspect ratio
  /// is out of range.</exception>
  public static CameraPlacement Frame(
    BoundingBox bounds, float verticalFieldOfView, float aspectRatio, float? yaw = null, float? pitch = null,
    float minimumRadius = MinimumRadius)
  {
    if (!(verticalFieldOfView > 0.0f && verticalFieldOfView < MathUtil.Pi))
    {
      throw new ArgumentOutOfRangeException(nameof(verticalFieldOfView), verticalFieldOfView, "Field of view must be in (0, π).");
    }
    if (!(aspectRatio > 0.0f) || !float.IsFinite(aspectRatio))
    {
      throw new ArgumentOutOfRangeException(nameof(aspectRatio), aspectRatio, "Aspect ratio must be positive and finite.");
    }

    if (!IsFinite(bounds.Minimum) || !IsFinite(bounds.Maximum))
    {
      throw new ArgumentOutOfRangeException(nameof(bounds), bounds, "Bounds must be finite.");
    }

    Vector3 center = bounds.Center;
    float radius = MathF.Max(bounds.Extent.Length(), minimumRadius);

    // The sphere must fit the narrower of the two half angles.
    float halfVertical = verticalFieldOfView / 2.0f;
    float halfHorizontal = MathF.Atan(MathF.Tan(halfVertical) * aspectRatio);
    float halfAngle = MathF.Min(halfVertical, halfHorizontal);
    float distance = radius / MathF.Sin(halfAngle) * Margin;

    Quaternion rotation = Quaternion.RotationYawPitchRoll(yaw ?? YawRadians, pitch ?? PitchRadians, 0.0f);
    Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
    return new CameraPlacement(center - forward * distance, rotation, distance + radius);
  }

  /// <summary>
  /// Finds how far a camera may go back from a point without leaving a sphere around the origin.
  /// </summary>
  /// <param name="target">Point it looks at.</param>
  /// <param name="forward">Direction it looks in, unit length.</param>
  /// <param name="maximum">Radius of the sphere, above 0.</param>
  /// <returns>
  /// Smallest and largest distance from the target. The smallest is 0 for a target within the sphere. Null when no place behind the target
  /// is in the sphere.
  /// </returns>
  public static (float Nearest, float Farthest)? DistancesWithin(Vector3 target, Vector3 forward, float maximum)
  {
    // |target - forward * distance| = maximum is a quadratic equation.
    float half = Vector3.Dot(target, forward);
    float root = half * half - target.LengthSquared() + maximum * maximum;
    if (root < 0.0f) return null;
    float reach = MathF.Sqrt(root);
    return half + reach < 0.0f ? null : (MathF.Max(half - reach, 0.0f), half + reach);
  }

  /// <summary>
  /// Moves a camera straight toward the origin onto a sphere around it, and turns it to what it looks at.
  /// </summary>
  /// <param name="position">Camera position, not the origin.</param>
  /// <param name="target">Point to look at, not on the way.</param>
  /// <param name="maximum">Radius of the sphere, above 0.</param>
  /// <param name="targetRadius">Radius of what is around the target, for the far plane.</param>
  /// <returns>Camera placement.</returns>
  public static CameraPlacement OnSphere(Vector3 position, Vector3 target, float maximum, float targetRadius)
  {
    Vector3 moved = position * (maximum / position.Length());
    (float yaw, float pitch) = CameraLookMath.AnglesOf(target - moved, YawRadians);
    return new CameraPlacement(moved, CameraLookMath.RotationOf(yaw, pitch), Vector3.Distance(moved, target) + targetRadius);
  }

  /// <summary>
  /// Whether all components of a vector are finite.
  /// </summary>
  /// <param name="value">Vector.</param>
  /// <returns>True when no component is NaN or infinite.</returns>
  private static bool IsFinite(Vector3 value) =>
    float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

  /// <summary>
  /// Whether a framed placement is farther from the target than the camera is now (moving there zooms out).
  /// </summary>
  /// <param name="currentPosition">Current camera position.</param>
  /// <param name="placement">Framed placement.</param>
  /// <param name="target">Point the framing looks at (the level's center).</param>
  /// <returns>True when strictly farther.</returns>
  public static bool IsFarther(Vector3 currentPosition, CameraPlacement placement, Vector3 target)
    => Vector3.Distance(placement.Position, target) > Vector3.Distance(currentPosition, target);
}
