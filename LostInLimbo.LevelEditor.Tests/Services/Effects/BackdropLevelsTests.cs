using LostInLimbo.LevelEditor.Services.Effects;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.Effects;

/// <summary>
/// Tests for <see cref="BackdropLevels"/>.
/// </summary>
public sealed class BackdropLevelsTests
{
  /// <summary>
  /// The first image is half as large as the screen, rounded down, but never empty.
  /// </summary>
  /// <param name="width">Width of the screen.</param>
  /// <param name="height">Height of the screen.</param>
  /// <param name="firstWidth">Expected width.</param>
  /// <param name="firstHeight">Expected height.</param>
  [Theory]
  [InlineData(1920, 1080, 960, 540)]
  [InlineData(1361, 767, 680, 383)]
  [InlineData(1, 1, 1, 1)]
  public void FirstSize_IsHalfOfScreen(int width, int height, int firstWidth, int firstHeight)
  {
    // Act
    Size2 first = BackdropLevels.FirstSize(new Size2(width, height));

    // Assert
    Assert.Equal(new Size2(firstWidth, firstHeight), first);
  }

  /// <summary>
  /// Images are halved until the shorter side would get too small, at most to the highest count.
  /// </summary>
  /// <param name="width">Width of the first image.</param>
  /// <param name="height">Height of the first image.</param>
  /// <param name="count">Expected count.</param>
  [Theory]
  [InlineData(960, 540, BackdropLevels.MaxCount)]
  [InlineData(3840, 2160, BackdropLevels.MaxCount)]
  [InlineData(960, 16, 3)]
  [InlineData(16, 960, 3)]
  [InlineData(8, 8, 2)]
  [InlineData(7, 7, 1)]
  [InlineData(1, 1, 1)]
  public void Count_StopsAtSmallImages(int width, int height, int count)
  {
    // Act + Assert
    Assert.Equal(count, BackdropLevels.Count(new Size2(width, height)));
  }
}
