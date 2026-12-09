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

  /// <summary>
  /// Builds a map with a wall, a door cut into it and the door's piece.
  /// </summary>
  /// <returns>The map and the opening id.</returns>
  private static (LilMap Map, int OpeningId) BuildMap()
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
  /// A sound opening piece yields its opening's id, kind, size, depth and inset.
  /// </summary>
  [Fact]
  public void TryRead_SoundPiece_ReadsOpening()
  {
    // Arrange
    (LilMap map, int openingId) = BuildMap();

    // Act
    bool ok = OpeningPieceReader.TryRead(map, map.Pieces[0], out OpeningPieceData? data, out string? problem);

    // Assert: Everything read, no problem.
    Assert.True(ok, problem);
    Assert.Equal(new OpeningPieceData(openingId, EnOpeningKind.Doorway, 1.0f, 2.0f, Thickness, DoorInset), data);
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
}
