using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="SeamPieceReader"/> on hand-made maps.
/// </summary>
public sealed class SeamPieceReaderTests
{
  /// <summary>Map of the test seams.</summary>
  private readonly OpeningMap _map = new();

  /// <summary>Cell of the next seam's door.</summary>
  private int _next;

  /// <summary>
  /// Adds a seam between wood, its first material, and concrete.
  /// </summary>
  /// <param name="key">Asset.</param>
  /// <param name="isThreshold">Made for a door, in a gap 1 × 0.2 × 0.1 m; otherwise along an edge 2 m long.</param>
  /// <returns>Index of the piece.</returns>
  private int Add(string key, bool isThreshold)
  {
    int index = _map.AddPiece(_map.AddBareOpening(new LilPoint(_next++, 0, 0)), key, NumVector3.Zero, scale: isThreshold ? new NumVector3(1, 0.2f, 0.1f) : new NumVector3(2, 1, 1),
                              materials: (TestCatalogs.Wood, TestCatalogs.Concrete));
    if (!isThreshold) _map.Map.Pieces[index].Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(default), null, 0);
    return index;
  }

  /// <summary>
  /// Each side of a threshold has the floor before it, unless the asset only knows one of them or has a material of its own.
  /// </summary>
  /// <param name="key">Asset.</param>
  /// <param name="back">Expected material behind the door.</param>
  /// <param name="front">Expected material before the door.</param>
  [Theory]
  [InlineData(TestCatalogs.ThresholdKey, TestCatalogs.Wood, TestCatalogs.Concrete)]
  [InlineData(TestCatalogs.FrontThresholdKey, TestCatalogs.Concrete, TestCatalogs.Concrete)]
  [InlineData(TestCatalogs.ConcreteThresholdKey, TestCatalogs.Concrete, TestCatalogs.Concrete)]
  public void TryRead_Threshold_FillsTheGapAcrossTheWall(string key, string back, string front)
  {
    // Arrange
    int piece = Add(key, isThreshold: true);

    // Act
    bool ok = SeamPieceReader.TryRead(_map.Map, _map.Map.Pieces[piece], _map.AssetOf(piece), out SeamPieceData? data, out string? problem);

    // Assert: The gap, also when the asset has no box.
    Assert.True(ok, problem);
    Assert.Equal(new SeamPieceData(new PieceBox(new NumVector3(0, -0.1f, 0), new NumVector3(1, 0.1f, 0.1f)), EnDimension.Y, back, front), data);
  }

  /// <summary>
  /// A seam along an edge has the first surface's material toward −Z and the second's toward +Z. Without a box it is a strip 6 cm
  /// wide and 1 cm high along the whole edge.
  /// </summary>
  /// <param name="key">Asset.</param>
  /// <param name="first">Expected material toward −Z.</param>
  /// <param name="second">Expected material toward +Z.</param>
  /// <param name="hasBox">Whether the asset has a box.</param>
  [Theory]
  [InlineData(TestCatalogs.SeamKey, TestCatalogs.Wood, TestCatalogs.Concrete, true)]
  [InlineData(TestCatalogs.ConcreteSeamKey, TestCatalogs.Concrete, TestCatalogs.Concrete, true)]
  [InlineData(TestCatalogs.SecondSeamKey, TestCatalogs.Concrete, TestCatalogs.Concrete, false)]
  public void TryRead_AlongAnEdge_ReadsStrip(string key, string first, string second, bool hasBox)
  {
    // Arrange
    int piece = Add(key, isThreshold: false);
    PieceBox expected = hasBox ? new PieceBox(new NumVector3(0, 0, -0.04f), new NumVector3(2, 0.02f, 0.06f)) : new PieceBox(new NumVector3(0, 0, -0.03f), new NumVector3(2, 0.01f, 0.03f));

    // Act
    bool ok = SeamPieceReader.TryRead(_map.Map, _map.Map.Pieces[piece], _map.AssetOf(piece), out SeamPieceData? data, out string? problem);

    // Assert
    Assert.True(ok, problem);
    Assert.Equal(new SeamPieceData(expected, EnDimension.Z, first, second), data);
  }

  /// <summary>
  /// A threshold's own box is kept.
  /// </summary>
  [Fact]
  public void TryRead_ThresholdWithOwnBox_ReadsIt()
  {
    // Arrange
    int piece = Add(TestCatalogs.ThresholdKey, isThreshold: true);
    var (min, max) = (new NumVector3(0, -0.25f, 0), new NumVector3(1, 0.75f, 0.5f));

    // Act + Assert
    Assert.True(SeamPieceReader.TryRead(_map.Map, _map.Map.Pieces[piece], _map.AssetOf(piece) with { BoxMin = min, BoxMax = max }, out SeamPieceData? data, out _), "Refused.");
    Assert.Equal(new PieceBox(min, max).Scaled(new NumVector3(1, 0.2f, 0.1f)), data.Box);
  }

  /// <summary>
  /// A seam made for something else, one with an unknown material and one without a size are reported.
  /// </summary>
  [Fact]
  public void TryRead_Broken_ReportsProblem()
  {
    // Arrange
    int wall = Add(TestCatalogs.SeamKey, isThreshold: false), unknown = Add(TestCatalogs.SeamKey, isThreshold: false), flat = Add(TestCatalogs.SeamKey, isThreshold: false);
    _map.Map.Pieces[wall].Source = new LilPieceSource(EnPieceSource.Faces, null, new LilFaceRect(EnDimension.Y, 0, 0, 0, 1, 1), 0);
    _map.Map.Pieces[unknown].Materials = new LilPieceMaterials(1, 99, 0);
    _map.Map.Pieces[flat].Scale = new NumVector3(0, 1, 1);

    foreach ((int piece, string expected) in new[] { (wall, "not cells or an opening"), (unknown, "out of range"), (flat, "is not positive") })
    {
      // Act + Assert
      Assert.False(SeamPieceReader.TryRead(_map.Map, _map.Map.Pieces[piece], _map.AssetOf(piece), out _, out string? problem), $"Piece {piece} was read.");
      Assert.Contains(expected, problem);
    }
  }
}
