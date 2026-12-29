using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="OpeningPieceIndex"/> on hand-made maps.
/// </summary>
public sealed class OpeningPieceIndexTests
{
  /// <summary>Map of the test openings.</summary>
  private readonly OpeningMap _map = new();

  /// <summary>Asserts that every part of an opening is found as the component it was made from; the pieces are in the order of the components.</summary>
  private void AssertFound(string modelKey, int[] pieces)
  {
    ThmAsset expected = _map.Catalog.Assets.Assets[modelKey];
    OpeningPieceIndex index = _map.Index();
    for (int number = 1; number < pieces.Length; number++)
    {
      Assert.True(index.TryFind(_map.Map, pieces[number], out ThmAsset? model, out ThmOpeningComponent? component, out string? problem), problem);
      Assert.Same(expected, model);
      Assert.Same(expected.Components[number - 1], component);
    }
  }

  /// <summary>
  /// Every part finds its component, also the second of two equal leaves, and also when another door has the same asset.
  /// </summary>
  [Fact]
  public void TryFind_TwoEqualDoors_FindsEachComponent()
  {
    // Arrange
    int[] first = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Pieces, second = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(2, 0, 0)).Pieces;

    // Act + Assert
    AssertFound(TestCatalogs.DoorKey, first);
    AssertFound(TestCatalogs.DoorKey, second);
  }

  /// <summary>
  /// A door at the edge of a chunk has pieces in two chunks; its parts still find each other.
  /// </summary>
  [Fact]
  public void TryFind_DoorOnAChunkBorder_FindsEachComponent()
  {
    // Arrange: From x = 15 to 16.
    int[] pieces = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(15, 0, 0)).Pieces;
    Assert.True(PieceGrouping.Group(_map.Map.Pieces).Count > 1, "All pieces lie in one chunk.");

    // Act + Assert
    AssertFound(TestCatalogs.DoorKey, pieces);
  }

  /// <summary>
  /// The asset of the piece counts, not the one the opening names: a joined or mirrored window is drawn with another one, and
  /// an opening may leave the choice to the theme.
  /// </summary>
  /// <param name="named">Asset the opening names.</param>
  /// <param name="drawn">Asset it is drawn with.</param>
  [Theory]
  [InlineData(TestCatalogs.WindowKey, TestCatalogs.WindowLeftKey)]
  [InlineData(TestCatalogs.WindowKey, TestCatalogs.WindowMirroredKey)]
  [InlineData(null, TestCatalogs.WindowKey)]
  public void TryFind_DrawnWithAnotherAsset_FindsItsComponents(string? named, string drawn) =>
    AssertFound(drawn, _map.AddOpening(drawn, new LilPoint(0, 0, 0), named: named).Pieces);

  /// <summary>
  /// The own model may also come after its parts.
  /// </summary>
  [Fact]
  public void TryFind_ModelAfterItsParts_IsFound()
  {
    // Arrange
    int opening = _map.AddBareOpening(new LilPoint(0, 0, 0));
    int part = _map.AddPiece(opening, TestCatalogs.LiningKey, NumVector3.Zero), model = _map.AddPiece(opening, TestCatalogs.DoorKey, NumVector3.Zero);

    // Act + Assert
    AssertFoundLining(part);
    Assert.NotEqual(part, model);

    void AssertFoundLining(int piece)
    {
      Assert.True(_map.Index().TryFind(_map.Map, piece, out _, out ThmOpeningComponent? component, out string? problem), problem);
      Assert.Equal(TestCatalogs.LiningKey, component.Asset);
    }
  }

  /// <summary>
  /// A leaf drawn as another asset than the component's own one belongs to the component in whose place it stands, whichever of
  /// the leaves differ. A map made by hand may have its pieces in any order.
  /// </summary>
  /// <param name="parts">Assets of the parts, in the order of their pieces.</param>
  /// <param name="expected">Numbers of the components they belong to.</param>
  [Theory]
  [InlineData(new[] { TestCatalogs.LiningKey, TestCatalogs.LeafKey, TestCatalogs.LeafKey }, new[] { 0, 1, 2 })]
  [InlineData(new[] { TestCatalogs.LiningKey, TestCatalogs.GlassLeafKey, TestCatalogs.LeafKey }, new[] { 0, 1, 2 })]
  [InlineData(new[] { TestCatalogs.LiningKey, TestCatalogs.LeafKey, TestCatalogs.GlassLeafKey }, new[] { 0, 1, 2 })]
  [InlineData(new[] { TestCatalogs.LiningKey, TestCatalogs.GlassLeafKey, TestCatalogs.GlassLeafKey }, new[] { 0, 1, 2 })]
  [InlineData(new[] { TestCatalogs.GlassLeafKey, TestCatalogs.LeafKey, TestCatalogs.LiningKey }, new[] { 1, 2, 0 })]
  [InlineData(new[] { TestCatalogs.LeafKey, TestCatalogs.LiningKey, TestCatalogs.GlassLeafKey }, new[] { 1, 0, 2 })]
  public void TryFind_PartsWithAlternatives_FindsEachComponent(string[] parts, int[] expected)
  {
    // Arrange: The door's own model comes last, so its components are known only after all parts.
    int opening = _map.AddBareOpening(new LilPoint(0, 0, 0));
    int[] pieces = parts.Select(part => _map.AddPiece(opening, part, NumVector3.Zero)).ToArray();
    _map.AddPiece(opening, TestCatalogs.ChoiceDoorKey, NumVector3.Zero);
    ThmAsset door = _map.Catalog.Assets.Assets[TestCatalogs.ChoiceDoorKey];
    OpeningPieceIndex index = _map.Index();

    for (int number = 0; number < pieces.Length; number++)
    {
      // Act
      bool ok = index.TryFind(_map.Map, pieces[number], out ThmAsset? model, out ThmOpeningComponent? component, out string? problem);

      // Assert: The component itself, not one that looks like it.
      Assert.True(ok, problem);
      Assert.Same(door, model);
      Assert.Same(door.Components[expected[number]], component);
    }
  }

  /// <summary>
  /// A door has only as many leaves as components, whichever assets they are drawn with.
  /// </summary>
  [Fact]
  public void TryFind_MoreAlternativesThanComponents_ReportsProblem()
  {
    // Arrange
    int opening = _map.AddOpening(TestCatalogs.ChoiceDoorKey, new LilPoint(0, 0, 0)).Id;
    int third = _map.AddPiece(opening, TestCatalogs.GlassLeafKey, NumVector3.Zero);

    // Act
    bool ok = _map.Index().TryFind(_map.Map, third, out _, out _, out string? problem);

    // Assert
    Assert.False(ok);
    Assert.Contains("no such component", problem);
  }

  /// <summary>
  /// A part is refused when its opening has no model, when the model doesn't list it or has fewer of them, and when the world
  /// has no catalog.
  /// </summary>
  [Fact]
  public void TryFind_NothingToBelongTo_ReportsProblem()
  {
    // Arrange: A part alone, beside a sound door; a part of another opening; a third leaf where the door has two.
    int opening = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Id, bare = _map.AddBareOpening(new LilPoint(2, 0, 0));
    int alone = _map.AddPiece(bare, TestCatalogs.LiningKey, NumVector3.Zero);
    int foreign = _map.AddPiece(opening, TestCatalogs.BlindKey, NumVector3.Zero), third = _map.AddPiece(opening, TestCatalogs.LeafKey, NumVector3.Zero);

    foreach ((OpeningPieceIndex index, int piece, string expected) in new[]
             {
               (_map.Index(), alone, "own model"), (_map.Index(), foreign, "no such component"), (_map.Index(), third, "no such component"),
               (new OpeningPieceIndex(_map.Map, null), 1, "own model"),
             })
    {
      // Act
      bool ok = index.TryFind(_map.Map, piece, out ThmAsset? model, out ThmOpeningComponent? component, out string? problem);

      // Assert
      Assert.False(ok, $"Piece {piece} was found.");
      Assert.Null(model);
      Assert.Null(component);
      Assert.Contains(expected, problem);
    }
  }
}
