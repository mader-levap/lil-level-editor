using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="LevelHeights"/>.
/// </summary>
public sealed class LevelHeightsTests
{
  /// <summary>
  /// The heights reach over all live spaces; removed and empty ones don't count.
  /// </summary>
  [Fact]
  public void Of_ReachesOverLiveSpaces()
  {
    // Arrange: A basement, an upper storey, a removed tower and a space without cells.
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int basement = editor.AddSpace(), upper = editor.AddSpace(), tower = editor.AddSpace();
    editor.AddSpace();
    editor.FillCells(basement, new LilBox(new LilPoint(0, 0, -4), new LilPoint(2, 2, 3)), LilCell.Solid(0));
    editor.FillCells(upper, new LilBox(new LilPoint(0, 0, 3), new LilPoint(2, 2, 4)), LilCell.Solid(0));
    editor.FillCells(tower, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 2, 30)), LilCell.Solid(0));
    map.Spaces[tower - 1].Removed = true;

    // Act
    LevelHeights? heights = LevelHeights.Of(map);

    // Assert
    Assert.Equal(new LevelHeights(-4, 7), heights);
    Assert.Equal((-3, 7), (heights!.LowestLimit, heights.HighestLimit));
  }

  /// <summary>
  /// A map without cells has no heights.
  /// </summary>
  [Fact]
  public void Of_NoCells_IsNull()
  {
    // Arrange
    var map = new LilMap();
    new LevelMapEditor(map, 1L).AddSpace();

    // Act + Assert
    Assert.Null(LevelHeights.Of(map));
    Assert.Null(LevelHeights.Of(new LilMap()));
  }

  /// <summary>
  /// A chosen limit is used where the level has it. A level that ends below it is shown whole, one that starts above it at its
  /// lowest position.
  /// </summary>
  /// <param name="bottom">Bottom of the level.</param>
  /// <param name="top">Top of the level.</param>
  /// <param name="chosen">Chosen limit.</param>
  /// <param name="expected">Limit in use.</param>
  [Theory]
  [InlineData(0, 3, null, null)]
  [InlineData(0, 3, 2, 2)]
  [InlineData(0, 3, 1, 1)]
  [InlineData(0, 3, 3, 3)]
  [InlineData(0, 3, 4, null)]
  [InlineData(0, 3, 0, 1)]
  [InlineData(5, 9, 2, 6)]
  [InlineData(-6, -2, 2, null)]
  [InlineData(-6, 3, -4, -4)]
  [InlineData(0, 1, 1, 1)]
  public void Fit_KeepsWhatTheLevelHas(int bottom, int top, int? chosen, int? expected)
  {
    // Act + Assert
    Assert.Equal(expected, new LevelHeights(bottom, top).Fit(chosen));
  }

  /// <summary>
  /// What has its base at the limit is hidden already; without a limit nothing is.
  /// </summary>
  /// <param name="baseHeight">Base.</param>
  /// <param name="limit">Limit.</param>
  /// <param name="expected">Whether it is shown.</param>
  [Theory]
  [InlineData(1, 2, true)]
  [InlineData(2, 2, false)]
  [InlineData(3, 2, false)]
  [InlineData(-3, -2, true)]
  [InlineData(99, null, true)]
  public void IsShown_BelowTheLimitOnly(int baseHeight, int? limit, bool expected)
  {
    // Act + Assert
    Assert.Equal(expected, LevelHeights.IsShown(baseHeight, limit));
  }
}
