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
/// Headless tests for <see cref="FacePieceReader"/> on maps built with the library's map editor.
/// </summary>
public sealed class FacePieceReaderTests
{
  /// <summary>Thickness of the test boundary type.</summary>
  private const float Thickness = 0.15f;

  /// <summary>The test face: the −Y face of cell (1, 2, 0).</summary>
  private static readonly LilFaceRef Face = new(new LilPoint(1, 2, 0), EnDimension.Y);

  /// <summary>
  /// Builds a map with one space, one wall face with two finishes, and its piece.
  /// </summary>
  /// <returns>The map and the space id.</returns>
  private static (LilMap Map, int SpaceId) BuildMap()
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
    ushort finishA = editor.AddFinish("debug.fin.facade");
    ushort finishB = editor.AddFinish("debug.fin.wallpaper");
    editor.SetFace(spaceId, Face, new LilFace(wall, finishA, finishB, 0));
    editor.AddPiece(new LilPieceSpec
    {
      Key = DebugAssetCatalog.WallKey,
      SpaceId = spaceId,
      Position = new NumVector3(1, 2, 0),
      Rotation = NumQuaternion.Identity,
      Scale = NumVector3.One,
      Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(Face), 0),
    });
    return (map, spaceId);
  }

  /// <summary>
  /// A sound face piece yields its face, thickness and both finish keys.
  /// </summary>
  [Fact]
  public void TryRead_SoundPiece_ReadsFaceThicknessAndFinishes()
  {
    // Arrange
    (LilMap map, _) = BuildMap();

    // Act
    bool ok = FacePieceReader.TryRead(map, map.Pieces[0], out FacePieceData? data, out string? problem);

    // Assert: Everything read, no problem.
    Assert.True(ok, problem);
    Assert.Equal(Face, data!.Face);
    Assert.Equal(Thickness, data.Thickness, 1e-6f);
    Assert.Equal("debug.fin.facade", data.FinishKeyA);
    Assert.Equal("debug.fin.wallpaper", data.FinishKeyB);
  }

  /// <summary>
  /// A piece whose face has been opened is reported, not drawn.
  /// </summary>
  [Fact]
  public void TryRead_OpenFace_ReportsProblem()
  {
    // Arrange: Open the face after the piece was placed.
    (LilMap map, int spaceId) = BuildMap();
    new LevelMapEditor(map, 1L).SetFace(spaceId, Face, default);

    // Act
    bool ok = FacePieceReader.TryRead(map, map.Pieces[0], out FacePieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("boundary type", problem);
  }

  /// <summary>
  /// A piece in an unknown space is reported.
  /// </summary>
  [Fact]
  public void TryRead_UnknownSpace_ReportsProblem()
  {
    // Arrange: Point the piece at a space that does not exist.
    (LilMap map, _) = BuildMap();
    map.Pieces[0].SpaceId = 99;

    // Act
    bool ok = FacePieceReader.TryRead(map, map.Pieces[0], out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Contains("space 99", problem);
  }

  /// <summary>
  /// A piece whose source is not a face rect is reported.
  /// </summary>
  [Fact]
  public void TryRead_NotAFaceSource_ReportsProblem()
  {
    // Arrange
    (LilMap map, _) = BuildMap();
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Entity, null, null, 1);

    // Act
    bool ok = FacePieceReader.TryRead(map, map.Pieces[0], out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Contains("not a face rect", problem);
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
    bool ok = FacePieceReader.TryRead(map, map.Pieces[0], out FacePieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("thickness", problem);
  }
}
