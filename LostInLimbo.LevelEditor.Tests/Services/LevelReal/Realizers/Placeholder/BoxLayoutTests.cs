using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="BoxLayout"/>: which parts are leaves and handles of doors, seams, dressings and features. Doors and windows are otherwise covered by
/// <see cref="OpeningLayoutTests"/>.
/// </summary>
public sealed class BoxLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Lays out a piece of a map.</summary>
  private static PieceShape Layout(OpeningMap map, int index)
  {
    Assert.True(BoxLayout.TryLayout(map.Map, map.Index(), index, map.AssetOf(index), out PieceShape? shape, out string? problem), problem);
    return shape;
  }

  #region Door leaves

  /// <summary>
  /// The leaves of a door are its movable parts, on the front as on the back. Its frame, its lining and a fixed part aren't.
  /// </summary>
  [Fact]
  public void TryLayout_Doorway_MovablePartsAreLeaves()
  {
    // Arrange: A door with two leaves and a fixed bar.
    var map = new OpeningMap();
    int[] pieces = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway).Pieces;

    // Act
    var leaves = pieces.Where(index => Layout(map, index).IsDoorLeaf).ToArray();

    // Assert: The two leaves only.
    Assert.Equal(new[] { TestCatalogs.LeafKey, TestCatalogs.LeafKey }, leaves.Select(map.KeyOf));
    Assert.Equal([pieces[3], pieces[4]], leaves);
  }

  /// <summary>
  /// What moves in any other opening isn't a door's leaf.
  /// </summary>
  [Theory]
  [InlineData(EnOpeningKind.Hole)]
  [InlineData(EnOpeningKind.Window)]
  [InlineData(EnOpeningKind.Hatch)]
  public void TryLayout_OtherOpening_HasNoLeaves(EnOpeningKind kind)
  {
    // Arrange
    var map = new OpeningMap();
    EnDimension axis = kind == EnOpeningKind.Hatch ? EnDimension.Z : EnDimension.Y;
    int[] pieces = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), axis, kind: kind).Pieces;

    // Act + Assert
    Assert.All(pieces, index => Assert.False(Layout(map, index).IsDoorLeaf, $"{map.KeyOf(index)} is a leaf."));
  }

  /// <summary>
  /// A movable part with a box of its own is a leaf where that box is. A movable frame is none.
  /// </summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void TryLayout_MovablePart_IsALeafWhenItFillsABox(bool hasBox)
  {
    // Arrange: The first leaf loses its anchor, for which it must stand where no other frame is, and may get a box.
    var map = new OpeningMap();
    int[] pieces = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway).Pieces;
    (NumVector3 min, NumVector3 max) = (new(0, -0.035f, 0), new(0.7f, 0.005f, 1.8f));
    ThmAsset door = map.Catalog.Assets.Assets[TestCatalogs.DoorKey], leaf = map.Catalog.Assets.Assets[TestCatalogs.LeafKey];
    door = door with { Components = door.Components.Select((component, index) => index == 2 ? component with { Place = EnOpeningPlace.Middle, Anchor = null } : component).ToArray() };
    if (hasBox) leaf = leaf with { BoxMin = min, BoxMax = max };
    var assets = new Dictionary<string, ThmAsset>(map.Catalog.Assets.Assets) { [TestCatalogs.DoorKey] = door, [TestCatalogs.LeafKey] = leaf };
    ThmCatalog catalog = ThmCatalog.Create(map.Catalog.Assets with { Assets = assets }, map.Catalog.Degeneration, []);

    // Act
    Assert.True(BoxLayout.TryLayout(map.Map, new OpeningPieceIndex(map.Map, catalog), pieces[3], leaf, out PieceShape? shape, out string? problem), problem);

    // Assert
    Assert.Equal(hasBox, shape.IsDoorLeaf);
    if (hasBox) Assert.Equal((min, max), (Assert.Single(shape.Boxes).Min, shape.Boxes[0].Max));
  }

  /// <summary>
  /// A movable part with the tag of handles is laid out as one, at its box, and is no leaf. Without a box it can't be drawn.
  /// </summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void TryLayout_TaggedPart_IsAHandle(bool hasBox)
  {
    // Arrange: The first leaf becomes a handle.
    var map = new OpeningMap();
    int[] pieces = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway).Pieces;
    var box = new PieceBox(new NumVector3(0.6f, -0.1f, 1), new NumVector3(0.7f, 0.1f, 1.03f));
    ThmAsset handle = map.Catalog.Assets.Assets[TestCatalogs.LeafKey] with { Tags = [HandleLayout.Tag], BoxMin = hasBox ? box.Min : null, BoxMax = hasBox ? box.Max : null };

    // Act
    bool isDrawn = BoxLayout.TryLayout(map.Map, map.Index(), pieces[3], handle, out PieceShape? shape, out string? problem);

    // Assert
    Assert.Equal(hasBox, isDrawn);
    if (!hasBox)
    {
      Assert.Contains("needs a box", problem);
      return;
    }
    Assert.False(shape!.IsDoorLeaf, "A handle is no leaf.");
    Assert.Equal(HandleLayout.Layout(box, shape.Boxes[0].Material).Boxes, shape.Boxes);
  }

  #endregion

  #region Seams

  /// <summary>
  /// A threshold with two materials is split in the middle of the wall: the floor behind the door toward −Y, the one before it
  /// toward +Y. The halves cover each other there.
  /// </summary>
  [Fact]
  public void Layout_ThresholdBetweenFloors_IsSplit()
  {
    // Act
    PieceShape shape = BoxLayout.Layout(new SeamPieceData(new PieceBox(new NumVector3(0, -0.2f, 0), new NumVector3(0.9f, 0.2f, 0.1f)), EnDimension.Y, TestCatalogs.Wood, TestCatalogs.Concrete));

    // Assert
    Assert.Equal([new ShapeBox(TestCatalogs.Wood, new NumVector3(0, -0.2f, 0), new NumVector3(0.9f, 0, 0.1f), EnPieceSides.MaxY),
                  new ShapeBox(TestCatalogs.Concrete, NumVector3.Zero, new NumVector3(0.9f, 0.2f, 0.1f), EnPieceSides.MinY)], shape.Boxes);
  }

  /// <summary>
  /// A seam along an edge is split at the edge; its underside lies on the surface.
  /// </summary>
  [Fact]
  public void Layout_SeamBetweenMaterials_IsSplitAtTheEdge()
  {
    // Act
    PieceShape shape = BoxLayout.Layout(new SeamPieceData(new PieceBox(new NumVector3(0, 0, -0.04f), new NumVector3(2, 0.02f, 0.06f)), EnDimension.Z, TestCatalogs.Wood, TestCatalogs.Concrete));

    // Assert
    Assert.Equal([new ShapeBox(TestCatalogs.Wood, new NumVector3(0, 0, -0.04f), new NumVector3(2, 0.02f, 0), EnPieceSides.MinY | EnPieceSides.MaxZ),
                  new ShapeBox(TestCatalogs.Concrete, NumVector3.Zero, new NumVector3(2, 0.02f, 0.06f), EnPieceSides.MinY | EnPieceSides.MinZ)], shape.Boxes);
  }

  /// <summary>
  /// A seam is one box when both its materials are the same or its box lies on one side of the middle.
  /// </summary>
  /// <param name="across">Threshold (Y), or seam along an edge (Z).</param>
  /// <param name="from">Start of its box across.</param>
  /// <param name="to">End of its box across.</param>
  /// <param name="first">Its material toward minus; the other is concrete.</param>
  /// <param name="expected">Expected material.</param>
  [Theory]
  [InlineData(EnDimension.Y, -0.5f, 0.5f, TestCatalogs.Concrete, TestCatalogs.Concrete)]
  [InlineData(EnDimension.Y, -0.5f, 0.0f, TestCatalogs.Wood, TestCatalogs.Wood)]
  [InlineData(EnDimension.Y, 0.1f, 0.5f, TestCatalogs.Wood, TestCatalogs.Concrete)]
  [InlineData(EnDimension.Z, -0.5f, 0.5f, TestCatalogs.Concrete, TestCatalogs.Concrete)]
  [InlineData(EnDimension.Z, -0.5f, 0.0f, TestCatalogs.Wood, TestCatalogs.Wood)]
  [InlineData(EnDimension.Z, 0.0f, 0.5f, TestCatalogs.Wood, TestCatalogs.Concrete)]
  public void Layout_SeamOfOneMaterial_IsOneBox(EnDimension across, float from, float to, string first, string expected)
  {
    // Arrange
    PieceBox box = across == EnDimension.Y ? new PieceBox(new NumVector3(0, from, 0), new NumVector3(1, to, 1)) : new PieceBox(new NumVector3(0, 0, from), new NumVector3(1, 1, to));

    // Act
    PieceShape shape = BoxLayout.Layout(new SeamPieceData(box, across, first, TestCatalogs.Concrete));

    // Assert
    Assert.Equal([new ShapeBox(expected, box.Min, box.Max, across == EnDimension.Y ? EnPieceSides.None : EnPieceSides.MinY)], shape.Boxes);
  }

  /// <summary>
  /// The underside of a strip that floats above its surface can be seen.
  /// </summary>
  [Fact]
  public void Layout_FloatingSeam_ShowsItsUnderside()
  {
    // Act
    PieceShape shape = BoxLayout.Layout(new SeamPieceData(new PieceBox(new NumVector3(0, 0.1f, -0.1f), new NumVector3(1, 0.2f, 0.1f)), EnDimension.Z, "", ""));

    // Assert
    Assert.Equal(EnPieceSides.None, Assert.Single(shape.Boxes).Covered);
  }

  /// <summary>
  /// On a surface of any direction, a seam lies on that surface, along its edge, with each material on its own side.
  /// </summary>
  /// <param name="surface">Axis of the surface's normal.</param>
  /// <param name="isTowardPlus">Whether the surface looks toward plus.</param>
  [Theory]
  [InlineData(EnDimension.X, true)]
  [InlineData(EnDimension.X, false)]
  [InlineData(EnDimension.Y, true)]
  [InlineData(EnDimension.Y, false)]
  [InlineData(EnDimension.Z, true)]
  [InlineData(EnDimension.Z, false)]
  public void TryLayout_SeamOnAnySurface_HasEachMaterialOnItsSide(EnDimension surface, bool isTowardPlus)
  {
    // Arrange: An edge 2 m long from (3, 4, 5). Local X, Y and Z of the piece are the edge, the surface's normal and the way across.
    NumQuaternion rotation = OpeningMap.RotationOf(surface, isTowardPlus, EnOpeningPlace.Front);
    var position = new NumVector3(3, 4, 5);
    var map = new OpeningMap();
    int index = map.AddPiece(map.AddBareOpening(new LilPoint(0, 0, 0)), TestCatalogs.SeamKey, position, rotation, new NumVector3(2, 1, 1), (TestCatalogs.Wood, TestCatalogs.Concrete));
    map.Map.Pieces[index].Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(default), null, 0);
    NumVector3 along = NumVector3.Transform(NumVector3.UnitX, rotation), normal = NumVector3.Transform(NumVector3.UnitY, rotation), across = NumVector3.Transform(NumVector3.UnitZ, rotation);

    // Act
    PieceShape shape = Layout(map, index);

    // Assert: The middle of each half.
    Assert.Equal([TestCatalogs.Wood, TestCatalogs.Concrete], shape.Boxes.Select(box => box.Material));
    foreach ((ShapeBox box, float side) in shape.Boxes.Zip([-0.02f, 0.03f]))
    {
      Vector3 expected = LevelCoordinates.ToStridePosition(position + along + normal * 0.01f + across * side), actual = box.ToStride(map.Map.Pieces[index]).Center;
      Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"{box.Material} at {actual} instead of {expected}.");
    }
  }

  #endregion

  #region Dressings and features

  /// <summary>
  /// A dressing is one box, and it stands out farther than the frame and the closed leaves of its door, or they would hide it.
  /// </summary>
  [Fact]
  public void TryLayout_Dressing_StandsBeforeTheClosedDoor()
  {
    // Arrange: Piece 0 is the frame and piece 3 a leaf, both on the front like the lock.
    var map = new OpeningMap();
    (int opening, int[] pieces) = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0));
    int index = map.AddPiece(opening, TestCatalogs.LockKey, NumVector3.Zero);

    // Act
    ShapeBox dressing = Assert.Single(Layout(map, index).Boxes);

    // Assert
    float before = new[] { pieces[0], pieces[3] }.SelectMany(piece => Layout(map, piece).Boxes).Max(box => box.Max.Y);
    Assert.True(dressing.Max.Y > before + 0.01f, $"The dressing reaches {dressing.Max.Y}, the door {before}.");
    Assert.Equal((TestCatalogs.Wood, EnPieceSides.None), (dressing.Material, dressing.Covered));
  }

  /// <summary>
  /// Without a shape of its own, a feature is the box of its asset at the piece's scale.
  /// </summary>
  [Fact]
  public void TryLayout_Feature_IsItsBox()
  {
    // Arrange: The ramp's asset for a feature; its scale is (2, 1, 2).
    var catalog = TestCatalogs.Surfaces();
    LilMap map = FeaturePieceReaderTests.BuildMap().Editor.Map;
    map.Pieces[0].Scale = new NumVector3(2, 1, 2);

    // Act
    bool ok = BoxLayout.TryLayout(map, new OpeningPieceIndex(map, catalog), 0, catalog.Assets.Assets[TestCatalogs.RampKey], out PieceShape? shape, out string? problem);

    // Assert
    Assert.True(ok, problem);
    Assert.Equal([new ShapeBox(TestCatalogs.Wood, NumVector3.Zero, new NumVector3(4, 4, 1))], shape!.Boxes);
  }

  #endregion

  /// <summary>
  /// Panels and entities aren't laid out here.
  /// </summary>
  /// <param name="key">Asset.</param>
  [Theory]
  [InlineData(TestCatalogs.PanelKey)]
  [InlineData(TestCatalogs.ChairKey)]
  public void TryLayout_OtherKind_Throws(string key)
  {
    // Arrange
    var map = new OpeningMap();
    int index = map.AddPiece(map.AddBareOpening(new LilPoint(0, 0, 0)), key, NumVector3.Zero);

    // Act + Assert
    Assert.False(BoxLayout.IsMadeOfBoxes(map.AssetOf(index).Kind), "Claimed to be made of boxes.");
    Assert.Throws<ArgumentException>(() => BoxLayout.TryLayout(map.Map, map.Index(), index, map.AssetOf(index), out _, out _));
  }
}
