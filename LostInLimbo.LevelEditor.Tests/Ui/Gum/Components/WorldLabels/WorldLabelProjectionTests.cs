using LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.Components.WorldLabels;

/// <summary>
/// Headless tests for <see cref="WorldLabelProjection"/> with a camera at the origin looking along −Z (Stride's
/// forward), 90° vertical field of view.
/// </summary>
public sealed class WorldLabelProjectionTests
{
  /// <summary>Canvas width, pixels.</summary>
  private const float CanvasWidth = 800;

  /// <summary>Canvas height, pixels.</summary>
  private const float CanvasHeight = 600;

  /// <summary>Tolerance, pixels.</summary>
  private const float Tolerance = 1e-2f;

  /// <summary>View-projection of the test camera (identity view, right-handed perspective).</summary>
  private static readonly Matrix ViewProjection =
    Matrix.PerspectiveFovRH(MathUtil.PiOverTwo, CanvasWidth / CanvasHeight, 0.1f, 100.0f);

  /// <summary>
  /// A point straight ahead lands on the canvas center.
  /// </summary>
  [Fact]
  public void TryProject_StraightAhead_CanvasCentre()
  {
    // Act: Project a point 5 m ahead.
    bool projected = WorldLabelProjection.TryProject(new Vector3(0, 0, -5), ViewProjection, CanvasWidth, CanvasHeight, out Vector2 screen);

    // Assert: Center.
    Assert.True(projected);
    Assert.Equal(CanvasWidth / 2, screen.X, Tolerance);
    Assert.Equal(CanvasHeight / 2, screen.Y, Tolerance);
  }

  /// <summary>
  /// A point behind the camera is not projected.
  /// </summary>
  [Fact]
  public void TryProject_BehindCamera_False()
  {
    // Act: Project a point 5 m behind.
    bool projected = WorldLabelProjection.TryProject(new Vector3(0, 0, 5), ViewProjection, CanvasWidth, CanvasHeight, out _);

    // Assert: Not projectable.
    Assert.False(projected);
  }

  /// <summary>
  /// A point to the right and above lands right of and above the center (canvas Y grows downward).
  /// </summary>
  [Fact]
  public void TryProject_RightAndUp_RightOfAndAboveCentre()
  {
    // Act: Project a point right and up.
    bool projected = WorldLabelProjection.TryProject(new Vector3(1, 1, -5), ViewProjection, CanvasWidth, CanvasHeight, out Vector2 screen);

    // Assert: Right of the center and above it.
    Assert.True(projected);
    Assert.True(screen.X > CanvasWidth / 2);
    Assert.True(screen.Y < CanvasHeight / 2);
  }
}
