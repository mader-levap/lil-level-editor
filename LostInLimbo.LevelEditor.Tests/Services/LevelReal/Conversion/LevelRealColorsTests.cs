using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="LevelRealColors"/>.
/// </summary>
public sealed class LevelRealColorsTests
{
  /// <summary>
  /// Area colours differ between neighbouring depths and cycle through the palette.
  /// </summary>
  [Fact]
  public void AreaColor_ByDepth_DistinctAndCycled()
  {
    // Arrange: Palette size.
    int count = LevelRealColors.AreaDepthColors.Count;

    // Act + Assert: Root and child differ; depth "count" is the root colour again; negative depth reads as 0.
    Assert.NotEqual(LevelRealColors.AreaColor(0), LevelRealColors.AreaColor(1));
    Assert.Equal(LevelRealColors.AreaColor(0), LevelRealColors.AreaColor(count));
    Assert.Equal(LevelRealColors.AreaColor(0), LevelRealColors.AreaColor(-1));
  }
}
