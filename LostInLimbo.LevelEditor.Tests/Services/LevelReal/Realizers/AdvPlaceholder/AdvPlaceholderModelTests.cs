using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Headless tests for how <see cref="AdvPlaceholderRealizer"/> draws models: spawned for real under a chunk entity, but without
/// anything in them. Unit meshes and flat materials need a graphics device, so asking for them throws.
/// </summary>
public sealed class AdvPlaceholderModelTests
{
  /// <summary>Message of a context that was asked for a unit mesh or a flat material.</summary>
  private const string Spawned = "spawned";

  /// <summary>Id and URL of the test model.</summary>
  private const string ModelId = "props/thing", ModelUrl = "Game/AdvPlaceholder/Models/props/thing/thing";

  /// <summary>Realizer under test.</summary>
  private readonly AdvPlaceholderRealizer _realizer = new();

  /// <summary>Models it can load.</summary>
  private readonly FakeModels _models = new();

  /// <summary>Entity of the chunk.</summary>
  private readonly Entity _chunk = new("Chunk");

  /// <summary>Warnings so far.</summary>
  private readonly List<string> _warnings = [];

  /// <summary>Models and shared materials by URL.</summary>
  private sealed class FakeModels : ILevelModels
  {
    /// <summary>The models there are.</summary>
    public Dictionary<string, Model> Models { get; } = [];

    /// <summary>The materials there are, by URL, color and wear.</summary>
    public Dictionary<(string Url, Color Tint, WearSet? Wear), Material> Materials { get; } = [];

    /// <inheritdoc />
    public Model? GetModel(string url) => Models.GetValueOrDefault(url);

    /// <inheritdoc />
    public Material? GetMaterial(string url, Color tint, WearSet? wear) => Materials.GetValueOrDefault((url, tint, wear));
  }

  /// <summary>Adds the test model.</summary>
  /// <param name="slots">Number of its slots, each with a material of its own.</param>
  /// <param name="size">Its size along all axes, from the pivot upward and centered, meters.</param>
  private Model AddModel(int slots, float size = 0.4f)
  {
    var model = new Model { BoundingBox = new BoundingBox(new Vector3(-size / 2, 0, -size / 2), new Vector3(size / 2, size, size / 2)) };
    for (int slot = 0; slot < slots; slot++) model.Materials.Add(new MaterialInstance(new Material()));
    return _models.Models[ModelUrl] = model;
  }

