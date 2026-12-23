using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="RectangleTransforms"/>.
/// </summary>
public sealed class RectangleTransformsTests
{
  /// <summary>
  /// Every rectangle keeps its place in the order, with its own matrix and the inverse of it; the box holds the centres only.
  /// </summary>
  [Fact]
  public void Of_GivesMatricesInversesAndCentres()
  {
    // Arrange: A wall part, a floor strip and a ceiling, far apart and of different sizes.
    LevelRectangle[] rectangles =
    [
      new(new Vector3(1, 2, 3), Vector3.UnitX, 1.0f, 0.5f),
      new(new Vector3(-4, 0, 6), Vector3.UnitY, 0.2f, 1.0f),
      new(new Vector3(500, 9, -70), -Vector3.UnitY, 0.05f, 0.7f),
    ];

    // Act
    RectangleTransforms transforms = RectangleTransforms.Of(rectangles);

    // Assert: The matrices.
    Assert.Equal(rectangles.Select(rectangle => rectangle.ToMatrix()), transforms.World);
    // Assert: The inverses take each rectangle's centre and corner back to the unit rectangle.
    Assert.Equal(rectangles.Length, transforms.Inverse.Length);
    for (int index = 0; index < rectangles.Length; index++)
    {
      LevelRectangle rectangle = rectangles[index];
      Vector3 corner = rectangle.Center + rectangle.Right * rectangle.Width / 2 + rectangle.Up * rectangle.Height / 2;
      Vector3 center = Vector3.TransformCoordinate(rectangle.Center, transforms.Inverse[index]);
      Vector3 unitCorner = Vector3.TransformCoordinate(corner, transforms.Inverse[index]);
      Assert.True(center.Length() < 0.001f, $"Rectangle {index}: its centre came back as {center}.");
      Assert.True((unitCorner - new Vector3(0.5f, 0.5f, 0)).Length() < 0.001f, $"Rectangle {index}: its corner came back as {unitCorner}.");
    }
    // Assert: The box of the centres, without the sizes.
    Assert.Equal(new BoundingBox(new Vector3(-4, 0, -70), new Vector3(500, 9, 6)), transforms.Centers);
  }

  /// <summary>
  /// A group without rectangles is refused.
  /// </summary>
  [Fact]
  public void Of_None_Throws() => Assert.Throws<ArgumentException>(() => RectangleTransforms.Of([]));
}
