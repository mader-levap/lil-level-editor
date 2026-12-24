using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="DebugAssetCatalog"/>.
/// </summary>
public sealed class DebugAssetCatalogTests
{
  /// <summary>
  /// Entity colors: every distinct kind of entity has its own color; lamps share one; unknown is magenta.
  /// </summary>
  [Fact]
  public void EntityColor_DistinctPerKind()
  {
    // Arrange: One key per color-carrying kind.
    string[] keys =
    [
      DebugAssetCatalog.SpawnKey, DebugAssetCatalog.StandingLampKey, DebugAssetCatalog.ChairKey, DebugAssetCatalog.TableKey,
      DebugAssetCatalog.WardrobeKey, DebugAssetCatalog.CarpetKey, DebugAssetCatalog.PaintingKey, DebugAssetCatalog.WallClockKey,
      DebugAssetCatalog.BookcaseKey, DebugAssetCatalog.BookKey, DebugAssetCatalog.VaseKey, DebugAssetCatalog.PictureKey,
    ];

    // Act
    var colors = keys.Select(DebugAssetCatalog.EntityColor).ToList();

    // Assert: Pairwise distinct and not the error color; lamps share; unknown is magenta.
    Assert.Equal(colors.Count, colors.Distinct().Count());
    Assert.DoesNotContain(LevelRealColors.Error, colors);
    Assert.Equal(DebugAssetCatalog.EntityColor(DebugAssetCatalog.StandingLampKey), DebugAssetCatalog.EntityColor(DebugAssetCatalog.WallLampKey));
    Assert.Equal(LevelRealColors.Error, DebugAssetCatalog.EntityColor("debug.ent.unknown"));
    Assert.False(DebugAssetCatalog.IsKnownEntity("debug.ent.unknown"));
  }

  /// <summary>
  /// A facing tab is the entity's color at 40% brightness; carpet and spawn have none.
  /// </summary>
  [Fact]
  public void FacingTab_ColourAndPresence()
  {
    // Act
    Color tab = DebugAssetCatalog.FacingTabColor(DebugAssetCatalog.ChairKey);

    // Assert: 40% of orange (240, 140, 40); carpet and spawn have none.
    Assert.Equal(new Color(96, 56, 16), tab);
    Assert.False(DebugAssetCatalog.HasFacingTab(DebugAssetCatalog.CarpetKey));
    Assert.False(DebugAssetCatalog.HasFacingTab(DebugAssetCatalog.SpawnKey));
    Assert.True(DebugAssetCatalog.HasFacingTab(DebugAssetCatalog.PaintingKey));
  }

  /// <summary>
  /// The stacking keys (bookcase, book, vase) are known entities with their colors; carried items keep a facing tab.
  /// </summary>
  [Fact]
  public void StackingKeys_KnownWithColoursAndTabs()
  {
    // Act + Assert: Known, colored as listed; book and vase show their turn with a tab.
    Assert.True(DebugAssetCatalog.IsKnownEntity("debug.ent.bookcase") && DebugAssetCatalog.IsKnownEntity("debug.ent.book")
      && DebugAssetCatalog.IsKnownEntity("debug.ent.vase"), "A stacking key is unknown.");
    Assert.Equal(DebugAssetCatalog.BookcaseColor, DebugAssetCatalog.EntityColor(DebugAssetCatalog.BookcaseKey));
    Assert.Equal(DebugAssetCatalog.BookColor, DebugAssetCatalog.EntityColor(DebugAssetCatalog.BookKey));
    Assert.Equal(DebugAssetCatalog.VaseColor, DebugAssetCatalog.EntityColor(DebugAssetCatalog.VaseKey));
    Assert.True(DebugAssetCatalog.HasFacingTab(DebugAssetCatalog.BookKey) && DebugAssetCatalog.HasFacingTab(DebugAssetCatalog.VaseKey),
      "Book and vase need a facing tab.");
  }

  /// <summary>
  /// The small picture is a known entity with its own color and a facing tab; its key matches the library's placeholder
  /// (whose constant is internal).
  /// </summary>
  [Fact]
  public void PictureKey_KnownWithColourAndTab()
  {
    // Act + Assert: Known by the library's key, colored, with a tab.
    Assert.True(DebugAssetCatalog.IsKnownEntity("debug.ent.picture"), "The picture key is unknown.");
    Assert.Equal(DebugAssetCatalog.PictureColor, DebugAssetCatalog.EntityColor("debug.ent.picture"));
    Assert.True(DebugAssetCatalog.HasFacingTab("debug.ent.picture"));
  }

  /// <summary>
  /// The straight staircase and the ladder are feature pieces; other stair shapes and other keys are not.
  /// </summary>
  [Theory]
  [InlineData("debug.feat.stairs.straight", true)]
  [InlineData("debug.feat.ladder", true)]
  [InlineData("debug.feat.stairs.uturn", false)]
  [InlineData("debug.feat.stairs.spiral", false)]
  [InlineData("debug.ent.chair", false)]
  [InlineData("", false)]
  public void IsFeaturePiece_KnowsStraightStairsAndLadder(string key, bool expected)
  {
    // Act + Assert: Classification matches.
    Assert.True(DebugAssetCatalog.IsFeaturePiece(key) == expected, $"{key}: expected {expected}.");
  }

  /// <summary>
  /// Feature keys have their colors, only the staircase is stairs, and a null key throws.
  /// </summary>
  [Fact]
  public void FeaturePieces_ColoursStairsAndNull()
  {
    // Act + Assert: Colors, the stairs flag, the error color for others, null refused.
    Assert.Equal(DebugAssetCatalog.StairsColor, DebugAssetCatalog.FeatureColor(DebugAssetCatalog.StairsStraightKey));
    Assert.Equal(DebugAssetCatalog.LadderColor, DebugAssetCatalog.FeatureColor(DebugAssetCatalog.LadderKey));
    Assert.Equal(new Color(255, 0, 255), DebugAssetCatalog.FeatureColor("debug.feat.stairs.uturn"));
    Assert.True(DebugAssetCatalog.IsStairs(DebugAssetCatalog.StairsStraightKey) && !DebugAssetCatalog.IsStairs(DebugAssetCatalog.LadderKey),
      "Only the staircase key is stairs.");
    Assert.Throws<ArgumentNullException>(() => DebugAssetCatalog.IsFeaturePiece(null!));
  }

  /// <summary>
  /// Lamp keys map to their lamp kinds; other keys are not lamps.
  /// </summary>
  [Fact]
  public void LampKind_PerKey()
  {
    // Act + Assert: Each lamp's kind, none for the chair.
    Assert.Equal(EnLampKind.Standing, DebugAssetCatalog.LampKind(DebugAssetCatalog.StandingLampKey));
    Assert.Equal(EnLampKind.Ceiling, DebugAssetCatalog.LampKind(DebugAssetCatalog.CeilingLampKey));
    Assert.Equal(EnLampKind.Wall, DebugAssetCatalog.LampKind(DebugAssetCatalog.WallLampKey));
    Assert.Equal(EnLampKind.None, DebugAssetCatalog.LampKind(DebugAssetCatalog.ChairKey));
  }
}
