using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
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
  /// In front of the wall a threshold carries nothing, so there the sides of a door's frame reach down to its lower edge, which is
  /// the floor. What stays within the wall stands on the threshold, and leaves and other parts keep their place.
  /// </summary>
  /// <param name="threshold">Asset of the threshold.</param>
  /// <param name="comesFirst">Whether the threshold's piece comes before the door's.</param>
  [Theory]
  [InlineData(TestCatalogs.ThresholdKey, false)]
  [InlineData(TestCatalogs.ConcreteThresholdKey, false)]
  [InlineData(TestCatalogs.ThresholdKey, true)]
  public void TryRead_DoorOnAThreshold_FrameReachesTheFloor(string threshold, bool comesFirst)
  {
    // Arrange: A second door has none.
    (int opening, int[] pieces) = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0));
    int[] other = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(3, 0, 0)).Pieces;
    int added = AddThreshold(opening, threshold);
    if (comesFirst)
    {
      (_map.Map.Pieces[pieces[0]], _map.Map.Pieces[added]) = (_map.Map.Pieces[added], _map.Map.Pieces[pieces[0]]);
      pieces[0] = added;
    }

    // Act
    float[] drops = pieces.Select(piece => Read(piece).Drop).ToArray();

    // Assert: Front and back face; not the lining, the two leaves and the bar.
    float[] expected = [0.04f, 0.04f, 0, 0, 0, 0];
    Assert.All(expected.Zip(drops), drop => Assert.Equal(drop.First, drop.Second, Tolerance));
    Assert.All(other, piece => Assert.Equal(0.0f, Read(piece).Drop));
  }

  /// <summary>
  /// Without a threshold, the frame reaches down to the lowest floor beside the door: a slab on either side, or solid ground. So does
  /// the lining, which has nothing to stand on then. Leaves and other parts keep their place.
  /// </summary>
  /// <param name="front">Thickness of the slab in front of the door, meters; 0 for none, above solid ground.</param>
  /// <param name="back">Thickness of the slab behind it.</param>
  /// <param name="expected">How far the frame reaches down from 14 cm.</param>
  [Theory]
  [InlineData(0.25f, 0.25f, 0.015f)]
  [InlineData(0.25f, 0.2f, 0.04f)]
  [InlineData(0.2f, 0.25f, 0.04f)]
  [InlineData(0.25f, 0, 0.14f)]
  [InlineData(0, 0, 0.14f)]
  public void TryRead_DoorWithoutAThreshold_FrameReachesTheFloor(float front, float back, float expected)
  {
    // Arrange: A door whose pieces stand 14 cm above the plane of its floors.
    var cell = new LilPoint(0, 0, 0);
    int[] pieces = _map.AddOpening(TestCatalogs.DoorKey, cell).Pieces;
    foreach (int piece in pieces) _map.Map.Pieces[piece].Position += 0.14f * NumVector3.UnitZ;
    AddFloor(cell.Move(EnDimension.Y, -1), front);
    AddFloor(cell, back);

    // Act
    float[] drops = pieces.Select(piece => Read(piece).Drop).ToArray();

    // Assert: Front and back face and the lining; not the two leaves and the bar.
    float[] all = [expected, expected, expected, 0, 0, 0];
    Assert.All(all.Zip(drops), drop => Assert.Equal(drop.First, drop.Second, Tolerance));
  }

  /// <summary>
  /// A door over nothing has no floor to reach, and a plain hole in a slab is none.
  /// </summary>
  /// <param name="hasHoles">Whether there are slabs with a hole on both sides.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void TryRead_DoorOverNothing_FrameEndsAtItsOutline(bool hasHoles)
  {
    // Arrange: No ground below.
    var cell = new LilPoint(0, 0, 0);
    int[] pieces = _map.AddOpening(TestCatalogs.DoorKey, cell).Pieces;
    foreach (int piece in pieces) _map.Map.Pieces[piece].Position += 0.14f * NumVector3.UnitZ;
    _map.Editor.FillCells(1, new LilBox(new LilPoint(-2, -2, -2), new LilPoint(5, 5, 2)), default);
    if (hasHoles) _map.AddBareOpening(cell.Move(EnDimension.Y, -1), EnDimension.Z, thickness: 0.25f); // two cells: one on each side

    // Act + Assert
    Assert.All(pieces, piece => Assert.Equal(0.0f, Read(piece).Drop));
  }

  /// <summary>Adds the slab of a cell's floor; none for a thickness of 0.</summary>
  private void AddFloor(LilPoint cell, float thickness)
  {
    if (thickness == 0) return;
    string key = $"test.slab{(int)MathF.Round(thickness * 1000)}";
    if (!_map.Editor.TryGetBoundaryType(key, out ushort type))
      type = _map.Editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = key, Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = thickness });
    _map.Editor.FillFaces(1, new LilFaceRect(EnDimension.Z, cell.Z, cell.X, cell.Y, 1, 1), new LilFace(type, 0, 0, 0));
  }

  /// <summary>
  /// A threshold's own box says where its lower edge is, and a scaled frame still ends there.
  /// </summary>
  [Fact]
  public void TryRead_ThresholdWithOwnBox_FrameReachesItsLowerEdge()
  {
    // Arrange: The box starts half its scale above the pivot.
    (int opening, int[] pieces) = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0));
    AddThreshold(opening, TestCatalogs.ThresholdKey);
    ThmAssets assets = _map.Catalog.Assets;
    ThmAsset raised = assets.Assets[TestCatalogs.ThresholdKey] with { Box = new(new NumVector3(0, -0.5f, 0.5f), new NumVector3(1, 0.5f, 1)) };
    ThmCatalog catalog = ThmCatalog.Create(assets with { Assets = new Dictionary<string, ThmAsset>(assets.Assets) { [TestCatalogs.ThresholdKey] = raised } },
                                           _map.Catalog.Degeneration, []);
    _map.Map.Pieces[pieces[0]].Scale = new NumVector3(1, 1, 2);

    // Act
    Assert.True(OpeningPieceReader.TryRead(_map.Map, new OpeningPieceIndex(_map.Map, catalog), pieces[0], _map.AssetOf(pieces[0]), out OpeningPieceData? data, out string? problem), problem);

    // Assert: 2 cm, before the scale of the frame.
    Assert.Equal(0.01f, data.Drop, Tolerance);
  }

  /// <summary>
  /// A frame ends at its outline when it doesn't stand out of the wall, when it has a lower edge of its own and when its asset
  /// has a box. One in the middle of the wall stands out when it is deeper than the threshold.
  /// </summary>
  [Fact]
  public void TryRead_OtherFramesOnAThreshold_ReachTheFloorOnlyInFrontOfTheWall()
  {
    // Arrange: The wall is 0.2 m thick.
    (Func<ThmAsset, ThmAsset> Change, float Drop, string What)[] cases =
    [
      (asset => asset with { FrameProtrusion = 0 }, 0, "flush with the wall"),
      (asset => asset with { FrameProtrusion = 0.01f }, 0.04f, "standing out a little"),
      (asset => asset with { Frame = new LilInset(0.1f, 0.05f, 0.1f, 0.1f) }, 0, "with a lower edge"),
      (asset => asset with { Box = new(NumVector3.Zero, NumVector3.One) }, 0, "with a box"),
      (asset => asset with { Box = new(NumVector3.Zero, NumVector3.One), MaterialSlots = [TestCatalogs.Fixed("glass", TestCatalogs.Wood)] }, 0, "with a box and glass"),
      (asset => asset with { Place = EnOpeningPlace.Middle, Depth = 0.2f }, 0, "in the middle, as deep as the wall"),
      (asset => asset with { Place = EnOpeningPlace.Middle, Depth = 0.24f }, 0.04f, "in the middle, deeper than the wall"),
    ];
    (int opening, int[] pieces) = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0));
    AddThreshold(opening, TestCatalogs.ThresholdKey);

    foreach ((Func<ThmAsset, ThmAsset> change, float drop, string what) in cases)
    {
      // Act
      Assert.True(OpeningPieceReader.TryRead(_map.Map, _map.Index(), pieces[0], change(_map.AssetOf(pieces[0])), out OpeningPieceData? data, out string? problem), problem);

      // Assert
      Assert.True(MathF.Abs(drop - data.Drop) < Tolerance, $"A frame {what} reaches {data.Drop} m down, not {drop} m.");
    }
  }

  /// <summary>
  /// A threshold that makes no sense, or doesn't lie below the frame, moves nothing: it is reported with its own piece.
  /// </summary>
  /// <param name="height">Its height.</param>
  /// <param name="z">Its lower edge.</param>
  [Theory]
  [InlineData(0, -0.04f)]
  [InlineData(float.NaN, -0.04f)]
  [InlineData(0.04f, float.NaN)]
  [InlineData(0.04f, float.NegativeInfinity)]
  [InlineData(0.04f, 0)]
  [InlineData(0.04f, 0.1f)]
  public void TryRead_OddThreshold_FrameEndsAtItsOutline(float height, float z)
  {
    // Arrange
    (int opening, int[] pieces) = _map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0));
    int threshold = AddThreshold(opening, TestCatalogs.ThresholdKey);
    _map.Map.Pieces[threshold].Scale = new NumVector3(1, 0.2f, height);
    _map.Map.Pieces[threshold].Position = new NumVector3(0, 0, z);

    // Act + Assert
    Assert.Equal(0.0f, Read(pieces[0]).Drop);
  }

  /// <summary>Adds a threshold to a door at the origin, in a wall 0.2 m thick: from 4 cm below its outline up to it.</summary>
  /// <returns>Index of its piece.</returns>
  private int AddThreshold(int opening, string key) =>
    _map.AddPiece(opening, key, new NumVector3(0, 0, -0.04f), scale: new NumVector3(1, 0.2f, 0.04f), materials: (TestCatalogs.Wood, TestCatalogs.Wood));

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
  /// A part may have glass too, whichever slot comes first and whether it has a box or not. Without a slot a piece has no material.
  /// </summary>
  [Fact]
  public void TryRead_UnusualSlots_GlassApart()
  {
    // Arrange
    int[] pieces = _map.AddOpening(TestCatalogs.WindowKey, new LilPoint(0, 0, 0)).Pieces;
    ThmAsset part = _map.AssetOf(pieces[1]) with { MaterialSlots = [TestCatalogs.Fixed("glass", TestCatalogs.Wood), TestCatalogs.Fixed("body", TestCatalogs.Concrete)] };
    ThmAsset bare = _map.AssetOf(pieces[0]) with { MaterialSlots = [] };

    // Act
    Assert.True(OpeningPieceReader.TryRead(_map.Map, _map.Index(), pieces[1], part, out OpeningPieceData? glazed, out string? problem), problem);
    Assert.True(OpeningPieceReader.TryRead(_map.Map, _map.Index(), pieces[0], bare, out OpeningPieceData? plain, out problem), problem);

    // Assert
    Assert.Equal((TestCatalogs.Concrete, TestCatalogs.Wood, true), (glazed.Material, glazed.Glass, glazed.IsPart));
    Assert.Equal(("", (string?)null, false), (plain.Material, plain.Glass, plain.IsPart));

    // Act + Assert: A casement with a box.
    OpeningPieceData casement = Read(_map.AddOpening(TestCatalogs.CasementWindowKey, new LilPoint(2, 0, 0)).Pieces[1]);
    Assert.Equal((TestCatalogs.Wood, TestCatalogs.Wallpaper, true, true), (casement.Material, casement.Glass, casement.IsPart, casement.Moves));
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
      (Nothing, asset => asset with { Box = LilLocalBox.Zero }, "box"),
      (Nothing, asset => asset with { Box = new(NumVector3.Zero, NumVector3.UnitX) }, "box"),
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
