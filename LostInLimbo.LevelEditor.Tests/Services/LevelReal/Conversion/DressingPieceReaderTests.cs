using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="DressingPieceReader"/> on hand-made maps.
/// </summary>
public sealed class DressingPieceReaderTests
{
  /// <summary>Map of the test dressings.</summary>
  private readonly OpeningMap _map = new();

  /// <summary>Reads a dressing on an opening.</summary>
  private DressingPieceData Read(int opening, string key, NumVector3 scale, int variant = 0)
  {
    int piece = _map.AddPiece(opening, key, NumVector3.Zero, scale: scale, variant: variant);
    Assert.True(DressingPieceReader.TryRead(_map.Map, _map.Index(), _map.Map.Pieces[piece], _map.AssetOf(piece), out DressingPieceData? data, out string? problem), problem);
    return data;
  }

  /// <summary>
  /// Without a box, a dressing covers the clear area along the axes it stretches and is a small marker around its pivot along the
  /// others. It stands out 2 cm beyond the opening's frame, which protrudes 3 cm here; a plain hole has none.
  /// </summary>
  /// <param name="key">Asset.</param>
  /// <param name="hasModel">Whether the opening has a model, or is a plain hole.</param>
  /// <param name="minX">Expected start along X.</param>
  /// <param name="maxX">Expected end along X.</param>
  /// <param name="minZ">Expected start along Z.</param>
  /// <param name="maxZ">Expected end along Z.</param>
  [Theory]
  [InlineData(TestCatalogs.CurtainKey, true, 0.0f, 0.7f, 0.0f, 1.8f)]
  [InlineData(TestCatalogs.ValanceKey, true, 0.0f, 0.7f, -0.05f, 0.05f)]
  [InlineData(TestCatalogs.LockKey, true, -0.05f, 0.05f, -0.05f, 0.05f)]
  [InlineData(TestCatalogs.CurtainKey, false, 0.0f, 0.7f, 0.0f, 1.8f)]
  public void TryRead_WithoutBox_CoversStretchedAxes(string key, bool hasModel, float minX, float maxX, float minZ, float maxZ)
  {
    // Arrange: The scale is the clear size along the stretched axes, as the library makes it.
    int opening = hasModel ? _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Id : _map.AddBareOpening(new LilPoint(0, 0, 0));
    var scale = new NumVector3(key == TestCatalogs.LockKey ? 1 : 0.7f, 1, key == TestCatalogs.CurtainKey ? 1.8f : 1);

    // Act
    DressingPieceData data = Read(opening, key, scale);

    // Assert
    Assert.Equal(new PieceBox(new NumVector3(minX, 0, minZ), new NumVector3(maxX, (hasModel ? 0.03f : 0.0f) + DressingPieceReader.Depth, maxZ)), data.Box);
    Assert.Equal(TestCatalogs.Wood, data.Material);
  }

  /// <summary>
  /// A box of the asset's own is used as it is, scaled, and a variant changes the material.
  /// </summary>
  [Fact]
  public void TryRead_OwnBoxInAnotherLook_ReadsBoth()
  {
    // Arrange
    int opening = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Id;

    // Act
    DressingPieceData data = Read(opening, TestCatalogs.PlateKey, new NumVector3(2, 1, 1), variant: 1);

    // Assert
    Assert.Equal(new DressingPieceData(new PieceBox(new NumVector3(-0.2f, 0, -0.05f), new NumVector3(0.2f, 0.01f, 0.05f)), TestCatalogs.Concrete), data);
  }

  /// <summary>
  /// A dressing made for something else, in a look that its asset lacks, with a senseless box or on an opening with a senseless
  /// frame is reported.
  /// </summary>
  [Fact]
  public void TryRead_Broken_ReportsProblem()
  {
    // Arrange
    int opening = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Id;
    int index = _map.AddPiece(opening, TestCatalogs.LockKey, NumVector3.Zero);
    LilPiece piece = _map.Map.Pieces[index];
    ThmAsset asset = _map.AssetOf(index);
    LilPiece elsewhere = piece with { Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(default), null, 0) };

    foreach ((LilPiece broken, ThmAsset with, string expected) in new[]
             {
               (elsewhere, asset, "not an opening"), (piece with { Variant = 9 }, asset, "look 9"), (piece, asset with { BoxMin = NumVector3.Zero }, "makes no sense"),
             })
    {
      // Act + Assert
      Assert.False(DressingPieceReader.TryRead(_map.Map, _map.Index(), broken, with, out _, out string? problem), $"Read in spite of: {expected}.");
      Assert.Contains(expected, problem);
    }
  }
}
