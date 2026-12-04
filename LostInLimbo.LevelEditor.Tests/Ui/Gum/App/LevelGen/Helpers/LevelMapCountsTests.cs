using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Headless tests for <see cref="LevelMapCounts"/>.
/// </summary>
public sealed class LevelMapCountsTests
{
  /// <summary>
  /// No map gives empty counts.
  /// </summary>
  [Fact]
  public void Of_NullMap_IsEmpty()
  {
    // Act + Assert: Empty counts.
    Assert.Equal(LevelMapCounts.Empty, LevelMapCounts.Of(null));
  }

  /// <summary>
  /// Faces with a boundary are counted on every side of the bounds, including the max sides, which belong
  /// to cells just past the bounds.
  /// </summary>
  [Fact]
  public void Of_ClosedBox_CountsAllBoundaryFaces()
  {
    // Arrange: A 2 × 1 × 1 cell box closed on all sides: 2 end walls, 4 long walls, 2 floors, 2 ceilings.
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceId = editor.AddSpace();
    ushort wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = 0.1f });
    editor.FillCells(spaceId, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 1, 1)), LilCell.Solid(0));
    LilFaceRef[] closed =
    [
      new(new LilPoint(0, 0, 0), EnDimension.X), new(new LilPoint(2, 0, 0), EnDimension.X),
      new(new LilPoint(0, 0, 0), EnDimension.Y), new(new LilPoint(1, 0, 0), EnDimension.Y),
      new(new LilPoint(0, 1, 0), EnDimension.Y), new(new LilPoint(1, 1, 0), EnDimension.Y),
      new(new LilPoint(0, 0, 0), EnDimension.Z), new(new LilPoint(1, 0, 0), EnDimension.Z),
      new(new LilPoint(0, 0, 1), EnDimension.Z), new(new LilPoint(1, 0, 1), EnDimension.Z),
    ];
    foreach (LilFaceRef face in closed) editor.SetFace(spaceId, face, new LilFace(wall, 0, 0, 0));

    // Act
    LevelMapCounts counts = LevelMapCounts.Of(map);

    // Assert: All 10 faces; no openings, no pieces.
    Assert.Equal(new LevelMapCounts(10, 0, 0, 0), counts);
  }
}
