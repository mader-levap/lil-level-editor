using LostInLimbo.LevelGen.Api.Map;
using System.Runtime.CompilerServices;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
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

    /// <summary>The pictures of light there are.</summary>
    public Dictionary<string, LampPicture> LightPictures { get; } = [];

    /// <inheritdoc />
    public LampPicture? GetLightPicture(string url) => LightPictures.GetValueOrDefault(url);

    /// <inheritdoc />
    public Model? GetModel(string url) => Models.GetValueOrDefault(url);

    /// <inheritdoc />
    public Model? GetModel(string url, IReadOnlyList<bool?> castsShadow) => GetModel(url) is { } model ? ModelShadows.Copy(model, castsShadow) : null;

    /// <summary>The parts of their images that materials were asked for, in order.</summary>
    public List<TextureArea?> Pictures { get; } = [];

    /// <inheritdoc />
    public Material? GetMaterial(string url, Color tint, WearSet? wear, TextureArea? picture)
    {
      Pictures.Add(picture);
      return Materials.GetValueOrDefault((url, tint, wear));
    }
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
  /// The shared material of a slot is asked for the picture that the piece got from a texture set; a set that doesn't exist is reported and the
  /// material isn't used.
  /// </summary>
  [Fact]
  public void RealizePiece_TextureSet_AsksForThePicture()
  {
    // Arrange: A chair whose body has a texture set.
    const string named = "\"textureSet\":\"test.label\"", url = "Game/AdvPlaceholder/Materials/label/bottle/bottle";
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    AddModel(slots: 2);
    ThmCatalog catalog = WithModel(TestCatalogs.ChairKey, TestCatalogs.WithTextureSet(TestCatalogs.Wood, ("color", "#FFFFFF"), (ModelLook.MaterialParameter, "label/bottle")));
    map.Pieces[0].SetSeed = TestCatalogs.SeedForPicture(catalog, TestCatalogs.Wood, 1);
    _models.Materials[(url, Color.White, null)] = new Material();

    // Act
    _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], TestCatalogs.ChairKey);

    // Assert
    Assert.Equal([TextureArea.Of(TestCatalogs.TextureSet, TestCatalogs.TextureSet.Textures[1].Rect)], _models.Pictures);
    Assert.Empty(_warnings);

    // Act: A catalog from a file that names a set it doesn't have. Its flat color needs a graphics device.
    ThmCatalog broken = TestCatalogs.Broken(catalog, (named, named.Replace("test", "gone")));
    Assert.ThrowsAny<Exception>(() => _realizer.RealizePiece(Context(broken, map), map, 0, map.Pieces[0], TestCatalogs.ChairKey));

    // Assert: The material wasn't asked for again.
    Assert.Single(_models.Pictures);
    Assert.Contains("gone.label", Assert.Single(_warnings));
  }

  /// <summary>
  /// The light of a lamp stays, and its model doesn't stand in it. Both belong to the lamp's entity, which stands where the piece is.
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
    LampComponent lamp = Assert.Single(_chunk.GetChildren()).Get<LampComponent>();
    Assert.Equal(LevelCoordinates.ToStridePosition(map.Pieces[0].Position), lamp.Entity.Transform.Position);
    Assert.Equal(2, lamp.Entity.GetChildren().Count());
    Assert.Same(lamp.Light, Assert.Single(LevelEntities.Find<LightComponent>(_chunk)));
    ModelComponent model = Assert.Single(LevelEntities.Find<ModelComponent>(_chunk));
    Assert.False(model.IsShadowCaster);
    Assert.Equal((Vector3.Zero, Quaternion.Identity), (model.Entity.Transform.Position, model.Entity.Transform.Rotation));
    Assert.Null(lamp.Shade);
  }

  /// <summary>
  /// A lamp's light follows the first part that lets light through, if that is drawn with a material that can be damaged.
  /// </summary>
  /// <param name="through">What the catalog says about the material of the second part.</param>
  /// <param name="isShared">Whether that part has a shared material.</param>
  /// <param name="hasShade">Whether the light follows it.</param>
  [Theory]
  [InlineData("0.25", true, true)]
  [InlineData("0.25", false, false)]
  [InlineData("0", true, false)]
  [InlineData("much", true, false)]
  public void RealizePiece_LampWithShade_KnowsItsMaterial(string through, bool isShared, bool hasShade)
  {
    // Arrange: A part of wood, which is opaque, and one of concrete.
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    AddModel(slots: 2);
    List<(string, string)> parameters = [(MaterialTransmission.ThroughParameter, through), (MaterialWearSets.WearParameter, TestCatalogs.ClothWear)];
    if (isShared) parameters.Add((ModelLook.MaterialParameter, "cloth/shade"));
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Concrete, [.. parameters]);
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets);
    assets[TestCatalogs.LampKey] = assets[TestCatalogs.LampKey] with
    {
      MaterialSlots = [TestCatalogs.Fixed("foot", TestCatalogs.Wood), TestCatalogs.Fixed("shade", TestCatalogs.Concrete)],
      Variants = [],
    };
    catalog = WithModel(TestCatalogs.LampKey, ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []));
    Color color = MaterialColors.Of(catalog, TestCatalogs.Concrete);
    _models.Materials[("Game/AdvPlaceholder/Materials/cloth/shade/shade", color, TestCatalogs.Wear(TestCatalogs.ClothWear))] = new Material();

    // Act
    _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], TestCatalogs.LampKey);

    // Assert
    LampComponent lamp = Assert.Single(LevelEntities.Find<LampComponent>(_chunk));
    Assert.Equal(hasShade ? new ShadeMaterial(color, TestCatalogs.Wear(TestCatalogs.ClothWear)) : null, lamp.Shade);
  }

  /// <summary>
  /// A lamp shines through the picture of its look if there is one, turned as the lamp is. A lamp with a cone has no use for it.
  /// </summary>
  /// <param name="variant">Look of the piece.</param>
  /// <param name="isSpot">Whether the lamp shines in a cone only.</param>
  /// <param name="isShaded">Whether it shines through the picture.</param>
  [Theory]
  [InlineData(0, false, false)]
  [InlineData(1, false, true)]
  [InlineData(1, true, false)]
  public void RealizePiece_LampWithPicture_ShinesThroughIt(int variant, bool isSpot, bool isShaded)
  {
    // Arrange: Lying on its side, with its lower end toward +Y of the map; the picture belongs to the first variant.
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    LilPiece piece = map.Pieces[0];
    piece.Variant = variant;
    piece.Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitX, MathF.PI / 2);
    AddModel(slots: 2);
    var pixels = new byte[LampPicture.Width * LampPicture.Height * LampPicture.Channels];
    Array.Fill(pixels, byte.MaxValue);
    LampPicture picture = LampPicture.FromImage(pixels)!;
    _models.LightPictures[$"{ModelUrl}_light_1"] = picture;
    ThmCatalog catalog = TestCatalogs.Surfaces();
    ThmAsset lamp = catalog.Assets.Assets[TestCatalogs.LampKey];
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets)
    {
      [TestCatalogs.LampKey] = lamp with
      {
        Variants = [new()],
        Light = lamp.Light! with { Kind = isSpot ? EnThmLightKind.Spot : EnThmLightKind.Point, Direction = -NumVector3.UnitZ, Angle = isSpot ? 90 : null },
      },
    };
    catalog = WithModel(TestCatalogs.LampKey, ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []));

    // Act
    _realizer.RealizePiece(Context(catalog, map), map, 0, piece, TestCatalogs.LampKey);

    // Assert
    LampShade? shade = LampShades.Of(LevelEntities.Find<LightComponent>(_chunk).Single().Type);
    Assert.Equal(isShaded, shade != null);
    if (shade == null) return;
    Assert.Same(picture, shade.Picture);
    // +Y of the map is -Z of Stride.
    Assert.True(Vector3.Distance(-Vector3.UnitZ, shade.Down) < 1e-5f, $"Down is {shade.Down}.");
    Assert.True(Vector3.Distance(Vector3.UnitX, shade.Side) < 1e-5f, $"Side is {shade.Side}.");
  }

  /// <summary>
  /// Parts of a lamp whose material says so cast shadows, and the others still don't. The shared model stays as it is.
  /// </summary>
  [Fact]
  public void RealizePiece_LampWithShadowOfOnePart_CastsOnlyThat()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    Model model = AddModel(slots: 2);
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialShadow.CastsShadowParameter, "true"));
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets);
    assets[TestCatalogs.LampKey] = assets[TestCatalogs.LampKey] with
    {
      MaterialSlots = [TestCatalogs.Fixed("shade", TestCatalogs.Concrete), TestCatalogs.Fixed("wires", TestCatalogs.Wood)],
      Variants = [],
    };
    catalog = WithModel(TestCatalogs.LampKey, ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []));

    // Act
    _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], TestCatalogs.LampKey);

    // Assert
    ModelComponent component = LevelEntities.Find<ModelComponent>(_chunk).Single();
    Assert.True(component.IsShadowCaster);
    Assert.Equal([false, true], component.Model.Materials.Select(slot => slot.IsShadowCaster));
    Assert.All(model.Materials, slot => Assert.True(slot.IsShadowCaster));
    Assert.Empty(_warnings);
  }

  /// <summary>Key, id and URL of the test model of a moving part.</summary>
  private const string PartKey = "test.part", PartId = "props/part", PartUrl = "Game/AdvPlaceholder/Models/props/part/part";

  /// <summary>The test catalog with the test model for an entity that has a moving part.</summary>
  /// <param name="key">Key of the entity.</param>
  /// <param name="part">What it says about its part.</param>
  /// <param name="own">Asset of the part.</param>
  private static ThmCatalog WithMovingPart(string key, ThmMovingPart part, ThmAsset own)
  {
    ThmCatalog catalog = WithModel(key);
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets) { [PartKey] = own };
    assets[key] = assets[key] with { MovingParts = [part], Variants = [new()] };
    return CreateUnchecked(null, catalog.Assets with { Assets = assets }, new ThmDegeneration(), []);
  }

  /// <summary>Creates a catalog as reading a map file does: also one that <see cref="ThmCatalog.Create"/> would refuse. The library has no other way to make one.</summary>
  [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
  private static extern ThmCatalog CreateUnchecked(ThmCatalog? type, ThmAssets assets, ThmDegeneration degeneration, IEnumerable<ThmTheme> themes);

  /// <summary>Asset of a moving part with a model.</summary>
  private static ThmAsset Part() => new()
  {
    Kind = EnThmAssetKind.EntityPart, Model = PartId, Box = new LilLocalBox(new NumVector3(-0.1f, -0.1f, 0), new NumVector3(0.1f, 0.1f, 0.2f)),
    MaterialSlots = [TestCatalogs.Fixed("body", TestCatalogs.Wood)],
  };

  /// <summary>Adds the model of the moving part.</summary>
  private Model AddPartModel()
  {
    var model = new Model { BoundingBox = new BoundingBox(new Vector3(-0.1f, 0, -0.1f), new Vector3(0.1f, 0.2f, 0.1f)) };
    model.Materials.Add(new MaterialInstance(new Material()));
    return _models.Models[PartUrl] = model;
  }

  /// <summary>
  /// A moving part of an entity is drawn as a model of its own, at its place in the entity, and opens. The entity may be a lamp: then the
  /// part doesn't belong to its light. A look that the part doesn't have is no problem.
  /// </summary>
  /// <param name="key">Key of the entity.</param>
  [Theory]
  [InlineData(TestCatalogs.ChairKey)]
  [InlineData(TestCatalogs.LampKey)]
  public void RealizePiece_MovingPart_IsDrawnAndOpens(string key)
  {
    // Arrange: Turned by 90 degrees, so that the entity's X is the level's Y.
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    LilPiece piece = map.Pieces[0];
    piece.Position = new NumVector3(1, 2, 3);
    piece.Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2);
    piece.Variant = 1;
    AddModel(slots: 2);
    Model model = AddPartModel();
    ThmCatalog catalog = WithMovingPart(key, new ThmMovingPart { Asset = PartKey, Position = new NumVector3(0.1f, 0, 0.5f), Slide = new NumVector3(0.3f, 0, 0) }, Part());

    // Act
    PieceRealization result = _realizer.RealizePiece(Context(catalog, map), map, 0, piece, key);

    // Assert
    Assert.Equal(EnPieceOutcome.Drawn, result.Outcome);
    Assert.Empty(_warnings);
    LeafComponent leaf = Assert.Single(LevelEntities.Find<LeafComponent>(_chunk));
    Assert.Same(_chunk, leaf.Entity.GetParent());
    Assert.Equal((EnPieceSource.Entity, piece.Source.Id, 1), (leaf.Leaf!.Owner, leaf.Leaf.OwnerId, leaf.Leaf.Number));
    ModelComponent component = Assert.Single(LevelEntities.Find<ModelComponent>(leaf.Entity));
    Assert.Same(model, component.Model);
    AssertAt(new NumVector3(1, 2.1f, 3.5f));
    leaf.Leaf.MoveTo(1.0f);
    leaf.Advance(10.0f);
    AssertAt(new NumVector3(1, 2.4f, 3.5f));

    void AssertAt(NumVector3 expected)
    {
      component.Entity.Transform.UpdateWorldMatrix();
      Vector3 actual = component.Entity.Transform.WorldMatrix.TranslationVector;
      Assert.True(Vector3.Distance(LevelCoordinates.ToStridePosition(expected), actual) < 1e-4f, $"It is at {actual}.");
    }
  }

  /// <summary>
  /// A moving part whose model is missing is drawn as its box, which needs a unit mesh; the entity keeps its own model.
  /// </summary>
  [Fact]
  public void RealizePiece_MovingPartWithoutModel_IsABox()
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    AddModel(slots: 2);
    ThmCatalog catalog = WithMovingPart(TestCatalogs.ChairKey, new ThmMovingPart { Asset = PartKey, OpenAngle = 90 }, Part());

    // Act + Assert
    AssertDrawnAsBefore(catalog, map, TestCatalogs.ChairKey);
    Assert.Single(LevelEntities.Find<ModelComponent>(_chunk));
  }

  /// <summary>
  /// The catalog of a loaded world may be wrong: such a moving part is reported once and left out, and the entity is drawn.
  /// </summary>
  /// <param name="asset">Key that the entity names.</param>
  /// <param name="kind">Kind of the part's asset.</param>
  /// <param name="x">Position of the part.</param>
  [Theory]
  [InlineData("test.nothing", EnThmAssetKind.EntityPart, 0)]
  [InlineData(PartKey, EnThmAssetKind.Entity, 0)]
  [InlineData(PartKey, EnThmAssetKind.EntityPart, float.NaN)]
  public void RealizePiece_WrongMovingPart_IsLeftOut(string asset, EnThmAssetKind kind, float x)
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    AddModel(slots: 2);
    AddPartModel();
    ThmCatalog catalog = WithMovingPart(TestCatalogs.ChairKey, new ThmMovingPart { Asset = asset, Position = new NumVector3(x, 0, 0), OpenAngle = 90 }, Part() with { Kind = kind });
    RealizerContext context = Context(catalog, map);

    // Act
    for (int i = 0; i < 2; i++) Assert.Equal(EnPieceOutcome.Drawn, _realizer.RealizePiece(context, map, 0, map.Pieces[0], TestCatalogs.ChairKey).Outcome);

    // Assert
    Assert.Equal(2, _chunk.GetChildren().Count());
    Assert.Contains("moving part 1", Assert.Single(_warnings));
  }

  /// <summary>
  /// The catalog also decides for what is no lamp: a part that casts no shadow in the model, such as glass, can get one, and any other can
  /// lose it. A part whose material says nothing stays as it is in the model, and so does the shared model. A wrong value is told.
  /// </summary>
  /// <param name="text">What the material of the first part says; null for nothing.</param>
  /// <param name="inModel">Whether both parts cast a shadow in the model.</param>
  /// <param name="expected">Whether the first part casts one.</param>
  [Theory]
  [InlineData("true", false, true)]
  [InlineData("false", true, false)]
  [InlineData(null, false, false)]
  [InlineData(null, true, true)]
  [InlineData("yes", true, true)]
  public void RealizePiece_MaterialWithShadow_Decides(string? text, bool inModel, bool expected)
  {
    // Arrange
    LilMap map = EntityPieceReaderTests.BuildMap().Map;
    Model model = AddModel(slots: 2);
    foreach (MaterialInstance slot in model.Materials) slot.IsShadowCaster = inModel;
    ThmCatalog catalog = text == null ? TestCatalogs.Surfaces() : TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialShadow.CastsShadowParameter, text));
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets);
    assets[TestCatalogs.ChairKey] = assets[TestCatalogs.ChairKey] with
    {
      MaterialSlots = [TestCatalogs.Fixed("curtain", TestCatalogs.Wood), TestCatalogs.Fixed("rail", TestCatalogs.Concrete)],
      Variants = [],
    };
    catalog = WithModel(TestCatalogs.ChairKey, ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []));

    // Act
    _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], TestCatalogs.ChairKey);

    // Assert
    ModelComponent component = Assert.Single(_chunk.GetChildren()).Get<ModelComponent>();
    Assert.True(component.IsShadowCaster);
    Assert.Equal([expected, inModel], component.Model.Materials.Select(slot => slot.IsShadowCaster));
    Assert.All(model.Materials, slot => Assert.Equal(inModel, slot.IsShadowCaster));
    if (text == "yes") Assert.Contains("'yes'", Assert.Single(_warnings));
    else Assert.Empty(_warnings);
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
                                                                                      (MaterialWearSets.WearParameter, TestCatalogs.CeramicWear)));
    AddModel(slots: 2);
    var wood = new Material();
    _models.Materials[("Game/AdvPlaceholder/Materials/wood/wood", new Color(0x10, 0x20, 0x30), TestCatalogs.Wear(TestCatalogs.CeramicWear))] = wood;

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
                                                                                      (MaterialWearSets.WearParameter, TestCatalogs.CeramicWear)));
    catalog = TestCatalogs.Broken(catalog, ("\"wear\":\"ceramic\"", "\"wear\":\"granite\""));
    AddModel(slots: 2);
    _models.Materials[("Game/AdvPlaceholder/Materials/wood/wood", new Color(0x10, 0x20, 0x30), null)] = new Material();

    // Act: Two pieces of the level.
    for (int i = 0; i < 2; i++)
      Assert.Equal(EnPieceOutcome.Drawn, _realizer.RealizePiece(Context(catalog, map), map, 0, map.Pieces[0], TestCatalogs.ChairKey).Outcome);

    // Assert
    Assert.Contains("unknown wear 'granite'", Assert.Single(_warnings));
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
