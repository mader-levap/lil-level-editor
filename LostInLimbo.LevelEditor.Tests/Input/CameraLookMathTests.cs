using LostInLimbo.LevelEditor.Input;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Input;

/// <summary>
/// Headless tests for <see cref="CameraLookMath"/>: the pitch measuring, pitch limiting and right-axis math of the
/// free-look camera.
/// </summary>
public sealed class CameraLookMathTests
{
  /// <summary>Pitch limit used by the tests (the controller's value).</summary>
  private const float Max = MathUtil.PiOverTwo * 0.99f;

  /// <summary>Tolerance for angle comparisons, radians.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>
  /// Pitch is the elevation of the view direction above the horizontal plane.
  /// </summary>
  [Fact]
  public void PitchOf_UnitDirections_GivesElevation()
  {
    // Act + Assert: Level, 45° up, straight up and straight down.
    Assert.Equal(0f, CameraLookMath.PitchOf(Vector3.UnitZ, Vector3.UnitY), Tolerance);
    Assert.Equal(MathUtil.PiOverFour, CameraLookMath.PitchOf(Vector3.Normalize(new Vector3(0f, 1f, 1f)), Vector3.UnitY), Tolerance);
    Assert.Equal(MathUtil.PiOverTwo, CameraLookMath.PitchOf(Vector3.UnitY, Vector3.UnitY), Tolerance);
    Assert.Equal(-MathUtil.PiOverTwo, CameraLookMath.PitchOf(-Vector3.UnitY, Vector3.UnitY), Tolerance);
  }

  /// <summary>
  /// A view direction a little longer than unit (from a drifted rotation) still gives a finite, correct pitch; the
  /// raw dot product would exceed 1 and <see cref="MathF.Acos"/> would return NaN.
  /// </summary>
  [Fact]
  public void PitchOf_DriftedDirection_StaysFinite()
  {
    // Arrange: Straight up and 30° up, both 0.1 % too long.
    Vector3 up = Vector3.UnitY * 1.001f;
    Vector3 slanted = new Vector3(0f, MathF.Sin(MathUtil.Pi / 6f), MathF.Cos(MathUtil.Pi / 6f)) * 1.001f;

    // Act
    float upPitch = CameraLookMath.PitchOf(up, Vector3.UnitY);
    float slantedPitch = CameraLookMath.PitchOf(slanted, Vector3.UnitY);

    // Assert: Finite and correct.
    Assert.Equal(MathUtil.PiOverTwo, upPitch, Tolerance);
    Assert.Equal(MathUtil.Pi / 6f, slantedPitch, Tolerance);
  }

  /// <summary>
  /// A zero view direction (degenerate rotation) gives level pitch, not NaN.
  /// </summary>
  [Fact]
  public void PitchOf_ZeroDirection_IsZero()
  {
    // Act + Assert: Zero.
    Assert.Equal(0f, CameraLookMath.PitchOf(Vector3.Zero, Vector3.UnitY));
  }

  /// <summary>
  /// Inside the limits the requested pitch change passes unchanged.
  /// </summary>
  [Fact]
  public void ClampPitchDelta_WithinLimits_Unchanged()
  {
    // Act + Assert: The change as requested, up and down.
    Assert.Equal(0.1f, CameraLookMath.ClampPitchDelta(0.2f, 0.1f, Max), Tolerance);
    Assert.Equal(-0.3f, CameraLookMath.ClampPitchDelta(0.2f, -0.3f, Max), Tolerance);
  }

  /// <summary>
  /// A large change stops exactly at the limit, in both directions.
  /// </summary>
  [Fact]
  public void ClampPitchDelta_LargeDelta_StopsAtLimit()
  {
    // Act + Assert: Only the way to the limit is left.
    Assert.Equal(Max - 0.2f, CameraLookMath.ClampPitchDelta(0.2f, 5f, Max), Tolerance);
    Assert.Equal(-Max - 0.2f, CameraLookMath.ClampPitchDelta(0.2f, -5f, Max), Tolerance);
  }

  /// <summary>
  /// A camera already past the limit (set by machinima or framing) is never yanked back: no change means no change,
  /// moving further out is blocked, moving back in is allowed.
  /// </summary>
  [Fact]
  public void ClampPitchDelta_PastLimit_NotYankedBack()
  {
    // Arrange: Straight down, beyond -Max.
    float current = -MathUtil.PiOverTwo;

    // Act + Assert: No change, blocked, allowed.
    Assert.Equal(0f, CameraLookMath.ClampPitchDelta(current, 0f, Max));
    Assert.Equal(0f, CameraLookMath.ClampPitchDelta(current, -0.1f, Max));
    Assert.Equal(0.1f, CameraLookMath.ClampPitchDelta(current, 0.1f, Max), Tolerance);
  }

