using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="OpeningPieceReader"/> on maps built with the library's map editor.
/// </summary>
public sealed class OpeningPieceReaderTests
{
  /// <summary>Thickness of the test wall.</summary>
  private const float Thickness = 0.2f;

  /// <summary>The door's rect: 1 × 2 faces on plane y = 0, from (0, 0) in U/V.</summary>
  private static readonly LilFaceRect DoorRect = new(EnDimension.Y, 0, 0, 0, 1, 2);

  /// <summary>The door's inset: 0.1 m jambs and lintel, 0.05 m threshold.</summary>
  private static readonly LilInset DoorInset = new(0.1f, 0.05f, 0.1f, 0.1f);

  /// <summary>How far the door's frame stands out of the wall, meters.</summary>
  private const float DoorProtrusion = 0.03f;

  /// <summary>
  /// Builds a map with a wall, a door cut into it and the door's piece.
  /// </summary>
  /// <returns>The map and the opening id.</returns>
  internal static (LilMap Map, int OpeningId) BuildMap()
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceId = editor.AddSpace();
    ushort wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "test.wall",
      Kind = EnBoundaryKind.Wall,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight,
      Thickness = Thickness,
    });

    // Openings must lie within the space's bounds: mark the cells behind the wall as in use.
    editor.FillCells(spaceId, new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 2)), LilCell.Solid(0));
    editor.FillFaces(spaceId, DoorRect, new LilFace(wall, 0, 0, 0));
    int openingId = editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = spaceId,
      Rect = DoorRect,
      Kind = EnOpeningKind.Doorway,
      Inset = DoorInset,
      FrameProtrusion = DoorProtrusion,
    });
    editor.AddPiece(new LilPieceSpec
    {
      Key = DebugAssetCatalog.DoorKey,
      SpaceId = spaceId,
      Position = NumVector3.Zero,
      Rotation = NumQuaternion.Identity,
      Scale = new NumVector3(1, 1, 2),
      Source = new LilPieceSource(EnPieceSource.Opening, null, null, openingId),
    });
    return (map, openingId);
  }

  /// <summary>
  /// A sound opening piece yields its opening's id, kind, size, depth, inset and frame protrusion.
  /// </summary>
  [Fact]
  public void TryRead_SoundPiece_ReadsOpening()
  {
    // Arrange
    (LilMap map, int openingId) = BuildMap();

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Everything read, no problem. The next test checks the finishes.
    Assert.True(ok, problem);
    Assert.Equal(new OpeningPieceData(openingId, EnOpeningKind.Doorway, 1.0f, 2.0f, Thickness, DoorInset, DoorProtrusion, data!.Finishes), data);
  }

  /// <summary>
  /// The finishes of every face the opening cuts are read, by side; a side without one takes the other's.
  /// </summary>
  [Fact]
  public void TryRead_SoundPiece_ReadsTheFinishesOfItsFaces()
  {
    // Arrange: Lower face with two finishes, upper one with side B only.
    (LilMap map, int openingId) = BuildMap();
    var editor = new LevelMapEditor(map, 1L);
    ushort facade = editor.AddFinish("test.facade"), wallpaper = editor.AddFinish("test.wallpaper");
    SetFinishes(editor, openingId, 0, facade, wallpaper);
    SetFinishes(editor, openingId, 1, 0, wallpaper);

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: The rect, the finishes of both faces, and none beyond the rect.
    Assert.True(ok, problem);
    OpeningFinishes finishes = data!.Finishes;
    Assert.Equal((EnDimension.Y, 1, 2, 0.0f, 0.0f), (finishes.Axis, finishes.SizeU, finishes.SizeV, finishes.OffsetU, finishes.OffsetV));
    Assert.Equal(("test.facade", "test.wallpaper"), (finishes.KeyAt(EnFaceSide.A, 0, 0), finishes.KeyAt(EnFaceSide.B, 0, 0)));
    Assert.Equal(("test.wallpaper", "test.wallpaper"), (finishes.KeyAt(EnFaceSide.A, 0, 1), finishes.KeyAt(EnFaceSide.B, 0, 1)));
    Assert.Throws<ArgumentOutOfRangeException>(() => finishes.KeyAt(EnFaceSide.A, 1, 0));
  }

  /// <summary>
  /// A finish that isn't in the map's table is reported.
  /// </summary>
  [Fact]
  public void TryRead_UnknownFinish_ReportsProblem()
  {
    // Arrange: The finish goes away after it was used.
    (LilMap map, int openingId) = BuildMap();
    var editor = new LevelMapEditor(map, 1L);
    SetFinishes(editor, openingId, 1, 0, editor.AddFinish("test.wallpaper"));
    map.Finishes.RemoveAt(map.Finishes.Count - 1);

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("finish", problem);
  }

  /// <summary>Sets the finishes of one face of the door.</summary>
  private static void SetFinishes(LevelMapEditor editor, int openingId, int row, ushort finishA, ushort finishB)
  {
    int spaceId = editor.Map.Openings[openingId - 1].SpaceId;
    LilFaceRef face = DoorRect.GetFace(0, row);
    editor.SetFace(spaceId, face, editor.Map.Spaces[spaceId - 1].GetFace(face) with { FinishA = finishA, FinishB = finishB });
  }

  /// <summary>
  /// A piece pointing at an unknown opening is reported.
  /// </summary>
  [Fact]
  public void TryRead_UnknownOpening_ReportsProblem()
  {
    // Arrange
    (LilMap map, _) = BuildMap();
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Opening, null, null, 99);

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("opening 99", problem);
  }

  /// <summary>
  /// A piece whose source is not an opening is reported.
  /// </summary>
  [Fact]
  public void TryRead_NotAnOpeningSource_ReportsProblem()
  {
    // Arrange
    (LilMap map, _) = BuildMap();
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(DoorRect.GetFace(0, 0)), 0);

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Contains("not an opening", problem);
  }

  /// <summary>
  /// A boundary type with a zero, negative or non-finite thickness is reported, not handed to the layout (which would
  /// throw).
  /// </summary>
  /// <param name="thickness">Corrupt thickness.</param>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(-0.1f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void TryRead_BadThickness_ReportsProblem(float thickness)
  {
    // Arrange: Corrupt every boundary type's thickness after the map was built.
    (LilMap map, _) = BuildMap();
    foreach (LilBoundaryType type in map.BoundaryTypes) type.Thickness = thickness;

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("thickness", problem);
  }

  /// <summary>
  /// A frame protrusion outside the library's range (a corrupt map) is reported, not handed to the layout.
  /// </summary>
  /// <param name="protrusion">Corrupt protrusion.</param>
  [Theory]
  [InlineData(-0.01f)]
  [InlineData(0.5f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void TryRead_BadFrameProtrusion_ReportsProblem(float protrusion)
  {
    // Arrange: Corrupt the value after the map was built.
    (LilMap map, int openingId) = BuildMap();
    map.Openings[openingId - 1].FrameProtrusion = protrusion;

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("frame protrusion", problem);
  }

  /// <summary>
  /// Both ends of the valid range are read: a flush frame, and one just under the limit.
  /// </summary>
  /// <param name="protrusion">Valid protrusion.</param>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(0.499f)]
  public void TryRead_FrameProtrusionInRange_IsRead(float protrusion)
  {
    // Arrange
    (LilMap map, int openingId) = BuildMap();
    map.Openings[openingId - 1].FrameProtrusion = protrusion;

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Read as it is.
    Assert.True(ok, problem);
    Assert.Equal(protrusion, data!.FrameProtrusion);
  }

  /// <summary>Tolerance of rebased margins and sizes, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>
  /// Builds the door map, then gives the opening a rect-relative inset and moves and scales its piece as the library
  /// does after trimming.
  /// </summary>
  private static LilMap TrimmedDoor(LilInset inset, NumVector3 position, NumVector3 scale)
  {
    (LilMap map, int openingId) = BuildMap();
    map.Openings[openingId - 1].Inset = inset;
    map.Pieces[0].Position = position;
    map.Pieces[0].Scale = scale;
    return map;
  }

  /// <summary>Asserts every margin of an inset within <see cref="Tolerance"/>.</summary>
  private static void AssertInset(LilInset expected, LilInset actual)
  {
    Assert.Equal(expected.MinU, actual.MinU, Tolerance);
    Assert.Equal(expected.MinV, actual.MinV, Tolerance);
    Assert.Equal(expected.MaxU, actual.MaxU, Tolerance);
    Assert.Equal(expected.MaxV, actual.MaxV, Tolerance);
  }

  /// <summary>
  /// A piece trimmed 0.25 m at min U (a corner by a 0.5 m wall) reads the piece's width, and the inset that reaches
  /// past the trim is rebased onto the piece.
  /// </summary>
  [Fact]
  public void TryRead_PieceTrimmedAtMinU_ReadsItsWidthAndRebasesTheInset()
  {
    // Arrange: Inset 0.35 m at min U (0.25 trim + 0.1 frame); piece from U 0.25, 0.75 m wide.
    LilMap map = TrimmedDoor(new LilInset(0.35f, 0.05f, 0.1f, 0.1f), new NumVector3(0.25f, 0, 0), new NumVector3(0.75f, 1, 2));

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: The piece's size; a 0.1 m jamb on the trimmed side, the other margins unchanged.
    Assert.True(ok, problem);
    Assert.Equal(0.75f, data!.Width, Tolerance);
    Assert.Equal(2.0f, data.Height, Tolerance);
    AssertInset(new LilInset(0.1f, 0.05f, 0.1f, 0.1f), data.Inset);
  }

  /// <summary>
  /// A rect-relative margin the trim swallows becomes 0 on the piece (a hand-made map with a short inset).
  /// </summary>
  [Fact]
  public void TryRead_MarginSmallerThanTheTrim_ClampsToZero()
  {
    // Arrange: 0.05 m at max U under a 0.25 m trim there.
    LilMap map = TrimmedDoor(new LilInset(0.1f, 0.05f, 0.05f, 0.1f), NumVector3.Zero, new NumVector3(0.75f, 1, 2));

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: No jamb at max U.
    Assert.True(ok, problem);
    AssertInset(new LilInset(0.1f, 0.05f, 0.0f, 0.1f), data!.Inset);
  }

  /// <summary>
  /// A piece trimmed on V (raised by a slab below, cut by one above) is rebased on V too.
  /// </summary>
  [Fact]
  public void TryRead_PieceTrimmedOnV_RebasesBottomAndTop()
  {
    // Arrange: Piece raised 0.2 m and cut 0.3 m at the top (1.5 m tall); inset 0.25 at the bottom, 0.4 at the top.
    LilMap map = TrimmedDoor(new LilInset(0.1f, 0.25f, 0.1f, 0.4f), new NumVector3(0, 0, 0.2f), new NumVector3(1, 1, 1.5f));

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: 1.5 m tall; 0.05 m at the bottom, 0.1 m at the top. The piece starts 0.2 m above its first face.
    Assert.True(ok, problem);
    Assert.Equal(0.2f, data!.Finishes.OffsetV, Tolerance);
    Assert.Equal(1.5f, data!.Height, Tolerance);
    AssertInset(new LilInset(0.1f, 0.05f, 0.1f, 0.1f), data.Inset);
  }

  /// <summary>
  /// A piece reaching outside its rect, or one with a zero scale, is reported, not drawn.
  /// </summary>
  /// <param name="x">Piece position along U.</param>
  /// <param name="width">Piece scale along U.</param>
  /// <param name="expected">Expected part of the problem.</param>
  [Theory]
  [InlineData(-0.2f, 1.0f, "outside its rect")]
  [InlineData(0.25f, 1.0f, "outside its rect")]
  [InlineData(0.0f, 0.0f, "scale")]
  public void TryRead_PieceOutsideItsRectOrFlat_ReportsProblem(float x, float width, string expected)
  {
    // Arrange
    LilMap map = TrimmedDoor(DoorInset, new NumVector3(x, 0, 0), new NumVector3(width, 1, 2));

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains(expected, problem);
  }
}
