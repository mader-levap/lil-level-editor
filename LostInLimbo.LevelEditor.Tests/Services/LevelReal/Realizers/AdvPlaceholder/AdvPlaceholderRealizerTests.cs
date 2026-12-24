using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Headless tests for <see cref="AdvPlaceholderRealizer"/>. The contexts throw as soon as anything is spawned through them,
/// which shows whether a call wants to draw.
/// </summary>
public sealed class AdvPlaceholderRealizerTests
{
  /// <summary>Message of a context that was asked to spawn.</summary>
  private const string Spawned = "spawned";

  /// <summary>Realizer under test.</summary>
  private readonly AdvPlaceholderRealizer _realizer = new();

  /// <summary>Map of the test pieces.</summary>
  private readonly PanelMap _map = new();

  /// <summary>Creates a context that throws when something is spawned, by default with the catalog of the test map's pieces.</summary>
  private static RealizerContext ThrowingContext(ThmCatalog? catalog = null) => new(
    () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), catalog ?? TestCatalogs.Surfaces());

  /// <summary>Realizes a piece of the test map under its own key.</summary>
  private PieceRealization Realize(ILevelRealizer realizer, RealizerContext context, int index)
  {
    LilPiece piece = _map.Map.Pieces[index];
    return realizer.RealizePiece(context, _map.Map, index, piece, _map.Map.Strings[piece.AssetKey]);
  }

  /// <summary>Adds a panel that is visible, or completely hidden.</summary>
  private int AddPanel(int x, bool isVisible = true) =>
    _map.AddPanel(new LilPoint(x, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Facade, isVisible ? EnPieceSides.None : EnPieceSides.All);

  /// <summary>Asserts that finishing a chunk spawns.</summary>
  private void AssertSpawns(RealizerContext context) =>
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(() => _realizer.FinishChunk(context)).Message);

  /// <summary>
  /// Panels, half panels and fillers of any catalog are reported under the kind of their asset, but spawn nothing until the
  /// chunk ends.
  /// </summary>
  [Fact]
  public void RealizePiece_Surfaces_WaitForTheChunksEnd()
  {
    // Arrange
    (int Index, string Kind)[] pieces =
    [
      (AddPanel(0), "panel"), (_map.AddHalfPanel(NumVector3.Zero, EnDimension.X, true, 0.1f, 1, PanelMap.Facade), "half panel"),
      (_map.AddFiller(NumVector3.Zero, new NumVector3(0.1f, 0.1f, 1), (PanelMap.Facade, PanelMap.Facade, PanelMap.Facade)), "filler"),
    ];

    foreach ((int index, string kind) in pieces)
    {
      // Act + Assert: One chunk with each.
      RealizerContext context = ThrowingContext();
      Assert.Equal(PieceRealization.Drawn(kind), Realize(_realizer, context, index));
      AssertSpawns(context);
    }
  }

  /// <summary>
  /// Broken and unknown pieces are reported exactly as by the old realizer, and nothing is drawn for them.
  /// </summary>
  [Fact]
  public void RealizePiece_BrokenOrUnknown_ReportsLikeTheOldRealizer()
  {
    // Arrange: A wall, a filler with an unknown material, and keys that don't suit the pieces or that no one knows.
    int wall = AddPanel(0);
    int filler = _map.AddFiller(NumVector3.Zero, NumVector3.One, (PanelMap.Facade, PanelMap.Facade, PanelMap.Facade));
    _map.Map.Pieces[filler].Materials = new LilPieceMaterials(99, 0, 0);
    (int Index, string Key, EnPieceOutcome Outcome)[] cases =
    [
      (wall, TestCatalogs.FillerKey, EnPieceOutcome.Broken), (filler, TestCatalogs.FillerKey, EnPieceOutcome.Broken),
      (filler, TestCatalogs.PanelKey, EnPieceOutcome.Broken), (filler, TestCatalogs.HalfPanelKey, EnPieceOutcome.Broken),
      (wall, DebugAssetCatalog.DoorKey, EnPieceOutcome.Broken), (wall, DebugAssetCatalog.ChairKey, EnPieceOutcome.Broken),
      (wall, DebugAssetCatalog.LadderKey, EnPieceOutcome.Broken), (wall, "test.unknown", EnPieceOutcome.Unknown),
      (wall, "debug.missing", EnPieceOutcome.Unknown), (wall, "debug.geo.wall", EnPieceOutcome.Unknown),
    ];
    var old = new PlaceholderRealizer();
    RealizerContext context = ThrowingContext();

    foreach ((int index, string key, EnPieceOutcome outcome) in cases)
    {
      // Act
      PieceRealization result = _realizer.RealizePiece(context, _map.Map, index, _map.Map.Pieces[index], key);

      // Assert: The expected outcome, and the same result as the old realizer's.
      Assert.Equal(outcome, result.Outcome);
      Assert.Equal(old.RealizePiece(ThrowingContext(), _map.Map, index, _map.Map.Pieces[index], key), result);
    }
    _realizer.FinishChunk(context);
    // Assert: Nothing waits for the chunk's end either.
    Assert.False(context.HasChunkEntity);
  }

  /// <summary>
  /// Without a catalog nobody can tell what a piece is, so every piece is unknown, also one whose key has a shape of its own.
  /// </summary>
  [Fact]
  public void RealizePiece_WorldWithoutCatalog_AllUnknown()
  {
    // Arrange
    var context = new RealizerContext(() => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned),
                                      () => throw new InvalidOperationException(Spawned), catalog: null);
    LilMap stairs = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;
    int wall = AddPanel(0);

    foreach (ILevelRealizer realizer in new ILevelRealizer[] { _realizer, new PlaceholderRealizer() })
    {
      // Act + Assert
      Assert.Equal(PieceRealization.Unknown, Realize(realizer, context, wall));
      Assert.Equal(PieceRealization.Unknown, realizer.RealizePiece(context, stairs, 0, stairs.Pieces[0], DebugAssetCatalog.StairsStraightKey));
      realizer.FinishChunk(context);
    }
    Assert.False(context.HasChunkEntity, "Something was spawned.");
  }

  /// <summary>
  /// In a generated room, every panel, half panel and filler can be drawn, and each kind occurs.
  /// </summary>
  [Fact]
  public void RealizePiece_GeneratedRoom_DrawsEverySurface()
  {
    // Arrange
    LilWorld world = GeneratedRooms.Steps("surfaces").Last();
    ThmCatalog catalog = world.Meta.Catalog!;
    LilMap map = world.Map!;
    RealizerContext context = ThrowingContext(catalog);
    var counts = new Dictionary<EnThmAssetKind, int>();

    foreach (LilPiece piece in map.Pieces)
    {
      string key = map.Strings[piece.AssetKey];
      if (!catalog.Assets.Assets.TryGetValue(key, out ThmAsset? asset) || !SurfacePieceReader.IsSurface(asset.Kind)) continue;

      // Act
      PieceRealization result = _realizer.RealizePiece(context, map, 0, piece, key);

      // Assert: Drawn, not left to boxes (which would throw).
      Assert.True(result.Outcome == EnPieceOutcome.Drawn, $"{key}: {result.Outcome}, {result.Problem}");
      counts[asset.Kind] = counts.GetValueOrDefault(asset.Kind) + 1;
    }
    Assert.Equal([EnThmAssetKind.Panel, EnThmAssetKind.HalfPanel, EnThmAssetKind.Filler], counts.Keys.Order());
  }

  /// <summary>
  /// A tilted wall can't be made of rectangles, so the old realizer draws it at once.
  /// </summary>
  [Fact]
  public void RealizePiece_TiltedWall_IsDrawnByTheOldRealizer()
  {
    // Arrange
    int tilted = _map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Facade,
                               rotation: NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f));

    // Act + Assert: Asked to spawn at once.
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(() => Realize(_realizer, ThrowingContext(), tilted)).Message);
  }

  /// <summary>
  /// A door is reported under the same kind as by the old realizer, but spawns nothing until the chunk ends. Turned a little, it
  /// can't be made of rectangles, so the old realizer draws it at once.
  /// </summary>
  [Fact]
  public void RealizePiece_Door_WaitsForTheChunksEndUnlessTurned()
  {
    // Arrange
    LilMap map = Conversion.OpeningPieceReaderTests.BuildMap().Map;
    LilPiece door = map.Pieces[0];
    RealizerContext context = ThrowingContext();

    // Act + Assert: Along the axes.
    Assert.Equal(PieceRealization.Drawn(PlaceholderRealizer.OpeningKind), _realizer.RealizePiece(context, map, 0, door, DebugAssetCatalog.DoorKey));
    AssertSpawns(context);

    // Act + Assert: Turned.
    door.Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f);
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(
      () => _realizer.RealizePiece(ThrowingContext(), map, 0, door, DebugAssetCatalog.DoorKey)).Message);
  }

  /// <summary>
  /// The glass of a window isn't made of rectangles: it is spawned at once.
  /// </summary>
  [Fact]
  public void RealizePiece_Window_SpawnsItsGlass()
  {
    // Arrange
    LilMap map = Conversion.OpeningPieceReaderTests.BuildMap().Map;

    // Act + Assert: Asked to spawn at once.
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(
      () => _realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], DebugAssetCatalog.WindowKey)).Message);
  }

  /// <summary>
  /// Stairs are reported under the same kind as by the old realizer, but spawn nothing until the chunk ends. Turned a little,
  /// they can't be made of rectangles, so the old realizer draws them at once.
  /// </summary>
  [Fact]
  public void RealizePiece_Stairs_WaitForTheChunksEndUnlessTurned()
  {
    // Arrange
    LilMap map = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;
    LilPiece stairs = map.Pieces[0];
    RealizerContext context = ThrowingContext();

    // Act + Assert: Along the axes.
    Assert.Equal(PieceRealization.Drawn(PlaceholderRealizer.FeatureKind),
                 _realizer.RealizePiece(context, map, 0, stairs, DebugAssetCatalog.StairsStraightKey));
    AssertSpawns(context);

    // Act + Assert: Turned.
    stairs.Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f);
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(
      () => _realizer.RealizePiece(ThrowingContext(), map, 0, stairs, DebugAssetCatalog.StairsStraightKey)).Message);
  }

  /// <summary>
  /// A staircase key over a sound feature of another kind is reported as by the old realizer.
  /// </summary>
  [Fact]
  public void RealizePiece_KeyOfAnotherFeature_ReportsLikeTheOldRealizer()
  {
    // Arrange: Stairs under a ladder's key.
    LilMap map = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;

    // Act
    PieceRealization result = _realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], DebugAssetCatalog.LadderKey);

    // Assert: Broken, with the old realizer's result.
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Equal(new PlaceholderRealizer().RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], DebugAssetCatalog.LadderKey), result);
  }

  /// <summary>
  /// A chunk whose sides are all hidden, or without any piece, gets no entity.
  /// </summary>
  [Fact]
  public void FinishChunk_NothingVisible_TouchesNothing()
  {
    // Arrange
    RealizerContext hidden = ThrowingContext(), empty = ThrowingContext();
    Assert.Equal(EnPieceOutcome.Drawn, Realize(_realizer, hidden, AddPanel(0, isVisible: false)).Outcome);

    // Act + Assert: The contexts would throw.
    _realizer.FinishChunk(hidden);
    _realizer.FinishChunk(empty);
    Assert.False(hidden.HasChunkEntity || empty.HasChunkEntity);
  }

  /// <summary>
  /// The rectangles of a chunk that was never finished don't reach the next one, whether that has pieces or not.
  /// </summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void UnfinishedChunk_LeavesNothingToTheNext(bool hasPieces)
  {
    // Arrange: A chunk broken off after a visible wall.
    int visible = AddPanel(0), hidden = AddPanel(1, isVisible: false);
    Realize(_realizer, ThrowingContext(), visible);
    RealizerContext next = ThrowingContext();

    // Act
    if (hasPieces) Realize(_realizer, next, hidden);
    _realizer.FinishChunk(next);

    // Assert: Nothing spawned: the visible wall is gone.
    Assert.False(next.HasChunkEntity);
  }

  /// <summary>
  /// After an exception while a chunk is finished, and after a clear, its rectangles are gone.
  /// </summary>
  [Fact]
  public void FailedFinishAndClear_DropTheRectangles()
  {
    // Arrange
    int visible = AddPanel(0);
    RealizerContext context = ThrowingContext();
    Realize(_realizer, context, visible);

    // Act + Assert: The first call fails; the second has nothing left to spawn.
    AssertSpawns(context);
    _realizer.FinishChunk(context);

    // Act + Assert: The same after a clear.
    Realize(_realizer, context, visible);
    _realizer.Clear();
    _realizer.FinishChunk(context);
  }

  /// <summary>
  /// Finishing a draw with nothing drawn needs no engine.
  /// </summary>
  [Fact]
  public void FinishDraw_NothingDrawn_DoesNotThrow()
  {
    // Act + Assert: No exception.
    _realizer.FinishDraw(null, hasPieces: false);
  }
}
