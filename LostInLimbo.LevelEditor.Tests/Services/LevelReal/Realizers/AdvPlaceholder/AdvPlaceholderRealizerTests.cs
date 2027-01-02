using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using Stride.Rendering.Lights;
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

  /// <summary>
  /// Creates a context that throws when something is spawned, by default with the catalog of the test map's pieces and without
  /// openings.
  /// </summary>
  private static RealizerContext ThrowingContext(ThmCatalog? catalog = null, LilMap? map = null) => new(
    () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned),
    () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), catalog ?? TestCatalogs.Surfaces(),
    new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(map ?? new LilMap(), catalog ?? TestCatalogs.Surfaces())));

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
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(() => _realizer.FinishLayer(context)).Message);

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
      (wall, TestCatalogs.DoorKey, EnPieceOutcome.Broken), (wall, TestCatalogs.LeafKey, EnPieceOutcome.Broken),
      (wall, TestCatalogs.ThresholdKey, EnPieceOutcome.Broken), (wall, TestCatalogs.LockKey, EnPieceOutcome.Broken), (wall, TestCatalogs.ChairKey, EnPieceOutcome.Broken),
      (wall, TestCatalogs.LadderKey, EnPieceOutcome.Broken), (wall, TestCatalogs.RampKey, EnPieceOutcome.Broken), (wall, "test.unknown", EnPieceOutcome.Unknown),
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
    _realizer.FinishLayer(context);
    // Assert: Nothing waits for the chunk's end either.
    Assert.False(context.HasLayerEntity);
  }

  /// <summary>
  /// Without a catalog nobody can tell what a piece is, so every piece is unknown, also one whose key has a shape of its own.
  /// </summary>
  [Fact]
  public void RealizePiece_WorldWithoutCatalog_AllUnknown()
  {
    // Arrange
    var context = new RealizerContext(() => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned),
                                      () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), catalog: null, new Lazy<OpeningPieceIndex>(() => throw new InvalidOperationException("indexed")));
    LilMap stairs = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;
    int wall = AddPanel(0);

    foreach (ILevelRealizer realizer in new ILevelRealizer[] { _realizer, new PlaceholderRealizer() })
    {
      // Act + Assert
      Assert.Equal(PieceRealization.Unknown, Realize(realizer, context, wall));
      Assert.Equal(PieceRealization.Unknown, realizer.RealizePiece(context, stairs, 0, stairs.Pieces[0], TestCatalogs.StairsKey));
      realizer.FinishLayer(context);
    }
    Assert.False(context.HasLayerEntity, "Something was spawned.");
  }

  /// <summary>
  /// In a generated room both realizers know every piece and can draw it, and every kind the room is made of occurs.
  /// </summary>
  [Fact]
  public void RealizePiece_GeneratedRoom_DrawsEveryPiece()
  {
    // Arrange
    LilWorld world = GeneratedRooms.Steps("surfaces").Last();
    ThmCatalog catalog = world.Meta.Catalog!;
    LilMap map = world.Map!;
    RealizerContext context = ThrowingContext(catalog, map);
    var kinds = new HashSet<string>();

    for (int index = 0; index < map.Pieces.Count; index++)
    {
      LilPiece piece = map.Pieces[index];
      string key = map.Strings[piece.AssetKey];
      foreach (ILevelRealizer realizer in new ILevelRealizer[] { _realizer, new PlaceholderRealizer() })
      {
        try
        {
          // Act
          PieceRealization result = realizer.RealizePiece(context, map, index, piece, key);

          // Assert: Drawn as rectangles.
          Assert.True(result.Outcome == EnPieceOutcome.Drawn, $"{key}: {result.Outcome}, {result.Problem}");
          kinds.Add(result.Kind!);
        }
        catch (InvalidOperationException exception) when (exception.Message == Spawned)
        {
          // Drawn at once. The new realizer does this only for glass, for models and for what isn't part of the building.
          ThmAsset asset = catalog.Assets.Assets[key];
          Assert.True(realizer != _realizer || asset.Kind == EnThmAssetKind.Entity || asset.Model != null || key.StartsWith("debug.geo.window", StringComparison.Ordinal), $"{key} isn't made of rectangles.");
        }
      }
    }
    Assert.Superset(new HashSet<string> { "panel", "half panel", "filler", "opening", "opening part", "threshold" }, kinds);
  }

  /// <summary>Levels generated with each builder of the editor's catalogs.</summary>
  private const int LevelsPerBuilder = 3;

  /// <summary>Has no models.</summary>
  private sealed class NoModels : ILevelModels
  {
    /// <inheritdoc />
    public Model? GetModel(string url) => null;

    /// <inheritdoc />
    public Model? GetModel(string url, IReadOnlyList<bool?> castsShadow) => null;

    /// <inheritdoc />
    public LampPicture? GetLightPicture(string url) => null;

    /// <inheritdoc />
    public Material? GetMaterial(string url, Color tint, WearSet? wear, TextureArea? picture) => null;
  }

  /// <summary>
  /// Both realizers draw every piece of the levels of the editor's own catalogs, whatever builder made them, also without a single
  /// model. Nothing is wrong with their shapes, patterns and names of models.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  /// <param name="builder">Name of the builder.</param>
  [Theory]
  [MemberData(nameof(CatalogFilesTests.OwnBuilders), MemberType = typeof(CatalogFilesTests))]
  public void RealizePiece_OwnCatalogs_DrawsEveryPiece(string id, string builder)
  {
    // Arrange
    ThmCatalog catalog = CatalogFiles.Load(ThemeCatalogs.Find(id)!).Catalog!;
    var warnings = new List<string>();

    for (int seed = 0; seed < LevelsPerBuilder; seed++)
    {
      LilMap map = GeneratedRooms.Steps($"draw-{seed}", catalog, new CnfMapStart { Builder = builder }).Last().Map!;
      var openings = new Lazy<OpeningPieceIndex>(new OpeningPieceIndex(map, catalog));
      foreach (ILevelRealizer realizer in new ILevelRealizer[] { _realizer, new PlaceholderRealizer() })
      {
        Assert.True(realizer.Draws(id), realizer.Name);
        var context = new RealizerContext(() => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned),
                                          () => throw new InvalidOperationException(Spawned), () => new NoModels(), catalog, openings, warnings.Add);
        for (int index = 0; index < map.Pieces.Count; index++)
        {
          LilPiece piece = map.Pieces[index];
          if (PoiMarkers.IsPoi(map, piece)) continue; // drawn by the overlay
          string key = map.Strings[piece.AssetKey];
          try
          {
            // Act
            PieceRealization result = realizer.RealizePiece(context, map, index, piece, key);

            // Assert
            Assert.True(result.Outcome == EnPieceOutcome.Drawn, $"{realizer.Name}, seed {seed}, {key}: {result.Outcome}, {result.Problem}");
          }
          catch (InvalidOperationException exception) when (exception.Message == Spawned)
          {
            // Drawn at once.
          }
        }
      }
    }
    Assert.Empty(warnings);
  }

  /// <summary>
  /// A dressing whose material asks for a sphere is drawn at once: it isn't made of rectangles. One with an unknown shape stays a box,
  /// which is told once per level.
  /// </summary>
  [Fact]
  public void RealizePiece_DressingWithShape_SphereOrBox()
  {
    // Arrange
    var map = new OpeningMap();
    int index = map.AddPiece(map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Id, TestCatalogs.LockKey, NumVector3.Zero);
    var warnings = new List<string>();
    PieceRealization Draw(string shape)
    {
      ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialShape.ShapeParameter, shape));
      var context = new RealizerContext(() => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned),
                                        () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), catalog,
                                        new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(map.Map, catalog)), warnings.Add);
      return _realizer.RealizePiece(context, map.Map, index, map.Map.Pieces[index], TestCatalogs.LockKey);
    }

    // Act + Assert: Sphere.
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(() => Draw(MaterialShape.Sphere)).Message);
    Assert.Empty(warnings);

    // Act + Assert: Unknown, twice in one level.
    Assert.Equal(PieceRealization.Drawn("dressing"), Draw("cone"));
    Assert.Equal(PieceRealization.Drawn("dressing"), Draw("cone"));
    Assert.Contains("\"cone\"", Assert.Single(warnings));

    // Act + Assert: The next level.
    _realizer.Clear();
    Draw("cone");
    Assert.Equal(2, warnings.Count);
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
  /// The pieces of a door are reported under their kinds, but spawn nothing until the chunk ends. Turned a little, they can't be
  /// made of rectangles, so the old realizer draws them at once.
  /// </summary>
  [Fact]
  public void RealizePiece_Door_WaitsForTheChunksEndUnlessTurned()
  {
    // Arrange
    var doors = new OpeningMap();
    (int opening, int[] pieces) = doors.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway);
    int threshold = doors.AddPiece(opening, TestCatalogs.ThresholdKey, NumVector3.Zero);

    foreach ((int index, string kind) in new[] { (pieces[0], "opening"), (pieces[1], "opening part"), (pieces[3], "opening part"), (threshold, "threshold") })
    {
      LilPiece piece = doors.Map.Pieces[index];
      RealizerContext context = ThrowingContext(map: doors.Map);

      // Act + Assert: Along the axes.
      Assert.Equal(PieceRealization.Drawn(kind), _realizer.RealizePiece(context, doors.Map, index, piece, doors.KeyOf(index)));
      AssertSpawns(context);

      // Act + Assert: Turned.
      piece.Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f);
      Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(
        () => _realizer.RealizePiece(ThrowingContext(map: doors.Map), doors.Map, index, piece, doors.KeyOf(index))).Message);
    }
  }

  /// <summary>
  /// The glass of a window without a model isn't made of rectangles: it is spawned at once.
  /// </summary>
  [Fact]
  public void RealizePiece_Window_SpawnsItsGlass()
  {
    // Arrange
    var windows = new OpeningMap();
    int index = windows.AddOpening(TestCatalogs.WindowKey, new LilPoint(0, 0, 0)).Pieces[0];

    // Act + Assert: Asked to spawn at once.
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(
      () => _realizer.RealizePiece(ThrowingContext(map: windows.Map), windows.Map, index, windows.Map.Pieces[index], TestCatalogs.WindowKey)).Message);
  }

  /// <summary>
  /// A wrong opacity of glass is told once for the level shown, and keeps no window from being drawn.
  /// </summary>
  [Fact]
  public void RealizePiece_WrongOpacity_IsToldOnce()
  {
    // Arrange
    var windows = new OpeningMap();
    int index = windows.AddOpening(TestCatalogs.WindowKey, new LilPoint(0, 0, 0)).Pieces[0];
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wallpaper, (MaterialOpacity.OpacityParameter, "much"));
    var warnings = new List<string>();
    void Draw()
    {
      var context = new RealizerContext(
        () => new Entity(), () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), () => new NoModels(), catalog,
        new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(windows.Map, catalog)), warnings.Add);
      Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(
        () => _realizer.RealizePiece(context, windows.Map, index, windows.Map.Pieces[index], TestCatalogs.WindowKey)).Message);
    }

    // Act: Two layers.
    Draw();
    Draw();

    // Assert
    Assert.Contains("'much'", Assert.Single(warnings));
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
    Assert.Equal(PieceRealization.Drawn("feature"),
                 _realizer.RealizePiece(context, map, 0, stairs, TestCatalogs.StairsKey));
    AssertSpawns(context);

    // Act + Assert: Turned.
    stairs.Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f);
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(
      () => _realizer.RealizePiece(ThrowingContext(), map, 0, stairs, TestCatalogs.StairsKey)).Message);
  }

  /// <summary>
  /// Stairs and ladders are known by the feature in the map: with any asset they give the same rectangles as with that of the
  /// placeholder catalog. Other stairs are plain boxes.
  /// </summary>
  /// <param name="kind">Kind of the feature.</param>
  /// <param name="shape">Its shape.</param>
  /// <param name="hasOwnShape">Whether it is drawn as more than a box.</param>
  [Theory]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, true)]
  [InlineData(EnFeatureKind.Ladder, EnFeatureShape.None, true)]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.UTurn, false)]
  [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Spiral, false)]
  public void RealizePiece_Feature_IsDrawnByItsKindNotItsKey(EnFeatureKind kind, EnFeatureShape shape, bool hasOwnShape)
  {
    // Arrange: The assets of stairs, ladder and one with a key nobody knows, all with the same box and material.
    const string otherKey = "home.stairs.oak";
    ThmCatalog catalog = TestCatalogs.Surfaces();
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets) { [otherKey] = catalog.Assets.Assets[TestCatalogs.StairsKey] };
    catalog = ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []);
    LilMap map = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;
    (map.Features[0].Kind, map.Features[0].Shape) = (kind, shape);

    foreach (string key in new[] { TestCatalogs.StairsKey, TestCatalogs.LadderKey, otherKey })
    {
      // Act
      RealizerContext context = ThrowingContext(catalog, map);
      PieceRealization result = _realizer.RealizePiece(context, map, 0, map.Pieces[0], key);

      // Assert: Collected; steps have edges and ladders rungs, a box has neither.
      Assert.Equal(PieceRealization.Drawn("feature"), result);
      string[] surfaces = [.. _realizer.CollectedSurfaces];
      string expected = kind == EnFeatureKind.Ladder ? SurfacePatterns.RungOf(TestCatalogs.Wood) : SurfacePatterns.EdgeOf(TestCatalogs.Wood);
      Assert.True(surfaces.Contains(expected) == hasOwnShape, $"{key}: {string.Join(", ", surfaces)}");
      _realizer.Clear();
    }
  }

  /// <summary>
  /// Pieces with different color seeds are never collected together, so that each keeps its color; that goes for boxes and for stairs.
  /// </summary>
  [Fact]
  public void RealizePiece_SetSeed_HasASurfaceOfItsOwn()
  {
    // Arrange: Straight stairs, which have steps and edges, and the same as a box.
    ThmCatalog catalog = TestCatalogs.WithColorSet(TestCatalogs.Wood);
    LilMap map = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;
    map.Features[0].Kind = EnFeatureKind.Stairs;
    foreach (EnFeatureShape shape in new[] { EnFeatureShape.Straight, EnFeatureShape.Spiral })
    {
      map.Features[0].Shape = shape;
      RealizerContext context = ThrowingContext(catalog, map);

      // Act: The same piece without a seed and with two seeds.
      foreach (int seed in new[] { 0, 7, -7 })
      {
        map.Pieces[0].SetSeed = seed;
        Assert.Equal(PieceRealization.Drawn("feature"), _realizer.RealizePiece(context, map, 0, map.Pieces[0], TestCatalogs.StairsKey));
      }

      // Assert
      string[] expected = [TestCatalogs.Wood, SurfacePatterns.InColorOf(TestCatalogs.Wood, 7), SurfacePatterns.InColorOf(TestCatalogs.Wood, -7)];
      if (shape == EnFeatureShape.Straight) expected = [.. expected, .. expected.Select(SurfacePatterns.EdgeOf)];
      Assert.Equal(expected.Order(StringComparer.Ordinal), _realizer.CollectedSurfaces.Order(StringComparer.Ordinal));
      _realizer.Clear();
    }
  }

  /// <summary>
  /// An unknown pattern name is logged once for the level shown, not for every chunk, and again for the next level.
  /// </summary>
  [Fact]
  public void FinishLayer_UnknownPattern_WarnsOncePerLevel()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams(PanelMap.Facade, (SurfacePatterns.PatternParameter, "marble"));
    var warnings = new List<string>();
    int panel = AddPanel(0);

    void DrawChunk()
    {
      var context = new RealizerContext(() => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned),
                                        () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), catalog, new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(_map.Map, catalog)), warnings.Add);
      Assert.Equal(PieceRealization.Drawn("panel"), Realize(_realizer, context, panel));
      AssertSpawns(context);
    }

    // Act + Assert: Two chunks of one level.
    DrawChunk();
    DrawChunk();
    Assert.Contains("'marble'", Assert.Single(warnings));

    // Act + Assert: The next level.
    _realizer.Clear();
    DrawChunk();
    Assert.Equal(2, warnings.Count);
  }

  /// <summary>
  /// A seam and a dressing are reported under their kinds, but spawn nothing until the chunk ends.
  /// </summary>
  [Fact]
  public void RealizePiece_SeamAndDressing_WaitForTheChunksEnd()
  {
    // Arrange
    var map = new OpeningMap();
    int opening = map.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0)).Id;
    int seam = map.AddPiece(opening, TestCatalogs.SeamKey, NumVector3.Zero), dressing = map.AddPiece(opening, TestCatalogs.CurtainKey, NumVector3.Zero);
    map.Map.Pieces[seam].Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(default), null, 0);

    foreach ((int index, string kind) in new[] { (seam, "seam"), (dressing, "dressing") })
    {
      // Act + Assert
      RealizerContext context = ThrowingContext(map: map.Map);
      Assert.Equal(PieceRealization.Drawn(kind), _realizer.RealizePiece(context, map.Map, index, map.Map.Pieces[index], map.KeyOf(index)));
      AssertSpawns(context);
    }
  }

  /// <summary>
  /// A piece of any kind gives the light its asset describes, once, and at once; here a ramp, whose sides wait for the chunk's end.
  /// </summary>
  [Fact]
  public void RealizePiece_FeatureWithLight_SpawnsTheLight()
  {
    // Arrange
    LilMap map = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;
    LilPiece piece = map.Pieces[0];
    (piece.Position, piece.Rotation, piece.Scale) = (NumVector3.Zero, NumQuaternion.Identity, NumVector3.One);
    var chunk = new Entity("Chunk");
    var context = new RealizerContext(() => chunk, () => throw new InvalidOperationException(Spawned),
                                      () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), TestCatalogs.Surfaces(),
                                      new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(map, TestCatalogs.Surfaces())));

    // Act
    PieceRealization result = _realizer.RealizePiece(context, map, 0, piece, TestCatalogs.RampKey);

    // Assert: At (1, 2, 1) of the library.
    Assert.Equal(PieceRealization.Drawn("feature"), result);
    Entity light = Assert.Single(Assert.Single(chunk.GetChildren()).GetChildren());
    Assert.IsType<LightPoint>(light.Get<LightComponent>().Type);
    light.Transform.UpdateWorldMatrix();
    Assert.Equal(new Vector3(1, 1, -2), light.Transform.WorldMatrix.TranslationVector);
    AssertSpawns(context);
  }

  /// <summary>
  /// A chunk whose sides are all hidden, or without any piece, gets no entity.
  /// </summary>
  [Fact]
  public void FinishLayer_NothingVisible_TouchesNothing()
  {
    // Arrange
    RealizerContext hidden = ThrowingContext(), empty = ThrowingContext();
    Assert.Equal(EnPieceOutcome.Drawn, Realize(_realizer, hidden, AddPanel(0, isVisible: false)).Outcome);

    // Act + Assert: The contexts would throw.
    _realizer.FinishLayer(hidden);
    _realizer.FinishLayer(empty);
    Assert.False(hidden.HasLayerEntity || empty.HasLayerEntity);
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
    _realizer.FinishLayer(next);

    // Assert: Nothing spawned: the visible wall is gone.
    Assert.False(next.HasLayerEntity);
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
    _realizer.FinishLayer(context);

    // Act + Assert: The same after a clear.
    Realize(_realizer, context, visible);
    _realizer.Clear();
    _realizer.FinishLayer(context);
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
