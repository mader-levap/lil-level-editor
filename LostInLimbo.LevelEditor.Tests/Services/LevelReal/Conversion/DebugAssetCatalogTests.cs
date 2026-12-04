using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="DebugAssetCatalog"/>.
/// </summary>
public sealed class DebugAssetCatalogTests
{
  /// <summary>
  /// Walls and slabs are face pieces; other keys are not.
  /// </summary>
  [Theory]
  [InlineData("debug.geo.wall", true)]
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
    Assert.Equal(DebugAssetCatalog.ErrorColor, DebugAssetCatalog.FrameColor("debug.geo.wall"));
    Assert.True(DebugAssetCatalog.HasGlass("debug.geo.window"));
    Assert.False(DebugAssetCatalog.HasGlass("debug.geo.door"));
    Assert.NotEqual(DebugAssetCatalog.DoorFrameColor, DebugAssetCatalog.ThresholdColor);
    Assert.Equal(DebugAssetCatalog.ThresholdColor, DebugAssetCatalog.SillColor("debug.geo.door"));
    Assert.Equal(DebugAssetCatalog.WindowFrameColor, DebugAssetCatalog.SillColor("debug.geo.window"));
    Assert.Equal(DebugAssetCatalog.ErrorColor, DebugAssetCatalog.SillColor("debug.geo.wall"));
  }
}
