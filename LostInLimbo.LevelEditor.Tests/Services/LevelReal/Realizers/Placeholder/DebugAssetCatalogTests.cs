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
  /// Walls (thin and thick) and slabs are face pieces; other keys are not.
  /// </summary>
  [Theory]
  [InlineData("debug.geo.wall", true)]
  [InlineData("debug.geo.wall.thick", true)]
  [InlineData("debug.geo.slab", true)]
  [InlineData("debug.geo.door", false)]
  [InlineData("", false)]
  public void IsFacePiece_KnowsWallsAndSlabs(string key, bool expected)
  {
    // Act + Assert: Classification matches.
    Assert.Equal(expected, DebugAssetCatalog.IsFacePiece(key));
  }

  /// <summary>
  /// Every known finish has its own colour.
  /// </summary>
  [Fact]
  public void FinishColor_KnownKeys_HaveTheirColours()
  {
    // Act + Assert: Each finish maps to its colour.
    Assert.Equal(DebugAssetCatalog.WallpaperColor, DebugAssetCatalog.FinishColor("debug.fin.wallpaper"));
    Assert.Equal(DebugAssetCatalog.CeilingColor, DebugAssetCatalog.FinishColor("debug.fin.ceiling"));
    Assert.Equal(DebugAssetCatalog.WoodFloorColor, DebugAssetCatalog.FinishColor("debug.fin.floor.wood"));
    Assert.Equal(DebugAssetCatalog.RoofColor, DebugAssetCatalog.FinishColor("debug.fin.roof"));
    Assert.Equal(DebugAssetCatalog.FacadeColor, DebugAssetCatalog.FinishColor("debug.fin.facade"));
    Assert.Equal(DebugAssetCatalog.FundamentColor, DebugAssetCatalog.FinishColor("debug.fin.fundament"));
  }

  /// <summary>
  /// No finish is grey; an unknown finish is the error colour.
  /// </summary>
  [Fact]
  public void FinishColor_NoneAndUnknown_GreyAndMagenta()
  {
    // Act + Assert: Missing finish is grey, unknown is magenta.
    Assert.Equal(DebugAssetCatalog.NoFinishColor, DebugAssetCatalog.FinishColor(null));
    Assert.Equal(DebugAssetCatalog.NoFinishColor, DebugAssetCatalog.FinishColor(string.Empty));
    Assert.Equal(new Color(255, 0, 255), DebugAssetCatalog.FinishColor("debug.fin.unknown"));
  }

  /// <summary>
  /// A custom finish with a <c>#rrggbb</c> colour is drawn in that colour, in either letter case.
  /// </summary>
  [Theory]
  [InlineData("#c3cad3", 195, 202, 211)]
  [InlineData("#C3CAD3", 195, 202, 211)]
  [InlineData("#000000", 0, 0, 0)]
  [InlineData("#ffffff", 255, 255, 255)]
  public void FinishColor_CustomHexColour_IsThatColour(string hex, int red, int green, int blue)
  {
    // Act + Assert: The custom key's colour, opaque.
    Assert.Equal(new Color((byte)red, (byte)green, (byte)blue), DebugAssetCatalog.FinishColor(DebugAssetCatalog.CustomFinishPrefix + hex));
  }

  /// <summary>
  /// A custom finish without exactly <c>#rrggbb</c> after the prefix is the error colour.
  /// </summary>
  [Theory]
  [InlineData("debug.fin.custom.")]
  [InlineData("debug.fin.custom.#abc")]
  [InlineData("debug.fin.custom.#c3cad3ff")]
  [InlineData("debug.fin.custom.c3cad3")]
  [InlineData("debug.fin.custom.0c3cad3")]
  [InlineData("debug.fin.custom.#c3cad")]
  [InlineData("debug.fin.custom.#g3cad3")]
  [InlineData("debug.fin.custom. #c3cad3")]
  [InlineData("debug.fin.custom.#c3cad3 ")]
  [InlineData("debug.fin.custom.#+3cad3")]
  [InlineData("debug.fin.custom.#c3-ad3")]
  [InlineData("debug.fin.customx#c3cad3")]
  [InlineData("debug.fin.custom#c3cad3")]
  public void FinishColor_CustomWithoutHexColour_IsMagenta(string key)
  {
    // Act + Assert: Anything but a valid colour is an error.
    Assert.Equal(LevelRealColors.Error, DebugAssetCatalog.FinishColor(key));
  }

  /// <summary>
  /// Doors and windows are opening pieces with their frame colours; only windows have glass.
  /// </summary>
  [Fact]
  public void OpeningPieces_KeysColoursAndGlass()
  {
    // Act + Assert: Classification, frame colours, glass.
    Assert.True(DebugAssetCatalog.IsOpeningPiece("debug.geo.door"));
    Assert.True(DebugAssetCatalog.IsOpeningPiece("debug.geo.window"));
    Assert.False(DebugAssetCatalog.IsOpeningPiece("debug.geo.wall"));
    Assert.Equal(DebugAssetCatalog.DoorFrameColor, DebugAssetCatalog.FrameColor("debug.geo.door"));
    Assert.Equal(DebugAssetCatalog.WindowFrameColor, DebugAssetCatalog.FrameColor("debug.geo.window"));
    Assert.Equal(LevelRealColors.Error, DebugAssetCatalog.FrameColor("debug.geo.wall"));
    Assert.True(DebugAssetCatalog.HasGlass("debug.geo.window"));
    Assert.False(DebugAssetCatalog.HasGlass("debug.geo.door"));
    Assert.NotEqual(DebugAssetCatalog.DoorFrameColor, DebugAssetCatalog.ThresholdColor);
    Assert.Equal(DebugAssetCatalog.ThresholdColor, DebugAssetCatalog.SillColor("debug.geo.door"));
    Assert.Equal(DebugAssetCatalog.WindowFrameColor, DebugAssetCatalog.SillColor("debug.geo.window"));
    Assert.Equal(LevelRealColors.Error, DebugAssetCatalog.SillColor("debug.geo.wall"));
  }

  /// <summary>
  /// Both filler keys are fillers; only the three-finish one needs the per-axis cube; other keys are no fillers.
  /// </summary>
  [Fact]
  public void FillerPieces_Classification()
  {
    // Act + Assert: Classification.
    Assert.True(DebugAssetCatalog.IsFillerPiece("debug.geo.filler"));
    Assert.True(DebugAssetCatalog.IsFillerPiece("debug.geo.filler3"));
    Assert.False(DebugAssetCatalog.IsFillerPiece("debug.geo.wall"));
    Assert.False(DebugAssetCatalog.IsThreeFinishFiller("debug.geo.filler"));
    Assert.True(DebugAssetCatalog.IsThreeFinishFiller("debug.geo.filler3"));
    Assert.False(DebugAssetCatalog.IsOpeningPiece("debug.geo.filler"));
    Assert.False(DebugAssetCatalog.IsFacePiece("debug.geo.filler"));
  }

  /// <summary>
  /// Parts of a wide window are windows like a lone one: opening pieces with glass and the window frame colour.
  /// </summary>
  [Theory]
  [InlineData("debug.geo.window.left")]
  [InlineData("debug.geo.window.middle")]
  [InlineData("debug.geo.window.right")]
  public void OpeningPieces_WindowParts_AreWindows(string key)
  {
    // Act + Assert: Classified, glazed and coloured as a window.
    Assert.True(DebugAssetCatalog.IsOpeningPiece(key));
    Assert.True(DebugAssetCatalog.HasGlass(key));
    Assert.Equal(DebugAssetCatalog.WindowFrameColor, DebugAssetCatalog.FrameColor(key));
    Assert.Equal(DebugAssetCatalog.WindowFrameColor, DebugAssetCatalog.SillColor(key));
  }

  /// <summary>
  /// Joined sides follow the key: left part at max U, right part at min U, middle part at both; others none.
  /// </summary>
  [Theory]
  [InlineData("debug.geo.window.left", EnJoinedSides.MaxU)]
  [InlineData("debug.geo.window.middle", EnJoinedSides.MinU | EnJoinedSides.MaxU)]
  [InlineData("debug.geo.window.right", EnJoinedSides.MinU)]
  [InlineData("debug.geo.window", EnJoinedSides.None)]
  [InlineData("debug.geo.door", EnJoinedSides.None)]
  [InlineData("debug.geo.wall", EnJoinedSides.None)]
  public void JoinedSides_PerKey(string key, EnJoinedSides expected)
  {
    // Act + Assert: Sides decoded from the key.
    Assert.Equal(expected, DebugAssetCatalog.JoinedSides(key));
  }

  /// <summary>
  /// Entity colours: every distinct kind of entity has its own colour; lamps share one; unknown is magenta.
  /// </summary>
  [Fact]
  public void EntityColor_DistinctPerKind()
  {
    // Arrange: One key per colour-carrying kind.
    string[] keys =
    [
      DebugAssetCatalog.SpawnKey, DebugAssetCatalog.StandingLampKey, DebugAssetCatalog.ChairKey, DebugAssetCatalog.TableKey,
      DebugAssetCatalog.WardrobeKey, DebugAssetCatalog.CarpetKey, DebugAssetCatalog.PaintingKey, DebugAssetCatalog.WallClockKey,
      DebugAssetCatalog.BookcaseKey, DebugAssetCatalog.BookKey, DebugAssetCatalog.VaseKey, DebugAssetCatalog.PictureKey,
    ];

    // Act
    var colors = keys.Select(DebugAssetCatalog.EntityColor).ToList();

    // Assert: Pairwise distinct and not the error colour; lamps share; unknown is magenta.
    Assert.Equal(colors.Count, colors.Distinct().Count());
    Assert.DoesNotContain(LevelRealColors.Error, colors);
    Assert.Equal(DebugAssetCatalog.EntityColor(DebugAssetCatalog.StandingLampKey), DebugAssetCatalog.EntityColor(DebugAssetCatalog.WallLampKey));
    Assert.Equal(LevelRealColors.Error, DebugAssetCatalog.EntityColor("debug.ent.unknown"));
    Assert.False(DebugAssetCatalog.IsKnownEntity("debug.ent.unknown"));
  }

  /// <summary>
  /// A facing tab is the entity's colour at 40% brightness; carpet and spawn have none.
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
  /// The stacking keys (bookcase, book, vase) are known entities with their colours; carried items keep a facing tab.
  /// </summary>
  [Fact]
  public void StackingKeys_KnownWithColoursAndTabs()
  {
    // Act + Assert: Known, coloured as listed; book and vase show their turn with a tab.
    Assert.True(DebugAssetCatalog.IsKnownEntity("debug.ent.bookcase") && DebugAssetCatalog.IsKnownEntity("debug.ent.book")
      && DebugAssetCatalog.IsKnownEntity("debug.ent.vase"), "A stacking key is unknown.");
    Assert.Equal(DebugAssetCatalog.BookcaseColor, DebugAssetCatalog.EntityColor(DebugAssetCatalog.BookcaseKey));
    Assert.Equal(DebugAssetCatalog.BookColor, DebugAssetCatalog.EntityColor(DebugAssetCatalog.BookKey));
    Assert.Equal(DebugAssetCatalog.VaseColor, DebugAssetCatalog.EntityColor(DebugAssetCatalog.VaseKey));
    Assert.True(DebugAssetCatalog.HasFacingTab(DebugAssetCatalog.BookKey) && DebugAssetCatalog.HasFacingTab(DebugAssetCatalog.VaseKey),
      "Book and vase need a facing tab.");
  }

  /// <summary>
  /// The small picture (UNDERTAKING_03a G1) is a known entity with its own colour and a facing tab; its key matches the
  /// library's placeholder (whose constant is internal).
  /// </summary>
  [Fact]
  public void PictureKey_KnownWithColourAndTab()
  {
    // Act + Assert: Known by the library's key, coloured, with a tab.
    Assert.True(DebugAssetCatalog.IsKnownEntity("debug.ent.picture"), "The picture key is unknown.");
    Assert.Equal(DebugAssetCatalog.PictureColor, DebugAssetCatalog.EntityColor("debug.ent.picture"));
    Assert.True(DebugAssetCatalog.HasFacingTab("debug.ent.picture"));
  }

  /// <summary>
  /// The thick wall key (UNDERTAKING_03a G1) matches the library's placeholder boundary type key.
  /// </summary>
  [Fact]
  public void ThickWallKey_MatchesLibrary()
  {
    // Act + Assert: Same text as the library's PlaceholderRoom.ThickWallKey.
    Assert.Equal("debug.geo.wall.thick", DebugAssetCatalog.ThickWallKey);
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
  /// Feature keys have their colours, only the staircase is stairs, and a null key throws.
  /// </summary>
  [Fact]
  public void FeaturePieces_ColoursStairsAndNull()
  {
    // Act + Assert: Colours, the stairs flag, the error colour for others, null refused.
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
    // Act + Assert
    Assert.Equal(EnLampKind.Standing, DebugAssetCatalog.LampKind(DebugAssetCatalog.StandingLampKey));
    Assert.Equal(EnLampKind.Ceiling, DebugAssetCatalog.LampKind(DebugAssetCatalog.CeilingLampKey));
    Assert.Equal(EnLampKind.Wall, DebugAssetCatalog.LampKind(DebugAssetCatalog.WallLampKey));
    Assert.Equal(EnLampKind.None, DebugAssetCatalog.LampKind(DebugAssetCatalog.ChairKey));
  }
}
