using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector2 = System.Numerics.Vector2;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="OpeningLayout"/>: whole doors on hand-made maps, looked at from the front, and single pieces
/// in their own frame.
/// </summary>
public sealed class OpeningLayoutTests
{
  /// <summary>Slack for rounding, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Cell of the test doors.</summary>
  private static readonly LilPoint Cell = new(2, 3, 1);

  /// <summary>A frame of 0.1, 0.2, 0.3 and 0.4 m (left, bottom, right, top) around a clear area of 1 × 2 m, 5 cm deep.</summary>
  private static readonly OpeningPieceData Frame =
    new(1, new ThmClear(1, 2), new LilInset(0.1f, 0.2f, 0.3f, 0.4f), -0.02f, 0.03f, null, EnOpeningEdges.None, null, TestCatalogs.Wood, null, false);

  /// <summary>Asserts the corners of some boxes, in order.</summary>
  private static void AssertBoxes((NumVector3 Min, NumVector3 Max)[] expected, IEnumerable<OpeningBox> actual)
  {
    OpeningBox[] boxes = actual.ToArray();
    Assert.True(expected.Length == boxes.Length, $"Expected {expected.Length} boxes, got {string.Join(", ", boxes.Select(box => box.ToString()))}");
    for (int index = 0; index < expected.Length; index++)
      Assert.True((expected[index].Min - boxes[index].Min).Length() < Tolerance && (expected[index].Max - boxes[index].Max).Length() < Tolerance,
                  $"Box {index} is {boxes[index].Min} to {boxes[index].Max}, not {expected[index].Min} to {expected[index].Max}.");
  }

  #region Whole doors

  /// <summary>
  /// All pieces of a door lie where they belong, in walls along every axis, facing either way, thin and thick. Measured as seen
  /// from the door's front: X to the right from the frame's left edge, Y out of the middle of the wall, Z up.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X, true, 0.2f)]
  [InlineData(EnDimension.X, false, 0.2f)]
  [InlineData(EnDimension.Y, true, 0.2f)]
  [InlineData(EnDimension.Y, false, 0.2f)]
  [InlineData(EnDimension.Z, true, 0.2f)]
  [InlineData(EnDimension.Z, false, 0.2f)]
  [InlineData(EnDimension.Y, false, 0.06f)]
  [InlineData(EnDimension.X, true, 0.9f)]
  public void TryLayout_Door_PiecesFitTogether(EnDimension axis, bool isTowardPlus, float thickness)
  {
    // Arrange
    var map = new OpeningMap();
    int[] pieces = map.AddOpening(TestCatalogs.DoorKey, Cell, axis, isTowardPlus, thickness).Pieces;
    NumQuaternion front = OpeningMap.RotationOf(axis, isTowardPlus, EnOpeningPlace.Front);
    NumVector3 right = NumVector3.Transform(NumVector3.UnitX, front), outward = NumVector3.Transform(NumVector3.UnitY, front), up = NumVector3.Transform(NumVector3.UnitZ, front);
    NumVector3 origin = new NumVector3(Cell.X, Cell.Y, Cell.Z) + (right.X + right.Y + right.Z > 0 ? NumVector3.Zero : -right);
    float half = thickness / 2;

    // Act
    (NumVector3 Min, NumVector3 Max)[][] boxes = pieces.Select(index =>
    {
      Assert.True(OpeningLayout.TryLayout(map.Map, map.Index(), index, map.AssetOf(index), out OpeningShape? shape, out string? problem), problem);
      return shape.Boxes.Select(box => FromFront(box.ToStride(map.Map.Pieces[index]))).ToArray();
    }).ToArray();

    // Assert: Front and back face are the same frame seen from the front, and the lining joins them.
    AssertFrame(boxes[0], half - 0.02f, half + 0.03f);
    AssertFrame(boxes[1], -half - 0.03f, -half + 0.02f);
    AssertFrame(boxes[2], -half, half);
    // Assert: The leaves fill the clear area at both surfaces, the bar lies across its middle.
    AssertOne(boxes[3], new NumVector3(0.1f, half - 0.01f, 0), new NumVector3(0.8f, half + 0.03f, 1.8f));
    AssertOne(boxes[4], new NumVector3(0.1f, -half - 0.03f, 0), new NumVector3(0.8f, -half + 0.01f, 1.8f));
    AssertOne(boxes[5], new NumVector3(0.1f, -0.02f, 0.85f), new NumVector3(0.8f, 0.02f, 0.95f));

    void AssertFrame((NumVector3 Min, NumVector3 Max)[] actual, float from, float to)
    {
      Assert.Equal(3, actual.Length);
      AssertHas(actual, new NumVector3(0, from, 0), new NumVector3(0.1f, to, 1.9f));
      AssertHas(actual, new NumVector3(0.8f, from, 0), new NumVector3(1, to, 1.9f));
      AssertHas(actual, new NumVector3(0.1f, from, 1.8f), new NumVector3(0.8f, to, 1.9f));
    }

    static void AssertOne((NumVector3 Min, NumVector3 Max)[] actual, NumVector3 min, NumVector3 max) => AssertHas([Assert.Single(actual)], min, max);

    static void AssertHas((NumVector3 Min, NumVector3 Max)[] actual, NumVector3 min, NumVector3 max) =>
      Assert.True(actual.Any(box => (box.Min - min).Length() < Tolerance && (box.Max - max).Length() < Tolerance), $"No box {min} to {max}, but {string.Join(", ", actual)}.");

    (NumVector3 Min, NumVector3 Max) FromFront(LevelBox box)
    {
      Vector3 reach = Vector3.Transform(box.Scale / 2.0f, box.Rotation);
      NumVector3 one = Turn(box.Center - reach), other = Turn(box.Center + reach);
      return (NumVector3.Min(one, other), NumVector3.Max(one, other));
    }

    // Stride (x, y, z) = library (x, z, -y).
    NumVector3 Turn(Vector3 point)
    {
      NumVector3 at = new NumVector3(point.X, -point.Z, point.Y) - origin;
      return new NumVector3(NumVector3.Dot(at, right), NumVector3.Dot(at, outward), NumVector3.Dot(at, up));
    }
  }

