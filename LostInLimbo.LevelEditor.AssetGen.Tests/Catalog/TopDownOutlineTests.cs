using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Catalog;

/// <summary>
/// Tests of <see cref="TopDownOutline"/>.
/// </summary>
public class TopDownOutlineTests
{
  /// <summary>How exact the numbers have to be, meters.</summary>
  private const float Tolerance = 0.0001f;

  /// <summary>A plain rectangle has its four corners.</summary>
  [Fact]
  public void Rectangle_HasFourCorners()
  {
    // Act
    bool isRead = TopDownOutline.TryParse("rect -0.2 -0.35 0.3 0.1", out IReadOnlyList<IReadOnlyList<Vector2>> shapes, out string? problem);

    // Assert
    Assert.True(isRead, problem);
    Assert.Equal([new(0.3f, 0.1f), new(-0.2f, 0.1f), new(-0.2f, -0.35f), new(0.3f, -0.35f)], Assert.Single(shapes));
  }

  /// <summary>The first radius is for the back at -Y, the second for the front at +Y; one alone is for all corners.</summary>
  [Theory]
  [InlineData("r0.1", 0.1f, 0.1f)]
  [InlineData("r0.1/0.4", 0.1f, 0.4f)]
  [InlineData("r0/0.4", 0f, 0.4f)]
  public void RoundedRectangle_HasRadiiOfBackAndFront(string radii, float back, float front)
  {
    // Act
    Assert.True(TopDownOutline.TryParse($"rect -1 -1 1 1 {radii}", out IReadOnlyList<IReadOnlyList<Vector2>> shapes, out string? problem), problem);

    // Assert: The straight edges end where the rounding begins.
    IReadOnlyList<Vector2> corners = Assert.Single(shapes);
    Assert.Equal(1f - back, corners.Where(corner => corner.Y < -1f + Tolerance).Max(corner => corner.X), Tolerance);
    Assert.Equal(1f - front, corners.Where(corner => corner.Y > 1f - Tolerance).Max(corner => corner.X), Tolerance);
    // Assert: Everything stays inside, and the corners are cut off.
    Assert.All(corners, corner => Assert.True(MathF.Abs(corner.X) <= 1f + Tolerance && MathF.Abs(corner.Y) <= 1f + Tolerance, $"{corner} is outside"));
    Assert.DoesNotContain(new Vector2(1f, 1f), corners);
  }

  /// <summary>An ellipse fills its rectangle.</summary>
  [Fact]
  public void Ellipse_FillsRectangle()
  {
    // Act
    Assert.True(TopDownOutline.TryParse("ellipse 0 0 2 1", out IReadOnlyList<IReadOnlyList<Vector2>> shapes, out string? problem), problem);

    // Assert
    Assert.All(Assert.Single(shapes), corner => Assert.Equal(1f, MathF.Pow(corner.X - 1f, 2f) + MathF.Pow((corner.Y - 0.5f) * 2f, 2f), 0.001f));
    Assert.Equal((0f, 2f), (shapes[0].Min(corner => corner.X), shapes[0].Max(corner => corner.X)));
  }

  /// <summary>Several shapes keep their order.</summary>
  [Fact]
  public void Shapes_KeepOrder()
  {
    // Act
    Assert.True(TopDownOutline.TryParse("rect 0 0 1 1; ellipse 0 0 1 1", out IReadOnlyList<IReadOnlyList<Vector2>> shapes, out string? problem), problem);

    // Assert
    Assert.Equal(2, shapes.Count);
    Assert.Equal(4, shapes[0].Count);
  }

  /// <summary>What can't be read is told and gives no shapes, also when others are fine.</summary>
  [Theory]
  [InlineData("")]
  [InlineData("rect 0 0 1 1;")]
  [InlineData("circle 0 0 1 1")]
  [InlineData("rect 0 0 1")]
  [InlineData("rect 0 0 1 x")]
  [InlineData("rect 0 0 1 NaN")]
  [InlineData("rect 1 0 0 1")]
  [InlineData("rect 0 0 1 1 0.1")]
  [InlineData("rect 0 0 1 1 r-0.1")]
  [InlineData("rect 0 0 1 1 r0.1/0.1/0.1")]
  [InlineData("rect 0 0 1 1 r0.6")]
  [InlineData("rect 0 0 1 1 r0.1 r0.1")]
  [InlineData("ellipse 0 0 1 1 r0.1")]
  public void WrongText_IsTold(string text)
  {
    // Act, Assert
    Assert.False(TopDownOutline.TryParse(text, out IReadOnlyList<IReadOnlyList<Vector2>> shapes, out string? problem), $"\"{text}\" was read");
    Assert.Empty(shapes);
    Assert.Contains("can't be read", problem);
  }
}
