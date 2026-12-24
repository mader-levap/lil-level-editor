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
/// Headless tests for <see cref="FillerPieceReader"/> on maps built with the library's map editor.
/// </summary>
public sealed class FillerPieceReaderTests
{
  /// <summary>
  /// Builds a map with one space, two finishes and one filler piece with finishes (facade, none, roof).
  /// </summary>
  /// <returns>The map.</returns>
  private static LilMap BuildMap()
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceId = editor.AddSpace();
    ushort facade = editor.AddFinish("debug.fin.facade");
    ushort roof = editor.AddFinish("debug.fin.roof");
    editor.AddPiece(new LilPieceSpec
    {
      Key = DebugAssetCatalog.FillerKey,
      SpaceId = spaceId,
      Position = new NumVector3(1.9f, -0.1f, 2.85f),
      Rotation = NumQuaternion.Identity,
      Scale = new NumVector3(0.1f, 0.1f, 0.15f),
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(1, 0, 2)), null, 0),
      Materials = new LilPieceMaterials(facade, FinishKeys.NoFinish, roof),
    });
    return map;
  }

  /// <summary>
  /// A sound filler yields one finish key per axis; finish 0 gives an empty key.
  /// </summary>
  [Fact]
  public void TryRead_SoundPiece_ReadsFinishKeys()
  {
    // Arrange
    LilMap map = BuildMap();

    // Act
    bool ok = FillerPieceReader.TryRead(map, map.Pieces[0], out FillerPieceData? data, out string? problem);

    // Assert: X facade, Y none, Z roof.
    Assert.True(ok, problem);
    Assert.Equal(new FillerPieceData("debug.fin.facade", "", "debug.fin.roof"), data);
  }

  /// <summary>
  /// One material is enough only when all three finishes are the same; "no finish" counts as one.
  /// </summary>
  [Theory]
  [InlineData("a", "a", "a", true)]
  [InlineData("", "", "", true)]
  [InlineData("b", "a", "a", false)]
  [InlineData("a", "b", "a", false)]
  [InlineData("a", "a", "b", false)]
  [InlineData("a", "", "a", false)]
  public void HasOneFinish_OnlyWhenAllAreEqual(string x, string y, string z, bool expected)
  {
    // Act + Assert
    Assert.Equal(expected, new FillerPieceData(x, y, z).HasOneFinish);
  }

  /// <summary>
  /// A finish index outside the finish table is reported, not guessed.
  /// </summary>
  [Fact]
  public void TryRead_FinishOutOfRange_ReportsProblem()
  {
    // Arrange: Corrupt the Y finish after the piece was placed.
    LilMap map = BuildMap();
    LilPiece piece = map.Pieces[0];
    piece.Materials = piece.Materials with { M1 = 99 };

    // Act
    bool ok = FillerPieceReader.TryRead(map, piece, out FillerPieceData? data, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains("finish", problem);
  }

  /// <summary>
  /// A size that is zero, negative or not a number is reported, not drawn.
  /// </summary>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(-1.0f)]
  [InlineData(float.NaN)]
  public void TryRead_BadSize_ReportsProblem(float size)
  {
    // Arrange: Corrupt the Z size after the piece was placed.
    LilMap map = BuildMap();
    LilPiece piece = map.Pieces[0];
    piece.Scale = piece.Scale with { Z = size };

    // Act
    bool ok = FillerPieceReader.TryRead(map, piece, out _, out string? problem);

    // Assert: Rejected with a reason.
    Assert.False(ok);
    Assert.Contains("size", problem);
  }
}
