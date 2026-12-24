using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="SurfacePieceReader"/> on maps built with the library's map editor.
/// </summary>
public sealed class SurfacePieceReaderTests
{
  /// <summary>Catalog of the test pieces.</summary>
  private static readonly ThmCatalog Catalog = TestCatalogs.Surfaces();

  /// <summary>The test face.</summary>
  private static readonly LilFaceRef Face = new(new LilPoint(1, 2, 0), EnDimension.Y);

  /// <summary>
  /// Builds a map with one piece with the materials facade, wallpaper and wood. The face has a boundary and the finish concrete
  /// on both sides, or neither.
  /// </summary>
  private static LilMap BuildMap(string key, EnPieceSource source, bool hasBoundary = true)
  {
    var editor = new LevelMapEditor(new LilMap(), 1L);
    int spaceId = editor.AddSpace();
    ushort facade = editor.AddFinish(TestCatalogs.Facade), wallpaper = editor.AddFinish(TestCatalogs.Wallpaper), wood = editor.AddFinish(TestCatalogs.Wood);
    if (hasBoundary)
    {
      ushort wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "test.wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = 0.2f });
      ushort concrete = editor.AddFinish(TestCatalogs.Concrete);
      editor.SetFace(spaceId, Face, new LilFace(wall, concrete, concrete, 0));
    }
    LilPieceSource faces = new(EnPieceSource.Faces, null, LilFaceRect.FromFace(Face), 0);
    editor.AddPiece(new LilPieceSpec
    {
      Key = key, SpaceId = spaceId, Position = new NumVector3(1, 2, 0), Scale = new NumVector3(1, 0.2f, 1), Source = faces,
      Materials = new LilPieceMaterials(facade, wallpaper, wood),
    });
    // Afterwards, so that sources which don't suit the piece get past the map editor.
    editor.Map.Pieces[0].Source = source switch
    {
      EnPieceSource.Faces => faces,
      EnPieceSource.Cells => new LilPieceSource(source, LilBox.FromCell(Face.Cell), null, 0),
      _ => new LilPieceSource(source, null, null, 1),
    };
    return editor.Map;
  }

  /// <summary>Reads the map's piece with its asset.</summary>
  private static bool TryRead(LilMap map, out SurfacePieceData? data, out string? problem) =>
    SurfacePieceReader.TryRead(map, map.Pieces[0], Catalog.Assets.Assets[map.Strings[map.Pieces[0].AssetKey]], out data, out problem);

  /// <summary>
  /// A panel has the piece's first two materials, a half panel the first, a filler all three; what the face says is not asked.
  /// </summary>
  [Theory]
  [InlineData(TestCatalogs.PanelKey, EnPieceSource.Faces, true, TestCatalogs.Facade, TestCatalogs.Wallpaper, "")]
  [InlineData(TestCatalogs.PanelKey, EnPieceSource.Faces, false, TestCatalogs.Facade, TestCatalogs.Wallpaper, "")]
  [InlineData(TestCatalogs.ConcretePanelKey, EnPieceSource.Faces, true, TestCatalogs.Concrete, TestCatalogs.Concrete, "")]
  [InlineData(TestCatalogs.HalfPanelKey, EnPieceSource.Faces, true, TestCatalogs.Facade, "", "")]
  [InlineData(TestCatalogs.HalfPanelKey, EnPieceSource.Faces, false, TestCatalogs.Facade, "", "")]
  [InlineData(TestCatalogs.HalfPanelKey, EnPieceSource.Opening, true, TestCatalogs.Facade, "", "")]
  [InlineData(TestCatalogs.FillerKey, EnPieceSource.Cells, true, TestCatalogs.Facade, TestCatalogs.Wallpaper, TestCatalogs.Wood)]
  public void TryRead_SoundPiece_HasItsMaterials(string key, EnPieceSource source, bool hasBoundary, string first, string second, string third)
  {
    // Arrange
    LilMap map = BuildMap(key, source, hasBoundary);

    // Act
    bool ok = TryRead(map, out SurfacePieceData? data, out string? problem);

    // Assert
    Assert.True(ok, problem);
    Assert.Equal(new SurfacePieceData(Catalog.Assets.Assets[key].Kind, first, second, third), data);
  }