  /// <summary>
  /// Models and parts belong to openings whatever they were made for; a seam only when it was made for an opening.
  /// </summary>
  [Fact]
  public void IsOpeningPiece_KindsAndSources()
  {
    // Arrange
    LilPiece atOpening = new() { Source = new LilPieceSource(EnPieceSource.Opening, null, null, 1) }, elsewhere = new() { Source = new LilPieceSource(EnPieceSource.Cells, null, null, 0) };

    // Act + Assert
    foreach ((EnThmAssetKind kind, bool isAtOpening, bool isElsewhere) in new[]
             {
               (EnThmAssetKind.Opening, true, true), (EnThmAssetKind.OpeningPart, true, true), (EnThmAssetKind.Seam, true, false), (EnThmAssetKind.Dressing, false, false),
             })
    {
      var asset = new ThmAsset { Kind = kind };
      Assert.True(isAtOpening == OpeningLayout.IsOpeningPiece(atOpening, asset), $"{kind} at an opening.");
      Assert.True(isElsewhere == OpeningLayout.IsOpeningPiece(elsewhere, asset), $"{kind} elsewhere.");
    }
  }

  #endregion

  #region Single pieces

  /// <summary>
  /// A frame has jambs over its full height and sill and lintel between them, whose ends the jambs cover.
  /// </summary>
  [Fact]
  public void Layout_Frame_FourBoxesAroundTheClearArea()
  {
    // Act
    OpeningShape shape = OpeningLayout.Layout(Frame, NumVector3.One);

    // Assert
    AssertBoxes(
    [
      (new NumVector3(0, -0.02f, 0), new NumVector3(0.1f, 0.03f, 2.6f)), (new NumVector3(1.1f, -0.02f, 0), new NumVector3(1.4f, 0.03f, 2.6f)),
      (new NumVector3(0.1f, -0.02f, 0), new NumVector3(1.1f, 0.03f, 0.2f)), (new NumVector3(0.1f, -0.02f, 2.2f), new NumVector3(1.1f, 0.03f, 2.6f)),
    ], shape.Boxes);
    const EnPieceSides ends = EnPieceSides.MinX | EnPieceSides.MaxX;
    Assert.Equal([EnPieceSides.None, EnPieceSides.None, ends, ends], shape.Boxes.Select(box => box.Covered));
    Assert.All(shape.Boxes, box => Assert.Equal(TestCatalogs.Wood, box.Material));
    Assert.Null(shape.Glass);
  }