  /// <summary>The test catalog with the test model for one asset.</summary>
  private static ThmCatalog WithModel(string key, ThmCatalog? catalog = null)
  {
    catalog ??= TestCatalogs.Surfaces();
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets);
    assets[key] = assets[key] with { Model = ModelId };
    return ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []);
  }

  /// <summary>Creates a context for a chunk.</summary>
  private RealizerContext Context(ThmCatalog catalog, LilMap map) => new(
    () => _chunk, () => throw new InvalidOperationException(Spawned), () => throw new InvalidOperationException(Spawned), () => _models, catalog,
    new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(map, catalog)), _warnings.Add);

  /// <summary>Asserts that a piece is drawn without its model, which needs unit meshes at once.</summary>
  private void AssertDrawnAsBefore(ThmCatalog catalog, LilMap map, string key) =>
    Assert.Equal(Spawned, Assert.Throws<InvalidOperationException>(() => _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], key)).Message);

  /// <summary>
  /// A thing with a model is drawn as it, at the place of its piece, with the model's own materials. The size of a thing is
  /// fixed, so a scale of the piece changes nothing.
  /// </summary>
  [Fact]
  public void RealizePiece_EntityWithModel_SpawnsIt()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    LilPiece piece = map.Pieces[0];
    piece.Position = new NumVector3(1, 2, 3);
    piece.Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f);
    ThmCatalog catalog = WithModel(TestCatalogs.ChairKey);
    Model model = AddModel(slots: 2);
    RealizerContext context = Context(catalog, map);

    // Act
    PieceRealization result = _realizer.RealizePiece(context, map, 0, piece, TestCatalogs.ChairKey);
    _realizer.FinishLayer(context);

    // Assert
    Assert.Equal(PieceRealization.Drawn("entity (model)"), result);
    Entity entity = Assert.Single(_chunk.GetChildren());
    Assert.Equal(new Vector3(1, 3, -2), entity.Transform.Position);
    Assert.Equal(LevelCoordinates.ToStrideRotation(piece.Rotation), entity.Transform.Rotation);
    Assert.Equal(Vector3.One, entity.Transform.Scale);
    ModelComponent component = entity.Get<ModelComponent>();
    Assert.Same(model, component.Model);
    Assert.Empty(component.Materials);
    Assert.True(component.IsShadowCaster);
    Assert.Empty(_warnings);
    // Assert: The camera can find it.
    Assert.InRange(context.Bounds.Minimum.Y, 2.99f, 3.01f);
    Assert.InRange(context.Bounds.Maximum.Y, 3.39f, 3.41f);
  }

  /// <summary>
  /// A thing without a model is drawn as before, and nobody asks for one.
  /// </summary>
  [Fact]
  public void RealizePiece_NoModel_DrawnAsBefore()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;

    // Act + Assert
    AssertDrawnAsBefore(TestCatalogs.Surfaces(), map, TestCatalogs.ChairKey);
    Assert.Empty(_warnings);
  }

  /// <summary>
  /// The light of a lamp stays, and its model doesn't stand in it.
  /// </summary>
  [Fact]
  public void RealizePiece_LampWithModel_KeepsItsLight()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    AddModel(slots: 2);

    // Act
    PieceRealization result = _realizer.RealizePiece(Context(WithModel(TestCatalogs.LampKey), map), map, 0, map.Pieces[0], TestCatalogs.LampKey);

    // Assert
    Assert.Equal(EnPieceOutcome.Drawn, result.Outcome);
    Assert.Equal(2, _chunk.GetChildren().Count());
    Assert.Single(_chunk.GetChildren(), child => child.Get<LightComponent>() != null);
    Assert.False(_chunk.GetChildren().Select(child => child.Get<ModelComponent>()).OfType<ModelComponent>().Single().IsShadowCaster);
  }

  /// <summary>
  /// Parts of a door are drawn at once as models, also stretched ones, with their piece's scale.
  /// </summary>
  [Fact]
  public void RealizePiece_DoorPartsWithModel_SpawnThem()
  {
    // Arrange: The lining is the third piece; it is stretched through the wall, along Y of the library.
    var doors = new OpeningMap();
    int[] pieces = doors.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway).Pieces;
    AddModel(slots: 1);

    foreach ((int index, string kind) in new[] { (pieces[0], "opening (model)"), (pieces[2], "opening part (model)"), (pieces[3], "opening part (model)") })
    {
      string key = doors.KeyOf(index);

      // Act
      PieceRealization result = _realizer.RealizePiece(Context(WithModel(key), doors.Map), doors.Map, index, doors.Map.Pieces[index], key);

      // Assert
      Assert.Equal(PieceRealization.Drawn(kind), result);
      Entity entity = _chunk.GetChildren().Last();
      Assert.NotNull(entity.Get<ModelComponent>());
      Assert.Equal(LevelCoordinates.ToStrideScale(doors.Map.Pieces[index].Scale), entity.Transform.Scale);
    }
    Assert.Equal(3, _chunk.GetChildren().Count());
    Assert.Empty(_warnings);
  }

  /// <summary>
  /// A threshold with a model is drawn as it, stretched over the gap below the door by the scale of its piece. Its slots take the
  /// floors on both sides, so none keeps the model's own material.
  /// </summary>
  [Fact]
  public void RealizePiece_ThresholdWithModel_SpawnsIt()
  {
    // Arrange: The model fills the box of the asset, from the lower corner in the middle of the wall.
    (OpeningMap doors, int threshold) = DoorWithThreshold();
    LilPiece piece = doors.Map.Pieces[threshold];
    ThmCatalog catalog = WithModel(TestCatalogs.ThresholdKey, TestCatalogs.WithParams(TestCatalogs.Wood, ("color", "#102030"), (ModelLook.MaterialParameter, "wood")));
    Model model = AddModel(slots: 2);
    model.BoundingBox = new BoundingBox(new Vector3(0, 0, -0.5f), new Vector3(1, 1, 0.5f));
    var wood = new Material();
    _models.Materials[("Game/AdvPlaceholder/Materials/wood/wood", new Color(0x10, 0x20, 0x30), null)] = wood;

    // Act
    PieceRealization result = _realizer.RealizePiece(Context(catalog, doors.Map), doors.Map, threshold, piece, TestCatalogs.ThresholdKey);

    // Assert
    Assert.Equal(PieceRealization.Drawn("threshold (model)"), result);
    Entity entity = Assert.Single(_chunk.GetChildren());
    Assert.Equal(LevelCoordinates.ToStridePosition(piece.Position), entity.Transform.Position);
    Assert.Equal(new Vector3(0.84f, 0.015f, 0.2f), entity.Transform.Scale);
    Assert.Same(model, entity.Get<ModelComponent>().Model);
    Assert.Equal([wood, wood], entity.Get<ModelComponent>().Materials.Values);
    Assert.Empty(_warnings);
  }

  /// <summary>
  /// While its model is missing, a threshold is a box, drawn at the end of the chunk like everything made of rectangles.
  /// </summary>
  [Fact]
  public void RealizePiece_ThresholdWithoutItsModel_IsBox()
  {
    // Arrange
    (OpeningMap doors, int threshold) = DoorWithThreshold();
    RealizerContext context = Context(WithModel(TestCatalogs.ThresholdKey), doors.Map);

    // Act
    PieceRealization result = _realizer.RealizePiece(context, doors.Map, threshold, doors.Map.Pieces[threshold], TestCatalogs.ThresholdKey);

    // Assert
    Assert.Equal(PieceRealization.Drawn("threshold"), result);
    Assert.Empty(_chunk.GetChildren());
    Assert.NotEmpty(_realizer.CollectedSurfaces);
  }

  /// <summary>Creates a door with a threshold in a wall 0.2 m thick.</summary>
  /// <returns>The map, and the index of the threshold's piece.</returns>
  private static (OpeningMap Doors, int Threshold) DoorWithThreshold()
  {
    var doors = new OpeningMap();
    int opening = doors.AddOpening(TestCatalogs.DoorKey, new LilPoint(0, 0, 0), kind: EnOpeningKind.Doorway).Id;
    return (doors, doors.AddPiece(opening, TestCatalogs.ThresholdKey, new NumVector3(0.08f, 0, 0.125f), scale: new NumVector3(0.84f, 0.2f, 0.015f),
                                  materials: (TestCatalogs.Wood, TestCatalogs.Wood)));
  }

  /// <summary>
  /// A shared material in the catalog's color and with its wear takes the place of the model's own, for that slot only.
  /// </summary>
  [Fact]
  public void RealizePiece_SharedMaterial_ReplacesOwn()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    ThmCatalog catalog = WithModel(TestCatalogs.ChairKey, TestCatalogs.WithParams(TestCatalogs.Wood, ("color", "#102030"), (ModelLook.MaterialParameter, "wood"),
                                                                                      (WearSets.WearParameter, "wood_paint")));
    AddModel(slots: 2);
    var wood = new Material();
    _models.Materials[("Game/AdvPlaceholder/Materials/wood/wood", new Color(0x10, 0x20, 0x30), WearSets.WoodPaint)] = wood;

    // Act
    _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], TestCatalogs.ChairKey);

    // Assert
    KeyValuePair<int, Material> replaced = Assert.Single(Assert.Single(_chunk.GetChildren()).Get<ModelComponent>().Materials);
    Assert.Equal(0, replaced.Key);
    Assert.Same(wood, replaced.Value);
  }

  /// <summary>
  /// A shared material that doesn't exist is told once, and the flat color is asked for instead.
  /// </summary>
  [Fact]
  public void RealizePiece_SharedMaterialMissing_FlatColorAndOneWarning()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    ThmCatalog catalog = WithModel(TestCatalogs.ChairKey, TestCatalogs.WithParams(TestCatalogs.Wood, (ModelLook.MaterialParameter, "wood")));
    AddModel(slots: 2);

    // Act: Twice. The flat material needs a graphics device.
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);

    // Assert
    Assert.Contains("Materials/wood/wood", Assert.Single(_warnings));
  }

  /// <summary>
  /// A wear that doesn't exist is told once per level, and the shared material is used without it.
  /// </summary>
  [Fact]
  public void RealizePiece_UnknownWear_OneWarningAndStaysNew()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    ThmCatalog catalog = WithModel(TestCatalogs.ChairKey, TestCatalogs.WithParams(TestCatalogs.Wood, ("color", "#102030"), (ModelLook.MaterialParameter, "wood"),
                                                                                      (WearSets.WearParameter, "marble")));
    AddModel(slots: 2);
    _models.Materials[("Game/AdvPlaceholder/Materials/wood/wood", new Color(0x10, 0x20, 0x30), null)] = new Material();

    // Act: Two pieces of the level.
    for (int i = 0; i < 2; i++)
      Assert.Equal(EnPieceOutcome.Drawn, _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], TestCatalogs.ChairKey).Outcome);

    // Assert
    Assert.Contains("unknown wear 'marble'", Assert.Single(_warnings));
  }

  /// <summary>
  /// A model that can't be used is told once per level, and the piece is drawn as before.
  /// </summary>
  /// <param name="slots">Slots of the model.</param>
  /// <param name="size">Its size, meters.</param>
  /// <param name="reason">Part of the warning.</param>
  [Theory]
  [InlineData(1, 0.4f, "slot")]
  [InlineData(2, 0.6f, "sticks out")]
  public void RealizePiece_UnusableModel_DrawnAsBeforeWithOneWarning(int slots, float size, string reason)
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    ThmCatalog catalog = WithModel(TestCatalogs.ChairKey);
    AddModel(slots, size);

    // Act: Two pieces of the level.
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);

    // Assert
    Assert.Empty(_chunk.GetChildren());
    Assert.Contains(reason, Assert.Single(_warnings));

    // Act + Assert: The next level tells it again.
    _realizer.Clear();
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);
    Assert.Equal(2, _warnings.Count);
  }

  /// <summary>
  /// Models that don't exist are told at the end of a draw, in one line for all, and again only when a later draw needs more. The
  /// pieces are drawn as before.
  /// </summary>
  [Fact]
  public void FinishDraw_MissingModels_OneLineWithTheirNumber()
  {
    // Arrange: Two things with models that nobody has made yet.
    ThmCatalog catalog = TestCatalogs.Surfaces();
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets);
    assets[TestCatalogs.ChairKey] = assets[TestCatalogs.ChairKey] with { Model = "props/chair" };
    assets[TestCatalogs.LampKey] = assets[TestCatalogs.LampKey] with { Model = "props/lamp" };
    catalog = ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []);
    LilMap map = EntityPieceReaderTests.BuildMap().Map;

    // Act: The same thing twice.
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);

    // Assert: Nothing before the draw ends, then one line; nothing new, nothing told.
    Assert.Empty(_warnings);
    _realizer.FinishDraw(null, false);
    _realizer.FinishDraw(null, false);
    Assert.StartsWith("1 model(s)", Assert.Single(_warnings));
    Assert.Contains("Game/AdvPlaceholder/Models/props/chair/chair", _warnings[0]);

    // Act + Assert: A later draw needs another one.
    AssertDrawnAsBefore(catalog, map, TestCatalogs.LampKey);
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);
    _realizer.FinishDraw(null, false);
    Assert.Equal(2, _warnings.Count);
    Assert.StartsWith("2 model(s)", _warnings[1]);

    // Act + Assert: The next level counts afresh.
    _realizer.Clear();
    AssertDrawnAsBefore(catalog, map, TestCatalogs.LampKey);
    _realizer.FinishDraw(null, false);
    Assert.StartsWith("1 model(s)", _warnings[2]);
  }

  /// <summary>
  /// The model of a window or casement has its own glass, with its shared material. The editor adds no pane, for which it would need a
  /// unit mesh.
  /// </summary>
  /// <param name="windowKey">Asset of the window.</param>
  /// <param name="part">Number of the piece with glass.</param>
  [Theory]
  [InlineData(TestCatalogs.WindowKey, 0)]
  [InlineData(TestCatalogs.CasementWindowKey, 1)]
  public void RealizePiece_GlazedModel_HasItsOwnPane(string windowKey, int part)
  {
    // Arrange
    var windows = new OpeningMap();
    int index = windows.AddOpening(windowKey, new LilPoint(0, 0, 0)).Pieces[part];
    string key = windows.KeyOf(index);
    Model model = AddModel(slots: 2);
    model.BoundingBox = new BoundingBox(new Vector3(0, 0, -0.03f), new Vector3(0.9f, 0.9f, 0));
    // Its first slot is the glass.
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wallpaper, ("color", "#A0C8EB"), (ModelLook.MaterialParameter, "glass/clear"), (MaterialOpacity.OpacityParameter, "0.3"));
    var glass = new Material();
    _models.Materials[("Game/AdvPlaceholder/Materials/glass/clear/clear", new Color(0xA0, 0xC8, 0xEB), null)] = glass;

    // Act
    PieceRealization result = _realizer.RealizePiece(Context(WithModel(key, catalog), windows.Map), windows.Map, index, windows.Map.Pieces[index], key);

    // Assert
    Assert.Equal(EnPieceOutcome.Drawn, result.Outcome);
    Entity entity = Assert.Single(_chunk.GetChildren());
    Assert.Empty(entity.GetChildren());
    ModelComponent component = entity.Get<ModelComponent>();
    Assert.Same(model, component.Model);
    Assert.Same(glass, Assert.Single(component.Materials).Value);
    Assert.Empty(_warnings);
  }

  /// <summary>
  /// The frame of a window that opens has no glass of its own, so nothing but the model is spawned.
  /// </summary>
  [Fact]
  public void RealizePiece_FrameWithoutGlass_OnlyTheModel()
  {
    // Arrange
    var windows = new OpeningMap();
    int index = windows.AddOpening(TestCatalogs.CasementWindowKey, new LilPoint(0, 0, 0)).Pieces[0];
    AddModel(slots: 1);

    // Act
    PieceRealization result = _realizer.RealizePiece(Context(WithModel(TestCatalogs.CasementWindowKey), windows.Map), windows.Map, index, windows.Map.Pieces[index],
                                                    TestCatalogs.CasementWindowKey);

    // Assert
    Assert.Equal(PieceRealization.Drawn("opening (model)"), result);
    Assert.Empty(Assert.Single(_chunk.GetChildren()).GetChildren());
  }

  /// <summary>
  /// A broken piece is reported with the same words, whether its asset has a model or not, and nothing is drawn.
  /// </summary>
  [Fact]
  public void RealizePiece_BrokenPiece_ReportedAsBefore()
  {
    // Arrange: A look that the chair doesn't have.
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    LilPiece piece = map.Pieces[0];
    piece.Variant = 9;
    AddModel(slots: 2);
    PieceRealization expected = _realizer.RealizePiece(Context(TestCatalogs.Surfaces(), map), map, 0, piece, TestCatalogs.ChairKey);

    // Act
    PieceRealization result = _realizer.RealizePiece(Context(WithModel(TestCatalogs.ChairKey), map), map, 0, piece, TestCatalogs.ChairKey);

    // Assert
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Equal(expected, result);
    Assert.Empty(_chunk.GetChildren());
  }
}
