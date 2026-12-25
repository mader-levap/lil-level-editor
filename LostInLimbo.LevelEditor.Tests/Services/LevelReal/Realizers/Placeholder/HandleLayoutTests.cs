using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using NumVector2 = System.Numerics.Vector2;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Tests for <see cref="HandleLayout"/>, and for the handle in the editor's own catalog.
/// </summary>
public sealed class HandleLayoutTests
{
  /// <summary>Tolerance for lengths, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Asserts that a box has the given corners.</summary>
  private static void AssertBox(NumVector3 min, NumVector3 max, ShapeBox box) =>
    Assert.True(NumVector3.Distance(min, box.Min) < Tolerance && NumVector3.Distance(max, box.Max) < Tolerance, $"{box} instead of {min} to {max}.");

  /// <summary>
  /// Two levers as long as the box, and a bar between them at the end away from the hinges, wherever these are.
  /// </summary>
  /// <param name="minX">Start of the box; the hinges are at 0.</param>
  /// <param name="maxX">End of the box.</param>
  /// <param name="barMin">Expected start of the bar.</param>
  [Theory]
  [InlineData(0.6f, 0.72f, 0.69f)]
  [InlineData(-0.72f, -0.6f, -0.72f)]
  public void Layout_BarIsAwayFromTheHinges(float minX, float maxX, float barMin)
  {
    // Act
    PieceShape shape = HandleLayout.Layout(new PieceBox(new NumVector3(minX, -0.1f, 1), new NumVector3(maxX, 0.06f, 1.03f)), "brass");

    // Assert: The bar's ends lie against the levers.
    Assert.Equal(3, shape.Boxes.Count);
    AssertBox(new(barMin, -0.08f, 1), new(barMin + 0.03f, 0.04f, 1.03f), shape.Boxes[0]);
    AssertBox(new(minX, -0.1f, 1), new(maxX, -0.08f, 1.03f), shape.Boxes[1]);
    AssertBox(new(minX, 0.04f, 1), new(maxX, 0.06f, 1.03f), shape.Boxes[2]);
    Assert.Equal([EnPieceSides.MinY | EnPieceSides.MaxY, EnPieceSides.None, EnPieceSides.None], shape.Boxes.Select(box => box.Covered));
    Assert.All(shape.Boxes, box => Assert.Equal("brass", box.Material));
  }

  /// <summary>
  /// A very shallow or narrow handle still has a bar, and nothing is inside out.
  /// </summary>
  [Fact]
  public void Layout_TinyBox_StaysInside()
  {
    // Act
    var (min, max) = (new NumVector3(0.5f, 0, 1), new NumVector3(0.51f, 0.01f, 1.2f));
    PieceShape shape = HandleLayout.Layout(new PieceBox(min, max), "");

    // Assert
    Assert.All(shape.Boxes, box => Assert.True(box.Min.X < box.Max.X && box.Min.Y < box.Max.Y && box.Min.Z < box.Max.Z
                                               && box.Min.X >= min.X - Tolerance && box.Max.X <= max.X + Tolerance, $"{box}"));
  }

  /// <summary>
  /// In the editor's own catalog the door has a handle that swings with its leaf: the same place, the pivot at the hinges, both
  /// movable. It goes through the leaf, sticks out on both sides and is within the leaf otherwise.
  /// </summary>
  [Fact]
  public void OwnCatalog_HandleFitsTheLeaf()
  {
    // Arrange
    IReadOnlyDictionary<string, ThmAsset> assets = CatalogFiles.Load(CatalogFiles.ResolveFolder()).Catalog!.Assets.Assets;
    ThmAsset leaf = assets["debug.geo.door.leaf"], handle = assets["debug.geo.door.handle"];

    // Act
    ThmOpeningComponent[] parts = assets["debug.geo.door"].Components.Where(component => component.Moves).ToArray();

    // Assert: The parts are placed alike.
    Assert.Equal(["debug.geo.door.leaf", "debug.geo.door.handle"], parts.Select(part => part.Asset));
    Assert.Equal(parts[0] with { Asset = parts[1].Asset }, parts[1]);
    Assert.Equal(NumVector2.Zero, parts[1].Anchor);

    // Assert: The boxes fit each other, and the depth is that of the box.
    Assert.True(HandleLayout.IsHandle(handle) && !HandleLayout.IsHandle(leaf), "Only the handle has the tag.");
    (NumVector3 leafMin, NumVector3 leafMax, NumVector3 min, NumVector3 max) = (leaf.BoxMin!.Value, leaf.BoxMax!.Value, handle.BoxMin!.Value, handle.BoxMax!.Value);
    Assert.True(min.X > leafMin.X && max.X < leafMax.X && min.Z > leafMin.Z && max.Z < leafMax.Z, $"{min} to {max} isn't on the leaf.");
    Assert.True(min.Y < leafMin.Y - HandleLayout.LeverDepth && max.Y > leafMax.Y + HandleLayout.LeverDepth, $"{min} to {max} doesn't stick out of the leaf.");
    Assert.Equal(max.Y - min.Y, handle.Depth!.Value, Tolerance);
  }
}