  /// <summary>
  /// An edge without a frame has no box, and the boxes beside it reach the edge with an open end.
  /// </summary>
  [Fact]
  public void Layout_PartialFrame_LeavesOutEdges()
  {
    // Act
    OpeningShape onlyTop = OpeningLayout.Layout(Frame with { Frame = new LilInset(0, 0, 0, 0.4f) }, NumVector3.One);
    OpeningShape leftAndTop = OpeningLayout.Layout(Frame with { Frame = new LilInset(0.1f, 0, 0, 0.4f) }, NumVector3.One);
    OpeningShape none = OpeningLayout.Layout(Frame with { Frame = default }, NumVector3.One);

    // Assert
    AssertBoxes([(new NumVector3(0, -0.02f, 2), new NumVector3(1, 0.03f, 2.4f))], onlyTop.Boxes);
    Assert.Equal(EnPieceSides.None, onlyTop.Boxes[0].Covered);
    AssertBoxes([(new NumVector3(0, -0.02f, 0), new NumVector3(0.1f, 0.03f, 2.4f)), (new NumVector3(0.1f, -0.02f, 2), new NumVector3(1.1f, 0.03f, 2.4f))], leftAndTop.Boxes);
    Assert.Equal(EnPieceSides.MinX, leftAndTop.Boxes[1].Covered);
    Assert.Empty(none.Boxes);
  }

  /// <summary>
  /// A part through the wall only has strips along the edges it closes, as wide as the frame there, or 1 cm where the frame has
  /// no width. Its depth is that of the wall, which is its scale.
  /// </summary>
  /// <param name="edge">The closed edge.</param>
  /// <param name="hasFrame">Whether the frame has a width.</param>
  /// <param name="fromX">Expected start in the plane of the wall.</param>
  /// <param name="fromZ">See <paramref name="fromX"/>.</param>
  /// <param name="toX">Expected end in the plane of the wall.</param>
  /// <param name="toZ">See <paramref name="toX"/>.</param>
  [Theory]
  [InlineData(EnOpeningEdges.MinU, true, 0, 0, 0.1f, 2.6f)]
  [InlineData(EnOpeningEdges.MaxU, true, 1.1f, 0, 1.4f, 2.6f)]
  [InlineData(EnOpeningEdges.MinV, true, 0, 0, 1.4f, 0.2f)]
  [InlineData(EnOpeningEdges.MaxV, true, 0, 2.2f, 1.4f, 2.6f)]
  [InlineData(EnOpeningEdges.MinU, false, 0, 0, 0.01f, 2)]
  [InlineData(EnOpeningEdges.MaxU, false, 0.99f, 0, 1, 2)]
  [InlineData(EnOpeningEdges.MinV, false, 0, 0, 1, 0.01f)]
  [InlineData(EnOpeningEdges.MaxV, false, 0, 1.99f, 1, 2)]
  public void Layout_ClosedEdge_IsAStripThroughTheWall(EnOpeningEdges edge, bool hasFrame, float fromX, float fromZ, float toX, float toZ)
  {
    // Arrange
    OpeningPieceData data = Frame with { Closes = edge, MinY = -0.5f, MaxY = 0.5f, Frame = hasFrame ? Frame.Frame : default };

    // Act
    OpeningShape shape = OpeningLayout.Layout(data, new NumVector3(1, 0.3f, 1));

    // Assert
    AssertBoxes([(new NumVector3(fromX, -0.15f, fromZ), new NumVector3(toX, 0.15f, toZ))], shape.Boxes);
  }

  /// <summary>
  /// A part through the wall that closes no edge is the whole frame.
  /// </summary>
  [Fact]
  public void Layout_ThroughWithoutEdges_IsTheFrame()
  {
    // Act
    OpeningShape shape = OpeningLayout.Layout(Frame with { MinY = -0.5f, MaxY = 0.5f }, new NumVector3(1, 0.3f, 1));

    // Assert
    Assert.Equal(4, shape.Boxes.Count);
    Assert.All(shape.Boxes, box => Assert.Equal((-0.15f, 0.15f), (box.Min.Y, box.Max.Y)));
  }

  /// <summary>
  /// A part with an anchor fills the clear area, with its pivot at that point of it.
  /// </summary>
  /// <param name="x">Anchor along the width.</param>
  /// <param name="z">Anchor along the height.</param>
  [Theory]
  [InlineData(0, 0)]
  [InlineData(1, 0)]
  [InlineData(0.5f, 0.5f)]
  [InlineData(0.25f, 1)]
  public void Layout_Anchor_ClearAreaAroundThePivot(float x, float z)
  {
    // Act
    OpeningShape shape = OpeningLayout.Layout(Frame with { Anchor = new NumVector2(x, z) }, NumVector3.One);

    // Assert
    AssertBoxes([(new NumVector3(-x, -0.02f, -2 * z), new NumVector3(1 - x, 0.03f, 2 - 2 * z))], shape.Boxes);
  }

