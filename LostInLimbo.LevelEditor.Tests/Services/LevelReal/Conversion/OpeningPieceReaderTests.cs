using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector2 = System.Numerics.Vector2;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="OpeningPieceReader"/> on hand-made maps.
/// </summary>
public sealed class OpeningPieceReaderTests
{
  /// <summary>Slack for rounding, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Map of the test openings.</summary>
  private readonly OpeningMap _map = new();

  /// <summary>Reads a piece that must be sound.</summary>
  private OpeningPieceData Read(int piece)
  {
    Assert.True(OpeningPieceReader.TryRead(_map.Map, _map.Index(), piece, _map.AssetOf(piece), out OpeningPieceData? data, out string? problem), problem);
    return data;
  }

  /// <summary>Asserts from where to where a piece reaches across the wall.</summary>
  private static void AssertDepth(float min, float max, OpeningPieceData data)
  {
    Assert.Equal(min, data.MinY, Tolerance);
    Assert.Equal(max, data.MaxY, Tolerance);
  }

  /// <summary>
  /// The own model and every part of a door have the door's measures, each with its own depth, place in the opening and
  /// material. The protrusion is always that of the own model. On the back, the frame's left and right are swapped.
  /// </summary>
  [Fact]
  public void TryRead_Door_ReadsEveryPiece()
  {
    // Arrange
    (int opening, int[] pieces) = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0));

    // Act
    OpeningPieceData[] read = pieces.Select(Read).ToArray();
    (OpeningPieceData model, OpeningPieceData back, OpeningPieceData lining, OpeningPieceData left, OpeningPieceData right, OpeningPieceData bar) =
      (read[0], read[1], read[2], read[3], read[4], read[5]);

    // Assert: Measures of the door.
    Assert.All(read, data => Assert.Equal((opening, new ThmClear(0.7f, 1.8f), (string?)null), (data.OpeningId, data.Clear, data.Glass)));
    var frame = new LilInset(0.1f, 0.0f, 0.2f, 0.1f);
    Assert.All([model, lining, left, bar], data => Assert.Equal(frame, data.Frame));
    Assert.All([back, right], data => Assert.Equal(new LilInset(0.2f, 0.0f, 0.1f, 0.1f), data.Frame));

    // Assert: Depths.
    AssertDepth(-0.02f, 0.03f, model);
    AssertDepth(-0.02f, 0.03f, back);
    AssertDepth(-0.5f, 0.5f, lining);
    AssertDepth(-0.01f, 0.03f, left);

    // Assert: Places, shapes and what moves.
    Assert.Equal([null, null, null, NumVector2.Zero, NumVector2.UnitX, new NumVector2(0.5f, 0.5f)], read.Select(data => data.Anchor));
    Assert.Equal(EnOpeningEdges.MinU | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV, lining.Closes);
    Assert.All([model, back, left, right, bar], data => Assert.Equal(EnOpeningEdges.None, data.Closes));
    Assert.Equal(new PieceBox(new NumVector3(-0.35f, -0.02f, -0.05f), new NumVector3(0.35f, 0.02f, 0.05f)), bar.Box);
    Assert.Equal([false, false, false, true, true, false], read.Select(data => data.Moves));
    Assert.Equal([TestCatalogs.Wood, TestCatalogs.Wood, TestCatalogs.Wood, TestCatalogs.Facade, TestCatalogs.Facade, TestCatalogs.Concrete], read.Select(data => data.Material));
  }

  /// <summary>
  /// A window has glass besides its frame, whichever slot comes first. Its frame lies in the middle of the wall, whatever the
  /// protrusion.
  /// </summary>
  [Fact]
  public void TryRead_Window_ReadsFrameAndGlass()
  {
    // Act
    OpeningPieceData window = Read(_map.AddOpening(TestCatalogs.WindowKey, new LilPoint(0, 0, 0)).Pieces[0]);

    // Assert
    Assert.Equal((TestCatalogs.Concrete, TestCatalogs.Wallpaper), (window.Material, window.Glass));
    AssertDepth(-0.035f, 0.035f, window);
  }

  /// <summary>
  /// A part has no glass: its first slot counts, even when that is named so. Without a slot a piece has no material.
  /// </summary>
  [Fact]
  public void TryRead_UnusualSlots_ReadsTheFirst()
  {
    // Arrange
    int[] pieces = _map.AddOpening(TestCatalogs.WindowKey, new LilPoint(0, 0, 0)).Pieces;
    ThmAsset part = _map.AssetOf(pieces[1]) with { MaterialSlots = [TestCatalogs.Fixed("glass", TestCatalogs.Wood), TestCatalogs.Fixed("body", TestCatalogs.Concrete)] };
    ThmAsset bare = _map.AssetOf(pieces[0]) with { MaterialSlots = [] };

    // Act
    Assert.True(OpeningPieceReader.TryRead(_map.Map, _map.Index(), pieces[1], part, out OpeningPieceData? glazed, out string? problem), problem);
    Assert.True(OpeningPieceReader.TryRead(_map.Map, _map.Index(), pieces[0], bare, out OpeningPieceData? plain, out problem), problem);

    // Assert
    Assert.Equal((TestCatalogs.Wood, (string?)null), (glazed.Material, glazed.Glass));
    Assert.Equal(("", (string?)null), (plain.Material, plain.Glass));
  }

  /// <summary>
  /// A look of the asset replaces the material of its slot.
  /// </summary>
  [Fact]
  public void TryRead_Variant_HasItsMaterial()
  {
    // Act
    int[] pieces = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), variant: 1).Pieces;

    // Assert: The model and the leaves are of concrete; the back face has no such look.
    Assert.Equal([TestCatalogs.Concrete, TestCatalogs.Wood, TestCatalogs.Concrete], new[] { pieces[0], pieces[1], pieces[3] }.Select(piece => Read(piece).Material));
  }

  /// <summary>
  /// What a piece can't be drawn for: a source that is no opening of its space, a bad scale or look, and an asset without
  /// usable measures.
  /// </summary>
  [Fact]
  public void TryRead_Broken_ReportsProblem()
  {
    // Arrange: How to spoil the own model of a sound door.
    (Action<LilPiece> Spoil, Func<ThmAsset, ThmAsset> Change, string Expected)[] cases =
    [
      (piece => piece.Source = new LilPieceSource(EnPieceSource.Entity, null, null, 1), Same, "source is Entity"),
      (piece => piece.Source = new LilPieceSource(EnPieceSource.Opening, null, null, 99), Same, "opening 99 is unknown"),
      (piece => piece.SpaceId = 7, Same, "the piece in space 7"),
      (piece => piece.Scale = new NumVector3(1, 0, 1), Same, "not positive"),
      (piece => piece.Variant = 2, Same, "look 2 is unknown"),
      (Nothing, asset => asset with { Clear = null }, "clear size"),
      (Nothing, asset => asset with { Clear = new ThmClear(0.7f, 0) }, "clear size"),
      (Nothing, asset => asset with { Frame = null }, "frame"),
      (Nothing, asset => asset with { Frame = new LilInset(0, -0.1f, 0, 0) }, "frame"),
      (Nothing, asset => asset with { Depth = null }, "depth"),
      (Nothing, asset => asset with { Depth = float.NaN }, "depth"),
      (Nothing, asset => asset with { FrameProtrusion = float.PositiveInfinity }, "protrusion"),
      (Nothing, asset => asset with { BoxMin = NumVector3.Zero }, "box"),
      (Nothing, asset => asset with { BoxMin = NumVector3.Zero, BoxMax = NumVector3.UnitX }, "box"),
    ];

    foreach ((Action<LilPiece> spoil, Func<ThmAsset, ThmAsset> change, string expected) in cases)
    {
      var map = new OpeningMap();
      int index = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Pieces[0];
      spoil(map.Map.Pieces[index]);

      // Act
      bool ok = OpeningPieceReader.TryRead(map.Map, map.Index(), index, change(map.AssetOf(index)), out OpeningPieceData? data, out string? problem);

      // Assert
      Assert.False(ok, $"Read in spite of: {expected}.");
      Assert.Null(data);
      Assert.Contains(expected, problem);
    }

    static ThmAsset Same(ThmAsset asset) => asset;
    static void Nothing(LilPiece piece)
    {
    }
  }

  /// <summary>
  /// A removed opening has no pieces any more, and a part without its opening's model can't be placed.
  /// </summary>
  [Fact]
  public void TryRead_RemovedOpeningOrLonePart_ReportsProblem()
  {
    // Arrange
    int[] removed = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Pieces;
    _map.Map.Openings[0].Removed = true;
    int lone = _map.AddPiece(_map.AddBareOpening(new LilPoint(2, 0, 0)), TestCatalogs.DoorBackKey, NumVector3.Zero);

    foreach ((int piece, string expected) in new[] { (removed[0], "removed"), (lone, "own model") })
    {
      // Act + Assert
      Assert.False(OpeningPieceReader.TryRead(_map.Map, _map.Index(), piece, _map.AssetOf(piece), out _, out string? problem), $"Piece {piece} was read.");
      Assert.Contains(expected, problem);
    }
  }

  /// <summary>
  /// An asset of another kind isn't for this reader.
  /// </summary>
  [Fact]
  public void TryRead_OtherKind_Throws()
  {
    // Arrange
    int piece = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Pieces[0];

    // Act + Assert
    Assert.Throws<ArgumentException>(() => OpeningPieceReader.TryRead(_map.Map, _map.Index(), piece, _map.Catalog.Assets.Assets[TestCatalogs.PanelKey], out _, out _));
  }
}
