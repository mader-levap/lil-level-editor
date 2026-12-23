using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="ShelfLayout"/>.
/// </summary>
public sealed class ShelfLayoutTests
{
  #region Helpers

  /// <summary>Tolerance for float comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Heights the bookcase's compartments stand at, meters (as in the library's placeholder).</summary>
  private static readonly float[] CompartmentFloors = [0.05f, 0.47f, 0.89f, 1.31f];

  /// <summary>Height of a bookcase compartment, meters.</summary>
  private const float CompartmentHeight = 0.4f;

  /// <summary>
  /// The placeholder's bookcase: 0.8 × 0.3 × 1.8 m, pivot at the bottom center, four compartments of
  /// 0.76 × 0.28 × 0.4 m, and its open top.
  /// </summary>
  private static EntityPieceData Bookcase => new(1, DebugAssetCatalog.BookcaseKey, new NumVector3(-0.4f, -0.15f, 0.0f), new NumVector3(0.4f, 0.15f, 1.8f),
  [
    .. CompartmentFloors.Select(floor => new LilEntitySurface(new NumVector3(-0.38f, -0.14f, floor), new NumVector3(0.38f, 0.14f, floor + CompartmentHeight))),
    new LilEntitySurface(new NumVector3(-0.4f, -0.15f, 1.8f), new NumVector3(0.4f, 0.15f, 1.8f)),
  ]);

  /// <summary>
  /// Library-frame bounds of a Stride box.
  /// </summary>
  private static (NumVector3 Min, NumVector3 Max) Bounds(LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    // Library (x, y, z) = Stride (x, −z, y), so the Stride z extremes swap.
    return (new NumVector3(bounds.Minimum.X, -bounds.Maximum.Z, bounds.Minimum.Y),
            new NumVector3(bounds.Maximum.X, -bounds.Minimum.Z, bounds.Maximum.Y));
  }

  /// <summary>Whether two boxes (min, max) overlap with more than <see cref="Tolerance"/> on every axis.</summary>
  private static bool Overlap((NumVector3 Min, NumVector3 Max) a, (NumVector3 Min, NumVector3 Max) b) =>
    a.Min.X < b.Max.X - Tolerance && b.Min.X < a.Max.X - Tolerance && a.Min.Y < b.Max.Y - Tolerance && b.Min.Y < a.Max.Y - Tolerance
    && a.Min.Z < b.Max.Z - Tolerance && b.Min.Z < a.Max.Z - Tolerance;

  /// <summary>Whether a box (min, max) lies inside another within <see cref="Tolerance"/>.</summary>
  private static bool Inside((NumVector3 Min, NumVector3 Max) inner, (NumVector3 Min, NumVector3 Max) outer) =>
    inner.Min.X >= outer.Min.X - Tolerance && inner.Min.Y >= outer.Min.Y - Tolerance && inner.Min.Z >= outer.Min.Z - Tolerance
    && inner.Max.X <= outer.Max.X + Tolerance && inner.Max.Y <= outer.Max.Y + Tolerance && inner.Max.Z <= outer.Max.Z + Tolerance;

  #endregion

