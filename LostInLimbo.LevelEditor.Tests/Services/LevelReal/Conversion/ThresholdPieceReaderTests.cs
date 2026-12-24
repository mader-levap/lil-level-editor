using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="ThresholdPieceReader"/> on hand-made maps.
/// </summary>
public sealed class ThresholdPieceReaderTests
{
  /// <summary>Map of the test thresholds.</summary>
  private readonly OpeningMap _map = new();

  /// <summary>Cell of the next threshold's door.</summary>
  private int _next;

  /// <summary>Adds a threshold between a wooden floor behind the door and a concrete one before it.</summary>
  private int Add(string key) =>
    _map.AddPiece(_map.AddBareOpening(new LilPoint(_next++, 0, 0)), key, NumVector3.Zero, scale: new NumVector3(1, 0.2f, 0.1f), materials: (TestCatalogs.Wood, TestCatalogs.Concrete));

  /// <summary>
  /// Each side has the floor before it, unless the asset only knows one of them or has a material of its own.
  /// </summary>
  /// <param name="key">Asset.</param>
  /// <param name="back">Expected material behind the door.</param>
  /// <param name="front">Expected material before the door.</param>
  [Theory]
  [InlineData(TestCatalogs.ThresholdKey, TestCatalogs.Wood, TestCatalogs.Concrete)]
  [InlineData(TestCatalogs.FrontThresholdKey, TestCatalogs.Concrete, TestCatalogs.Concrete)]
  [InlineData(TestCatalogs.ConcreteThresholdKey, TestCatalogs.Concrete, TestCatalogs.Concrete)]
  public void TryRead_Sound_ReadsBoxAndMaterials(string key, string back, string front)
  {
    // Arrange
    int piece = Add(key);

    // Act
    bool ok = ThresholdPieceReader.TryRead(_map.Map, _map.Map.Pieces[piece], _map.AssetOf(piece), out ThresholdPieceData? data, out string? problem);

    // Assert: The gap, also when the asset has no box.
    Assert.True(ok, problem);
    Assert.Equal(new ThresholdPieceData(1, new PieceBox(new NumVector3(0, -0.5f, 0), new NumVector3(1, 0.5f, 1)), back, front), data);
  }

  /// <summary>
  /// A box of the asset's own is kept.
  /// </summary>
  [Fact]
  public void TryRead_OwnBox_ReadsIt()
  {
    // Arrange
    int piece = Add(TestCatalogs.ThresholdKey);
    var (min, max) = (new NumVector3(0, -0.25f, 0), new NumVector3(1, 0.75f, 0.5f));

    // Act + Assert
    Assert.True(ThresholdPieceReader.TryRead(_map.Map, _map.Map.Pieces[piece], _map.AssetOf(piece) with { BoxMin = min, BoxMax = max }, out ThresholdPieceData? data, out _));
    Assert.Equal(new PieceBox(min, max), data.Box);
  }

  /// <summary>
  /// A seam made for something else, and one with an unknown material, are reported.
  /// </summary>
  [Fact]
  public void TryRead_Broken_ReportsProblem()
  {
    // Arrange
    int seam = Add(TestCatalogs.ThresholdKey), unknown = Add(TestCatalogs.ThresholdKey);
    _map.Map.Pieces[seam].Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(default), null, 0);
    _map.Map.Pieces[unknown].Materials = new LilPieceMaterials(1, 99, 0);

    foreach ((int piece, string expected) in new[] { (seam, "not an opening"), (unknown, "out of range") })
    {
      // Act + Assert
      Assert.False(ThresholdPieceReader.TryRead(_map.Map, _map.Map.Pieces[piece], _map.AssetOf(piece), out _, out string? problem), $"Piece {piece} was read.");
      Assert.Contains(expected, problem);
    }
  }
}
