using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="UnitRectangle"/>.
/// </summary>
public sealed class UnitRectangleTests
{
  /// <summary>
  /// The mesh's bounds, moved to an instance's centre without being turned (as Stride does), hold every rectangle of full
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

    // Assert
    foreach (Vector3 corner in UnitRectangle.Corners)
    {
      Vector3 at = Vector3.TransformCoordinate(corner, matrix);
      Assert.True(bounds.Contains(ref at) == ContainmentType.Contains, $"Corner {at} is outside {bounds}.");
    }
  }
}
