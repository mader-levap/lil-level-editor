using LostInLimbo.LevelEditor.Services.Effects;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.Effects;

/// <summary>
/// Tests for <see cref="ScreenArea"/>. The camera is at the origin and looks along -Z, with a field of view of 90° on both axes.
/// </summary>
public sealed class ScreenAreaTests
{
  /// <summary>Allowed difference of results.</summary>
  private const float Tolerance = 0.0001f;

  /// <summary>View and projection of the camera.</summary>
  private static readonly Matrix ViewProjection =
    Matrix.LookAtRH(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY) * Matrix.PerspectiveFovRH(MathUtil.PiOverTwo, 1f, 0.1f, 100f);

  /// <summary>
  /// The area reaches as far as the nearest corners of the box do, because they are the farthest from the middle of the screen.
  /// </summary>
  [Fact]
  public void Of_BoxInFront_IsAroundItsCorners()
  {
    // Arrange: 2 m wide, 1 m high and 2 m deep; its front is 4 m away.
    var box = new BoundingBoxExt(new Vector3(-1f, 1f, -6f), new Vector3(1f, 2f, -4f));

    // Act
    ScreenArea area = ScreenArea.Of(box, ViewProjection);

    // Assert: The lower edge is that of the back.
    Assert.Equal(-0.25f, area.Left, Tolerance);
    Assert.Equal(0.25f, area.Right, Tolerance);
    Assert.Equal(1f / 6f, area.Bottom, Tolerance);
    Assert.Equal(0.5f, area.Top, Tolerance);
  }

  /// <summary>
  /// A box around the camera, or beside it, may be anywhere on the screen.
  /// </summary>
  /// <param name="x">X of its middle.</param>
  [Theory]
  [InlineData(0f)]
  [InlineData(5f)]
  public void Of_BoxThatReachesBehindCamera_IsEverything(float x)
  {
    // Arrange
    var box = new BoundingBoxExt(new Vector3(x - 1f, -1f, -1f), new Vector3(x + 1f, 1f, 1f));

    // Act, Assert
    Assert.Equal(ScreenArea.Everything, ScreenArea.Of(box, ViewProjection));
  }

  /// <summary>
  /// Areas overlap, or are at most the margin apart, on both axes.
  /// </summary>
  /// <param name="left">Lowest X of the other area, which is 1 wide.</param>
  /// <param name="bottom">Lowest Y of the other area, which is 1 high.</param>
  /// <param name="expected">Whether it overlaps the one from 0 to 1.</param>
  [Theory]
  [InlineData(0.5f, 0.5f, true)]
  [InlineData(1.05f, 0f, true)]
  [InlineData(0f, -1.05f, true)]
  [InlineData(1.2f, 0f, false)]
  [InlineData(-1.2f, 0f, false)]
  [InlineData(0f, 1.2f, false)]
  [InlineData(0f, -1.2f, false)]
  public void Overlaps_CountsGapsUpToMargin(float left, float bottom, bool expected)
  {
    // Arrange
    var area = new ScreenArea(0f, 0f, 1f, 1f);
    var other = new ScreenArea(left, bottom, left + 1f, bottom + 1f);

    // Act, Assert: It is the same from both sides.
    Assert.Equal(expected, area.Overlaps(other, 0.1f));
    Assert.Equal(expected, other.Overlaps(area, 0.1f));
  }

  /// <summary>
  /// <see cref="ScreenArea.Everything"/> overlaps all areas, itself too.
  /// </summary>
  [Fact]
  public void Overlaps_Everything_IsAlwaysTrue()
  {
    // Act, Assert
    Assert.True(ScreenArea.Everything.Overlaps(new ScreenArea(3f, 3f, 4f, 4f), 0f));
    Assert.True(ScreenArea.Everything.Overlaps(ScreenArea.Everything, 0f));
  }
}