  /// <summary>
  /// The right axis is horizontal, unit length and to the right of the view direction.
  /// </summary>
  [Fact]
  public void RightAxis_SlantedView_IsHorizontalUnit()
  {
    // Arrange: Looking down -Z (Stride's default forward), tilted 60° down.
    Vector3 forward = Vector3.Normalize(new Vector3(0f, -MathF.Sqrt(3f), -1f));

    // Act
    Vector3 right = CameraLookMath.RightAxis(forward, Vector3.UnitY, Vector3.UnitX);

    // Assert: +X, unit length.
    Assert.Equal(1f, right.X, Tolerance);
    Assert.Equal(0f, right.Y, Tolerance);
    Assert.Equal(0f, right.Z, Tolerance);
  }

  /// <summary>
  /// Looking straight up or down the cross product is zero; the camera's own right axis is used instead of a zero
  /// axis (which would give a non-unit rotation).
  /// </summary>
  [Fact]
  public void RightAxis_VerticalView_UsesFallback()
  {
    // Arrange: A non-unit fallback, to check that it is normalized.
    var fallback = new Vector3(0f, 0f, 2f);

    // Act
    Vector3 down = CameraLookMath.RightAxis(-Vector3.UnitY, Vector3.UnitY, fallback);
    Vector3 up = CameraLookMath.RightAxis(Vector3.UnitY * 1.0001f, Vector3.UnitY, fallback);

    // Assert: The normalized fallback both times.
    Assert.Equal(Vector3.UnitZ, down);
    Assert.Equal(Vector3.UnitZ, up);
  }

  /// <summary>
  /// Yaw and pitch survive the way to a rotation and back, and the rotation looks where the angles say.
  /// </summary>
  [Theory]
  [InlineData(0f, 0f, 0f, 0f, -1f)]
  [InlineData(90f, 0f, -1f, 0f, 0f)]
  [InlineData(-90f, 0f, 1f, 0f, 0f)]
  [InlineData(180f, 0f, 0f, 0f, 1f)]
  [InlineData(0f, 45f, 0f, 0.70711f, -0.70711f)]
  [InlineData(30f, -90f, 0f, -1f, 0f)]
  [InlineData(30f, 90f, 0f, 1f, 0f)]
  public void RotationOf_AnglesOf_MatchDirection(float yaw, float pitch, float x, float y, float z)
  {
    // Act
    Quaternion rotation = CameraLookMath.RotationOf(MathUtil.DegreesToRadians(yaw), MathUtil.DegreesToRadians(pitch));
    (float Yaw, float Pitch) angles = CameraLookMath.AnglesOf(rotation);

    // Assert: Direction, and the same angles again, also straight up and down, where the direction alone has no yaw.
    Assert.True(Vector3.Distance(new Vector3(x, y, z), Vector3.Transform(-Vector3.UnitZ, rotation)) < 1e-4f);
    Assert.Equal(MathF.Cos(MathUtil.DegreesToRadians(yaw)), MathF.Cos(angles.Yaw), 1e-3f);
    Assert.Equal(MathF.Sin(MathUtil.DegreesToRadians(yaw)), MathF.Sin(angles.Yaw), 1e-3f);
    Assert.Equal(pitch, MathUtil.RadiansToDegrees(angles.Pitch), 0.05f);
  }

  /// <summary>
  /// A direction gives its angles whatever its length; one straight down takes the yaw it is given.
  /// </summary>
  [Fact]
  public void AnglesOf_Direction()
  {
    // Act
    (float Yaw, float Pitch) slanted = CameraLookMath.AnglesOf(new Vector3(-5f, -5f, 0f), 1f);
    (float Yaw, float Pitch) down = CameraLookMath.AnglesOf(new Vector3(0f, -7f, 0f), 1f);

    // Assert: 90° left and 45° down; straight down with the given yaw.
    Assert.Equal(MathUtil.PiOverTwo, slanted.Yaw, 1e-4f);
    Assert.Equal(-MathUtil.PiOverFour, slanted.Pitch, 1e-4f);
    Assert.Equal(1f, down.Yaw);
    Assert.Equal(-MathUtil.PiOverTwo, down.Pitch, 1e-4f);
  }
}
