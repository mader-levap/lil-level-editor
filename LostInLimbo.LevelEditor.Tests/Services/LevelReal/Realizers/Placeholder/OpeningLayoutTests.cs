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
  private static void AssertBoxes((NumVector3 Min, NumVector3 Max)[] expected, IEnumerable<ShapeBox> actual)
  {
    ShapeBox[] boxes = actual.ToArray();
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
      Assert.True(BoxLayout.TryLayout(map.Map, map.Index(), index, map.AssetOf(index), out PieceShape? shape, out string? problem), problem);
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

  #endregion

  #region Single pieces

  /// <summary>
  /// A frame has jambs over its full height and sill and lintel between them, whose ends the jambs cover.
  /// </summary>
  [Fact]
  public void Layout_Frame_FourBoxesAroundTheClearArea()
  {
    // Act
    PieceShape shape = OpeningLayout.Layout(Frame, NumVector3.One);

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
  /// The sides of a frame that reaches the floor go on below the outline; its top stays, and it still has no box at the bottom.
  /// </summary>
  [Fact]
  public void Layout_FrameWithDrop_OnlyItsSidesGoOnBelow()
  {
    // Act
    PieceShape shape = OpeningLayout.Layout(Frame with { Frame = new LilInset(0.1f, 0, 0.3f, 0.4f), Drop = 0.05f }, new NumVector3(1, 1, 2));

    // Assert
    AssertBoxes(
    [
      (new NumVector3(0, -0.02f, -0.1f), new NumVector3(0.1f, 0.03f, 4.8f)), (new NumVector3(1.1f, -0.02f, -0.1f), new NumVector3(1.4f, 0.03f, 4.8f)),
      (new NumVector3(0.1f, -0.02f, 4), new NumVector3(1.1f, 0.03f, 4.8f)),
    ], shape.Boxes);
  }

  /// <summary>
  /// An edge without a frame has no box, and the boxes beside it reach the edge with an open end.
  /// </summary>
  [Fact]
  public void Layout_PartialFrame_LeavesOutEdges()
  {
    // Act
    PieceShape onlyTop = OpeningLayout.Layout(Frame with { Frame = new LilInset(0, 0, 0, 0.4f) }, NumVector3.One);
    PieceShape leftAndTop = OpeningLayout.Layout(Frame with { Frame = new LilInset(0.1f, 0, 0, 0.4f) }, NumVector3.One);
    PieceShape none = OpeningLayout.Layout(Frame with { Frame = default }, NumVector3.One);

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
    PieceShape shape = OpeningLayout.Layout(data, new NumVector3(1, 0.3f, 1));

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
    PieceShape shape = OpeningLayout.Layout(Frame with { MinY = -0.5f, MaxY = 0.5f }, new NumVector3(1, 0.3f, 1));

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
    PieceShape shape = OpeningLayout.Layout(Frame with { Anchor = new NumVector2(x, z) }, NumVector3.One);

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
    PieceShape shape = OpeningLayout.Layout(Frame with { Box = box, Anchor = NumVector2.Zero, Closes = EnOpeningEdges.MinU }, new NumVector3(1, 0.3f, 1));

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
    PieceShape shape = OpeningLayout.Layout(data, NumVector3.One);

    // Assert
    Assert.NotNull(shape.Glass);
    const float half = OpeningLayout.GlassThickness / 2;
    AssertBoxes([(new NumVector3(0.1f, 0.005f - half, 0.2f), new NumVector3(1.1f, 0.005f + half, 2.2f))], [shape.Glass]);
    Assert.Equal(TestCatalogs.Wallpaper, shape.Glass.Material);
    Assert.Equal(hasBox ? 1 : 4, shape.Boxes.Count);
  }

  /// <summary>
  /// A part with glass is a frame around a pane, not a solid box, whether its size comes from its box or from the clear area. The
  /// pane lies in the middle of its depth and reaches a little into the frame. On a small part the frame gets narrower.
  /// </summary>
  /// <param name="hasBox">Whether the asset has a box; the clear area is as large.</param>
  /// <param name="height">Its height, meters.</param>
  /// <param name="frame">Expected width of the frame.</param>
  [Theory]
  [InlineData(true, 2.0f, OpeningLayout.SashWidth)]
  [InlineData(false, 2.0f, OpeningLayout.SashWidth)]
  [InlineData(true, 0.12f, 0.03f)]
  public void Layout_GlazedPart_IsAFrameAroundAPane(bool hasBox, float height, float frame)
  {
    // Arrange: Its hinge is at the lower left.
    OpeningPieceData data = Frame with
    {
      Clear = new ThmClear(1, height), Anchor = NumVector2.Zero, IsPart = true, Glass = TestCatalogs.Wallpaper,
      Box = hasBox ? new PieceBox(new NumVector3(0, -0.02f, 0), new NumVector3(1, 0.03f, height)) : null,
    };

    // Act
    PieceShape shape = OpeningLayout.Layout(data, NumVector3.One);

    // Assert: The sides over the full height, the lower and the upper bar between them.
    AssertBoxes(
    [
      (new NumVector3(0, -0.02f, 0), new NumVector3(frame, 0.03f, height)),
      (new NumVector3(1 - frame, -0.02f, 0), new NumVector3(1, 0.03f, height)),
      (new NumVector3(frame, -0.02f, 0), new NumVector3(1 - frame, 0.03f, frame)),
      (new NumVector3(frame, -0.02f, height - frame), new NumVector3(1 - frame, 0.03f, height)),
    ], shape.Boxes);
    Assert.NotNull(shape.Glass);
    const float half = OpeningLayout.GlassThickness / 2, inset = OpeningLayout.PaneInset;
    AssertBoxes([(new NumVector3(inset, 0.005f - half, inset), new NumVector3(1 - inset, 0.005f + half, height - inset))], [shape.Glass]);
  }

  /// <summary>
  /// The pane is placed the same whether it hangs on its piece's entity or stands in the level, so it moves along with a casement.
  /// </summary>
  /// <param name="scale">Scale of the piece along the wall's normal.</param>
  [Theory]
  [InlineData(1.0f)]
  [InlineData(0.3f)]
  public void ShapeBox_OnThePiece_IsWhereItIsInTheLevel(float scale)
  {
    // Arrange
    var piece = new LilPiece
    {
      Position = new NumVector3(1, 2, 3), Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.7f), Scale = new NumVector3(1, scale, 1),
    };
    var box = new ShapeBox(TestCatalogs.Wallpaper, new NumVector3(0.1f, 0.01f, 0.2f), new NumVector3(0.6f, 0.03f, 0.9f));
    static Matrix Transform(Vector3 position, Quaternion rotation, Vector3 size) => Matrix.Scaling(size) * Matrix.RotationQuaternion(rotation) * Matrix.Translation(position);

    // Act
    LevelBox onPiece = box.ToStrideOn(piece), inLevel = box.ToStride(piece);

    // Assert: The same corners.
    Matrix entity = Transform(LevelCoordinates.ToStridePosition(piece.Position), LevelCoordinates.ToStrideRotation(piece.Rotation), LevelCoordinates.ToStrideScale(piece.Scale));
    Matrix actual = Transform(onPiece.Center, onPiece.Rotation, onPiece.Scale) * entity, expected = Transform(inLevel.Center, inLevel.Rotation, inLevel.Scale);
    foreach (Vector3 corner in new[] { new Vector3(-0.5f), new Vector3(0.5f), new Vector3(0.5f, -0.5f, 0.5f) })
      Assert.True((Vector3.TransformCoordinate(corner, actual) - Vector3.TransformCoordinate(corner, expected)).Length() < Tolerance, $"Corner {corner} is elsewhere.");
  }

  /// <summary>
  /// A sill that goes through the wall starts in its middle, where the frame hides it, and ends in front of the back, however
  /// thick the wall is.
  /// </summary>
  /// <param name="thickness">Thickness of the wall, meters.</param>
  [Theory]
  [InlineData(0.2f)]
  [InlineData(0.3f)]
  [InlineData(0.5f)]
  public void TryLayout_SillThroughTheWall_FollowsItsThickness(float thickness)
  {
    // Arrange: The front looks toward −Y, so the back of the wall is at half its thickness.
    var map = new OpeningMap();
    int sill = map.AddOpening(TestCatalogs.CasementWindowKey, new LilPoint(0, 0, 0), thickness: thickness, kind: EnOpeningKind.Window).Pieces[2];

    // Act
    Assert.True(BoxLayout.TryLayout(map.Map, map.Index(), sill, map.AssetOf(sill), out PieceShape? shape, out string? problem), problem);

    // Assert
    LevelBox box = Assert.Single(shape.Boxes).ToStride(map.Map.Pieces[sill]);
    float middle = LevelCoordinates.ToLevelPosition(box.Center).Y, half = box.Scale.Z / 2;
    Assert.Equal(0.0f, middle - half, Tolerance);
    Assert.Equal(0.6f * thickness, middle + half, Tolerance);
  }

  #endregion
}