  /// <summary>
  /// A piece made for something its kind can't stand for is reported.
  /// </summary>
  [Theory]
  [InlineData(TestCatalogs.PanelKey, EnPieceSource.Opening)]
  [InlineData(TestCatalogs.PanelKey, EnPieceSource.Cells)]
  [InlineData(TestCatalogs.PanelKey, EnPieceSource.Entity)]
  [InlineData(TestCatalogs.HalfPanelKey, EnPieceSource.Cells)]
  [InlineData(TestCatalogs.HalfPanelKey, EnPieceSource.Feature)]
  [InlineData(TestCatalogs.FillerKey, EnPieceSource.Faces)]
  [InlineData(TestCatalogs.FillerKey, EnPieceSource.Opening)]
  public void TryRead_UnsuitableSource_ReportsProblem(string key, EnPieceSource source)
  {
    // Act
    bool ok = TryRead(BuildMap(key, source), out SurfacePieceData? data, out string? problem);

    // Assert
    Assert.False(ok);
    Assert.Null(data);
    Assert.Contains($"source {source}", problem);
  }

  /// <summary>
  /// A size that is zero, negative or not finite is reported on every axis.
  /// </summary>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(-1.0f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void TryRead_BadSize_ReportsProblem(float size)
  {
    foreach (NumVector3 scale in new[] { new NumVector3(size, 1, 1), new NumVector3(1, size, 1), new NumVector3(1, 1, size) })
    {
      // Arrange
      LilMap map = BuildMap(TestCatalogs.PanelKey, EnPieceSource.Faces);
      map.Pieces[0].Scale = scale;

      // Act
      bool ok = TryRead(map, out _, out string? problem);

      // Assert
      Assert.False(ok, $"{scale} was accepted.");
      Assert.Contains("size", problem);
    }
  }

  /// <summary>
  /// A material index out of range is reported, but only when the kind reads that material.
  /// </summary>
  [Theory]
  [InlineData(TestCatalogs.PanelKey, EnPieceSource.Faces, 2)]
  [InlineData(TestCatalogs.HalfPanelKey, EnPieceSource.Faces, 1)]
  [InlineData(TestCatalogs.FillerKey, EnPieceSource.Cells, 3)]
  public void TryRead_MaterialOutOfRange_ReportsProblem(string key, EnPieceSource source, int read)
  {
    for (int number = 0; number < 3; number++)
    {
      // Arrange
      LilMap map = BuildMap(key, source);
      LilPieceMaterials materials = map.Pieces[0].Materials;
      map.Pieces[0].Materials = number switch { 0 => materials with { M0 = 99 }, 1 => materials with { M1 = 99 }, _ => materials with { M2 = 99 } };

      // Act
      bool ok = TryRead(map, out _, out string? problem);

      // Assert
      Assert.True(ok == (number >= read), $"Material {number}: {problem}");
      if (!ok) Assert.Contains($"material {number}", problem);
    }
  }

  /// <summary>
  /// Assets of other kinds aren't made of surfaces, and asking for one is a mistake of the caller.
  /// </summary>
  [Fact]
  public void OtherKinds_AreNoSurfaces()
  {
    // Arrange
    EnThmAssetKind[] surfaces = [EnThmAssetKind.Panel, EnThmAssetKind.HalfPanel, EnThmAssetKind.Filler];
    LilMap map = BuildMap(TestCatalogs.PanelKey, EnPieceSource.Faces);

    // Act + Assert
    foreach (EnThmAssetKind kind in Enum.GetValues<EnThmAssetKind>())
    {
      Assert.Equal(surfaces.Contains(kind), SurfacePieceReader.IsSurface(kind));
      if (!surfaces.Contains(kind))
        Assert.Throws<ArgumentException>(() => SurfacePieceReader.TryRead(map, map.Pieces[0], new ThmAsset { Kind = kind }, out _, out _));
    }
  }

  /// <summary>
  /// One material is enough only when all three are the same; none counts as one.
  /// </summary>
  [Theory]
  [InlineData("a", "a", "a", true)]
  [InlineData("", "", "", true)]
  [InlineData("b", "a", "a", false)]
  [InlineData("a", "b", "a", false)]
  [InlineData("a", "a", "b", false)]
  [InlineData("a", "", "a", false)]
  public void HasOneMaterial_OnlyWhenAllAreEqual(string x, string y, string z, bool expected)
  {
    // Act + Assert
    Assert.Equal(expected, new SurfacePieceData(EnThmAssetKind.Filler, x, y, z).HasOneMaterial);
  }
}