  /// <summary>
  /// Only a type with a surface below its top is a shelf: not the table (top only), not a box without surfaces.
  /// </summary>
  [Fact]
  public void IsShelf_OnlyWithASurfaceBelowTheTop()
  {
    // Arrange: A table with its top as surface, and a vase without surfaces.
    var table = new EntityPieceData(2, DebugAssetCatalog.TableKey, new NumVector3(-0.8f, -0.4f, 0.0f), new NumVector3(0.8f, 0.4f, 0.75f),
      [new LilEntitySurface(new NumVector3(-0.8f, -0.4f, 0.75f), new NumVector3(0.8f, 0.4f, 0.75f))]);
    var vase = new EntityPieceData(3, DebugAssetCatalog.VaseKey, new NumVector3(-0.075f, -0.075f, 0.0f), new NumVector3(0.075f, 0.075f, 0.45f), []);

    // Act + Assert: Only the bookcase is a shelf; laying out the table as one is refused.
    Assert.True(ShelfLayout.IsShelf(Bookcase), "The bookcase is a shelf.");
    Assert.False(ShelfLayout.IsShelf(table), "A table is a plain box.");
    Assert.False(ShelfLayout.IsShelf(vase), "A box without surfaces is a plain box.");
    Assert.Throws<ArgumentException>(() => ShelfLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, table));
  }

  /// <summary>
  /// Only surfaces for the bottom rest face count: a type whose only inner surface is offered while it lies on its
  /// side is no shelf, and a bookcase with such an extra surface gets the same panels as without it.
  /// </summary>
  [Fact]
  public void SurfacesForOtherRestFaces_AreIgnored()
  {
    // Arrange: A crate whose only inner surface is for XMinus; the bookcase plus one XMinus surface inside it.
    var side = new LilEntitySurface(new NumVector3(-0.3f, -0.1f, 0.5f), new NumVector3(-0.3f, 0.1f, 0.9f), EnRestFaces.XMinus);
    var crate = new EntityPieceData(4, "test.crate", new NumVector3(-0.3f, -0.3f, 0.0f), new NumVector3(0.3f, 0.3f, 1.0f), [side]);
    EntityPieceData bookcase = Bookcase;
    EntityPieceData withSide = bookcase with { Surfaces = [.. bookcase.Surfaces, side] };

    // Act
    ShelfParts plain = ShelfLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, bookcase);
    ShelfParts extended = ShelfLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, withSide);

    // Assert: The crate is a plain box; the extra surface changes no panel.
    Assert.False(ShelfLayout.IsShelf(crate), "A side surface made the crate a shelf.");
    Assert.True(extended.Panels.SequenceEqual(plain.Panels), $"{extended.Panels.Count} panels with the side surface, {plain.Panels.Count} without.");
  }

  /// <summary>
  /// The bookcase gets a back, two sides and a board under each of its five surfaces, all inside its box; the back
  /// and sides stay out of every compartment, and each board's top is its surface.
  /// </summary>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(90.0f)]
  public void Layout_Bookcase_BackSidesAndBoards(float yawDegrees)
  {
    // Arrange: The bookcase at a pivot, turned about the vertical.
    var pivot = new NumVector3(3.0f, 4.0f, 1.0f);
    NumQuaternion rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathUtil.DegreesToRadians(yawDegrees));
    EntityPieceData data = Bookcase;

    // Act: The panels, back in the bookcase's local frame.
    ShelfParts shelf = ShelfLayout.Layout(pivot, rotation, data);
    NumQuaternion inverse = NumQuaternion.Inverse(rotation);
    var panels = shelf.Panels.Select(Bounds).Select(bounds =>
    {
      NumVector3 a = NumVector3.Transform(bounds.Min - pivot, inverse), b = NumVector3.Transform(bounds.Max - pivot, inverse);
      return (Min: NumVector3.Min(a, b), Max: NumVector3.Max(a, b));
    }).ToList();

    // Assert: 3 panels plus 5 boards, all inside the box.
    Assert.Equal(8, panels.Count);
    Assert.All(panels, panel => Assert.True(Inside(panel, (data.BoxMin, data.BoxMax)), $"Panel {panel.Min}..{panel.Max} leaves the box."));

    // Assert: Back 0.01 m thick and at full height, sides 0.02 m thick.
    Assert.True(MathF.Abs(panels[0].Max.Y - (-0.14f)) <= Tolerance && MathF.Abs(panels[0].Max.Z - 1.8f) <= Tolerance, $"Back {panels[0]}.");
    Assert.True(MathF.Abs(panels[1].Max.X - (-0.38f)) <= Tolerance && MathF.Abs(panels[2].Min.X - 0.38f) <= Tolerance, $"Sides {panels[1]}, {panels[2]}.");

    // Assert: Each board ends at its surface, 2 cm thick; back and sides never reach into a compartment.
    for (int index = 0; index < data.Surfaces.Count; index++)
    {
      (NumVector3 min, NumVector3 max) = panels[3 + index];
      float floor = data.Surfaces[index].Min.Z;
      Assert.True(MathF.Abs(max.Z - floor) <= Tolerance && MathF.Abs(max.Z - min.Z - ShelfLayout.BoardThickness) <= Tolerance,
        $"Board {index}: {min.Z}..{max.Z}, surface at {floor}.");
    }
    foreach (LilEntitySurface compartment in data.Surfaces.Where(surface => !surface.IsOpenAbove))
    {
      Assert.All(panels, panel => Assert.False(Overlap(panel, (compartment.Min, compartment.Max)),
        $"Panel {panel.Min}..{panel.Max} reaches into compartment {compartment.Min}..{compartment.Max}."));
    }
  }

  /// <summary>
  /// A shelf whose surfaces reach the box sides and back gets board-thick panels there, never empty ones; a surface on
  /// the box bottom gets no board.
  /// </summary>
  [Fact]
  public void Layout_NoGaps_BoardThickPanels_NoBoardOnTheBottom()
  {
    // Arrange: A 1 × 0.5 × 1 m case with a surface on its bottom and one at 0.5 m, both filling it in plan.
    var data = new EntityPieceData(1, "debug.ent.case", new NumVector3(-0.5f, -0.25f, 0.0f), new NumVector3(0.5f, 0.25f, 1.0f),
    [
      new LilEntitySurface(new NumVector3(-0.5f, -0.25f, 0.0f), new NumVector3(0.5f, 0.25f, 0.5f)),
      new LilEntitySurface(new NumVector3(-0.5f, -0.25f, 0.5f), new NumVector3(0.5f, 0.25f, 1.0f)),
    ]);

    // Act
    var panels = ShelfLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, data).Panels.Select(Bounds).ToList();

    // Assert: Back, two sides and one board (none on the bottom); back and sides are board-thick.
    Assert.Equal(4, panels.Count);
    Assert.True(MathF.Abs(panels[0].Max.Y - panels[0].Min.Y - ShelfLayout.BoardThickness) <= Tolerance, $"Back {panels[0]}.");
    Assert.True(MathF.Abs(panels[1].Max.X - panels[1].Min.X - ShelfLayout.BoardThickness) <= Tolerance
      && MathF.Abs(panels[2].Max.X - panels[2].Min.X - ShelfLayout.BoardThickness) <= Tolerance, $"Sides {panels[1]}, {panels[2]}.");
    Assert.True(MathF.Abs(panels[3].Max.Z - 0.5f) <= Tolerance, $"Board {panels[3]}.");
  }
}