  /// <summary>
  /// The asset's own box comes before everything else, and the piece's scale applies to it.
  /// </summary>
  [Fact]
  public void Layout_OwnBox_ComesFirst()
  {
    // Arrange
    var box = new PieceBox(new NumVector3(-0.1f, -0.5f, 0.2f), new NumVector3(0.3f, 0.5f, 0.4f));

    // Act
    OpeningShape shape = OpeningLayout.Layout(Frame with { Box = box, Anchor = NumVector2.Zero, Closes = EnOpeningEdges.MinU }, new NumVector3(1, 0.3f, 1));

    // Assert
    AssertBoxes([(new NumVector3(-0.1f, -0.15f, 0.2f), new NumVector3(0.3f, 0.15f, 0.4f))], shape.Boxes);
  }

  /// <summary>
  /// Glass fills the clear area in the middle of the frame's depth, also beside a box of the asset's own.
  /// </summary>
  /// <param name="hasBox">Whether the asset has a box.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Layout_Glass_FillsTheClearArea(bool hasBox)
  {
    // Act
    OpeningPieceData data = Frame with { Glass = TestCatalogs.Wallpaper, Box = hasBox ? new PieceBox(NumVector3.Zero, NumVector3.One) : null };
    OpeningShape shape = OpeningLayout.Layout(data, NumVector3.One);

    // Assert
    Assert.NotNull(shape.Glass);
    const float half = OpeningLayout.GlassThickness / 2;
    AssertBoxes([(new NumVector3(0.1f, 0.005f - half, 0.2f), new NumVector3(1.1f, 0.005f + half, 2.2f))], [shape.Glass]);
    Assert.Equal(TestCatalogs.Wallpaper, shape.Glass.Material);
    Assert.Equal(hasBox ? 1 : 4, shape.Boxes.Count);
  }

  #endregion

  #region Thresholds

  /// <summary>
  /// A threshold with two materials is split in the middle of the wall: the floor behind the door toward −Y, the one before it
  /// toward +Y. The halves cover each other there.
  /// </summary>
  [Fact]
  public void Layout_ThresholdBetweenFloors_IsSplit()
  {
    // Arrange
    var data = new ThresholdPieceData(1, new PieceBox(new NumVector3(0, -0.5f, 0), new NumVector3(1, 0.5f, 1)), TestCatalogs.Wood, TestCatalogs.Concrete);

    // Act
    OpeningShape shape = OpeningLayout.Layout(data, new NumVector3(0.9f, 0.4f, 0.1f));

    // Assert
    AssertBoxes([(new NumVector3(0, -0.2f, 0), new NumVector3(0.9f, 0, 0.1f)), (NumVector3.Zero, new NumVector3(0.9f, 0.2f, 0.1f))], shape.Boxes);
    Assert.Equal([(TestCatalogs.Wood, EnPieceSides.MaxY), (TestCatalogs.Concrete, EnPieceSides.MinY)], shape.Boxes.Select(box => (box.Material, box.Covered)));
  }

  /// <summary>
  /// A threshold is one box when both its materials are the same or its own box lies on one side of the middle.
  /// </summary>
  /// <param name="fromY">Start of its box across the wall.</param>
  /// <param name="toY">End of its box across the wall.</param>
  /// <param name="back">Its material behind the door; the other is concrete.</param>
  /// <param name="expected">Expected material.</param>
  [Theory]
  [InlineData(-0.5f, 0.5f, TestCatalogs.Concrete, TestCatalogs.Concrete)]
  [InlineData(-0.5f, 0.0f, TestCatalogs.Wood, TestCatalogs.Wood)]
  [InlineData(0.1f, 0.5f, TestCatalogs.Wood, TestCatalogs.Concrete)]
  public void Layout_ThresholdOfOneMaterial_IsOneBox(float fromY, float toY, string back, string expected)
  {
    // Act
    OpeningShape shape = OpeningLayout.Layout(new ThresholdPieceData(1, new PieceBox(new NumVector3(0, fromY, 0), new NumVector3(1, toY, 1)), back, TestCatalogs.Concrete), NumVector3.One);

    // Assert
    AssertBoxes([(new NumVector3(0, fromY, 0), new NumVector3(1, toY, 1))], shape.Boxes);
    Assert.Equal((expected, EnPieceSides.None), (shape.Boxes[0].Material, shape.Boxes[0].Covered));
  }

  #endregion
}
