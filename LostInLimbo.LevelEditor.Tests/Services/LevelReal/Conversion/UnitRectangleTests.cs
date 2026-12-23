using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="UnitRectangle"/>.
/// </summary>
public sealed class UnitRectangleTests
{
  /// <summary>
  /// Whatever a rectangle faces, its tangent points to the image's right, and normal × tangent, times the handedness, to the
  /// image's top. Otherwise relief looks inverted on some sides.
  /// </summary>
  [Theory]
  [MemberData(nameof(LevelRectangleTests.Directions), MemberType = typeof(LevelRectangleTests))]
  public void Tangent_AnyDirection_FollowsTheImage(Vector3 normal)
  {
    // Arrange: Not square, since the scale must not turn the axes.
    var rectangle = new LevelRectangle(new Vector3(3, -4, 5), normal, 0.5f, 0.1f);
    var local = new Vector3(UnitRectangle.Tangent.X, UnitRectangle.Tangent.Y, UnitRectangle.Tangent.Z);

    // Act
    Vector3 tangent = Vector3.Normalize(Vector3.TransformNormal(local, rectangle.ToMatrix()));
    Vector3 up = UnitRectangle.Tangent.W * Vector3.Cross(rectangle.Normal, tangent);

    // Assert: The rectangle's own right and up.
    Assert.True((rectangle.Right - tangent).Length() < 1e-5f, $"Right is {rectangle.Right}, the tangent {tangent}.");
    Assert.True((rectangle.Up - up).Length() < 1e-5f, $"Up is {rectangle.Up}, the bitangent {up}.");
  }

  /// <summary>
  /// The mesh's bounds, moved to an instance's center without being turned (as Stride does), hold every rectangle of full
  /// size, whatever it faces.
  /// </summary>
  [Theory]
  [MemberData(nameof(LevelRectangleTests.Directions), MemberType = typeof(LevelRectangleTests))]
  public void MeshBounds_AnyDirection_HoldTheRectangle(Vector3 normal)
  {
    // Arrange
    var center = new Vector3(3, -4, 5);
    var rectangle = new LevelRectangle(center, normal, LevelRectangle.MaxSize, LevelRectangle.MaxSize);
    var bounds = new BoundingBox(center + UnitRectangle.MeshBounds.Minimum, center + UnitRectangle.MeshBounds.Maximum);

    // Act
    Matrix matrix = rectangle.ToMatrix();

    // Assert: Every corner is inside.
    foreach (Vector3 corner in UnitRectangle.Corners)
    {
      Vector3 at = Vector3.TransformCoordinate(corner, matrix);
      Assert.True(bounds.Contains(ref at) == ContainmentType.Contains, $"Corner {at} is outside {bounds}.");
    }
  }
}
