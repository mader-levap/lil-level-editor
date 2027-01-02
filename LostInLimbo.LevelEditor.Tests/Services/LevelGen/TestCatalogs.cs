using System.Numerics;
using System.Text;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Theme catalogs for tests: the editor's placeholder catalog, changed copies of it, and small ones made by hand.
/// </summary>
internal static class TestCatalogs
{
  /// <summary>Key of the material only <see cref="WithExtraMaterial"/> has.</summary>
  public const string ExtraMaterialKey = "test.mat.extra";

  /// <summary>
  /// The editor's own placeholder catalog, read from its files. Levels can be generated from it. Its content may change at any
  /// time, so tests must not expect certain colors, sizes or patterns of it.
  /// </summary>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog Placeholder()
  {
    LoadedCatalog loaded = CatalogFiles.Load(ThemeCatalogs.All.Single(source => source.Id == ThemeCatalogs.PlaceholderId));
    Assert.True(loaded.Catalog != null, string.Join(Environment.NewLine, loaded.Problems));
    return loaded.Catalog;
  }

  /// <summary>
  /// The placeholder catalog with one more material that nothing uses, so generation works with it as with the original.
  /// </summary>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog WithExtraMaterial()
  {
    ThmCatalog catalog = Placeholder();
    var materials = new Dictionary<string, ThmMaterial>(catalog.Assets.Materials) { [ExtraMaterialKey] = catalog.Assets.Materials.Values.First() };
    return ThmCatalog.Create(catalog.Assets with { Materials = materials }, catalog.Degeneration, catalog.Themes.Values);
  }

  /// <summary>
  /// The placeholder catalog under another id.
  /// </summary>
  /// <param name="id">Id.</param>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog WithId(string id)
  {
    ThmCatalog catalog = Placeholder();
    return ThmCatalog.Create(catalog.Assets with { Id = id }, catalog.Degeneration, catalog.Themes.Values);
  }

  /// <summary>Panel whose −Y side has the piece's first and whose +Y side its second material.</summary>
  public const string PanelKey = "test.panel";

  /// <summary>Panel of concrete, whatever the piece's materials.</summary>
  public const string ConcretePanelKey = "test.panel.concrete";

  /// <summary>Half panel in the piece's material.</summary>
  public const string HalfPanelKey = "test.half";

  /// <summary>Filler in the piece's materials.</summary>
  public const string FillerKey = "test.filler";

  /// <summary>Materials with a color.</summary>
  public const string Facade = "test.mat.facade", Wallpaper = "test.mat.wallpaper", Wood = "test.mat.floor.wood", Concrete = "test.mat.concrete";

  /// <summary>Material without a color, and one whose color is none.</summary>
  public const string ColorlessMaterial = "test.mat.colorless", BrokenMaterial = "test.mat.broken";

  /// <summary>
  /// Door 1 m wide and 1.9 m high with an uneven frame (left 0.1, right 0.2, top 0.1 m, no lower edge), on the front of the
  /// wall. It has a back face, a lining, two equal leaves with their hinges at the left and right, and a bar in the middle.
  /// Its only variant is of concrete.
  /// </summary>
  public const string DoorKey = "test.door";

  /// <summary>Parts of <see cref="DoorKey"/>.</summary>
  public const string DoorBackKey = "test.door.back", LiningKey = "test.door.lining", LeafKey = "test.door.leaf", BarKey = "test.door.bar";

  /// <summary>Door whose two leaves, back and front, may each be drawn as <see cref="LeafKey"/> or <see cref="GlassLeafKey"/>.</summary>
  public const string ChoiceDoorKey = "test.choicedoor", GlassLeafKey = "test.choicedoor.leaf.glass";

  /// <summary>
  /// Window with a frame 5 cm wide in the middle of the wall and glass, named before the frame. Its left part in a joined row and
  /// its mirrored twin are other assets, with parts at other places.
  /// </summary>
  public const string WindowKey = "test.window", WindowLeftKey = "test.window.left", WindowMirroredKey = "test.window.mirrored";

  /// <summary>Blind that <see cref="WindowKey"/> has at its lower left, its left part at the middle and its twin at the upper right.</summary>
  public const string BlindKey = "test.window.blind";

  /// <summary>
  /// Window that opens: only a frame, with a glazed casement at its lower left, whose glass is named before its frame, and a sill
  /// that goes from the middle of the wall through its back and a tenth of the wall's thickness beyond.
  /// </summary>
  public const string CasementWindowKey = "test.casementwindow", CasementKey = "test.casementwindow.casement", SillKey = "test.casementwindow.sill";

  /// <summary>
  /// Seams that serve as thresholds: with the materials of both floors, with one floor's only, and of concrete without a box.
  /// </summary>
  public const string ThresholdKey = "test.threshold", FrontThresholdKey = "test.threshold.front", ConcreteThresholdKey = "test.threshold.concrete";

  /// <summary>
  /// Seams along an edge: with the materials of both surfaces in a box that isn't even, of concrete, and with the second surface's
  /// material only and without a box.
  /// </summary>
  public const string SeamKey = "test.seam", ConcreteSeamKey = "test.seam.concrete", SecondSeamKey = "test.seam.second";

  /// <summary>
  /// Dressings without a box, stretched along both axes, along X and not at all, and one with a box. Each is of wood, with a
  /// variant of concrete.
  /// </summary>
  public const string CurtainKey = "test.curtain", ValanceKey = "test.valance", LockKey = "test.lock", PlateKey = "test.plate";

  /// <summary>Ramp of wood with a variant of concrete and a light, its pivot at a corner of its box, 2 × 4 × 0.5 m.</summary>
  public const string RampKey = "test.ramp";

  /// <summary>Chair of wood with a variant of concrete, and two lamps: one shines in all directions, the other in a cone.</summary>
  public const string ChairKey = "test.chair", LampKey = "test.lamp", SpotLampKey = "test.lamp.spot";

  /// <summary>The spawn point, stairs and ladder, with the keys of the placeholder catalog.</summary>
  public const string SpawnKey = "debug.ent.spawn.start", StairsKey = "debug.feat.stairs.straight", LadderKey = "debug.feat.ladder";

  /// <summary>
  /// The catalog of <see cref="Surfaces"/> with other parameters for one material, and with the <see cref="WearSets"/>.
  /// </summary>
  /// <param name="materialKey">Key of the material; added when the catalog lacks it.</param>
  /// <param name="parameters">All its parameters.</param>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog WithParams(string materialKey, params (string Name, string Value)[] parameters)
  {
    ThmCatalog catalog = Surfaces();
    var materials = new Dictionary<string, ThmMaterial>(catalog.Assets.Materials)
    {
      [materialKey] = new() { Params = parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value) },
    };
    return ThmCatalog.Create(catalog.Assets with { Materials = materials, WearSets = WearSets }, new ThmDegeneration(), []);
  }

  /// <summary>Keys of the wear sets of <see cref="WearSets"/>.</summary>
  public const string ClothWear = "cloth", CeramicWear = "ceramic";

  /// <summary>
  /// Two ways to wear out. Cloth gets darker and yellower, and corruption follows its texture coordinates; ceramic loses little, and it doesn't.
  /// </summary>
  public static IReadOnlyDictionary<string, ThmWearSet> WearSets => new Dictionary<string, ThmWearSet>
  {
    [ClothWear] = new()
    {
      TextureSize = 8, Repeat = 1.5f, CorruptionFollowsImage = true,
      Loss = new ThmWearLoss { Start = 0.15f, Share = 0.4f, Depth = 0.0006f, Color = "#6B5F4E" },
      Deposit = new ThmWearDeposit { Start = 0.05f, Share = 0.6f, Softness = 0.5f, Opacity = 0.6f, Color = "#543410", Roughness = 0.9f },
      Age = new ThmWearAge { Color = "#D4C6A8", Roughness = 0.1f },
    },
    [CeramicWear] = new()
    {
      TextureSize = 8, Repeat = 1.0f,
      Loss = new ThmWearLoss { Start = 0.05f, Share = 0.25f, Depth = 0.0015f, Color = "#AF9D84" },
      Deposit = new ThmWearDeposit { Start = 0.05f, Share = 0.65f, Softness = 0.6f, Opacity = 0.65f, Color = "#6C4814", Roughness = 0.85f },
      Age = new ThmWearAge { Color = "#E2D4AC", Roughness = 0.3f },
    },
  };

  /// <summary>
  /// One of the <see cref="WearSets"/>, as it is drawn.
  /// </summary>
  /// <param name="key">Its key.</param>
  /// <returns>The set.</returns>
  public static WearSet Wear(string key) => LostInLimbo.LevelEditor.Services.LevelReal.Conversion.WearSets.Read(key, WearSets[key]);

  /// <summary>Key of the color set of <see cref="WithColorSet"/>, and its colors.</summary>
  public const string ColorSetKey = "test.set", FirstColor = "#102030", SecondColor = "#405060";

  /// <summary>
  /// The catalog of <see cref="Surfaces"/> with a color set of two colors, from which one material gets its color.
  /// </summary>
  /// <param name="materialKey">Key of the material; added when the catalog lacks it.</param>
  /// <param name="parameters">Its other parameters.</param>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog WithColorSet(string materialKey, params (string Name, string Value)[] parameters)
  {
    ThmCatalog catalog = Surfaces();
    var materials = new Dictionary<string, ThmMaterial>(catalog.Assets.Materials)
    {
      [materialKey] = new() { Params = parameters.Append(("color", ColorSetKey)).ToDictionary(parameter => parameter.Item1, parameter => parameter.Item2) },
    };
    return ThmCatalog.Create(catalog.Assets with
    {
      Materials = materials,
      ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>> { [ColorSetKey] = [new ThmColor { Color = FirstColor }, new ThmColor { Color = SecondColor }] },
    }, new ThmDegeneration(), []);
  }

  /// <summary>Key of the texture set of <see cref="WithTextureSet"/>.</summary>
  public const string TextureSetKey = "test.label";

  /// <summary>A texture set of two pictures, in an image of 200 x 100 pixels.</summary>
  public static ThmTextureSet TextureSet => new()
  {
    Image = new ThmPixelSize(200, 100), Size = new System.Numerics.Vector2(0.5f, 0.25f),
    Textures = [new ThmTexture { Rect = new ThmPixelRect(0, 0, 80, 40), Description = "first" }, new ThmTexture { Rect = new ThmPixelRect(100, 50, 80, 40), Description = "second" }],
  };

  /// <summary>
  /// The catalog of <see cref="Surfaces"/> with a texture set, from which one material gets its picture.
  /// </summary>
  /// <param name="materialKey">Key of the material; added when the catalog lacks it.</param>
  /// <param name="parameters">Its other parameters.</param>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog WithTextureSet(string materialKey, params (string Name, string Value)[] parameters)
  {
    ThmCatalog catalog = Surfaces();
    var materials = new Dictionary<string, ThmMaterial>(catalog.Assets.Materials)
    {
      [materialKey] = new() { Params = parameters.Append(("textureSet", TextureSetKey)).ToDictionary(parameter => parameter.Item1, parameter => parameter.Item2) },
    };
    return ThmCatalog.Create(catalog.Assets with { Materials = materials, TextureSets = new Dictionary<string, ThmTextureSet> { [TextureSetKey] = TextureSet } }, new ThmDegeneration(), []);
  }

  /// <summary>
  /// A number for which the library picks a picture of <see cref="WithTextureSet"/>.
  /// </summary>
  /// <param name="catalog">That catalog.</param>
  /// <param name="materialKey">Key of the material with the set.</param>
  /// <param name="index">Number of the picture.</param>
  /// <returns>The smallest such number above 0.</returns>
  public static int SeedForPicture(ThmCatalog catalog, string materialKey, int index) => Enumerable.Range(1, 1000).First(seed =>
    MaterialTextureSets.TextureOf(catalog.Assets, catalog.Assets.Materials[materialKey], seed)!.Value.Texture.Rect == TextureSet.Textures[index].Rect);

  /// <summary>
  /// A color seed for which the library picks a color of <see cref="WithColorSet"/>.
  /// </summary>
  /// <param name="catalog">That catalog.</param>
  /// <param name="materialKey">Key of the material with the set.</param>
  /// <param name="color">One of its colors.</param>
  /// <returns>The smallest such seed above 0.</returns>
  public static int SeedFor(ThmCatalog catalog, string materialKey, string color) =>
    Enumerable.Range(1, 1000).First(seed => MaterialColorSets.ColorOf(catalog.Assets, catalog.Assets.Materials[materialKey], seed) == color);

  /// <summary>
  /// A catalog made by hand, with assets of every kind, and without a theme: enough to draw pieces with, but
  /// not to generate.
  /// </summary>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog Surfaces()
  {
    var walls = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall] };
    return ThmCatalog.Create(new ThmAssets
    {
      Id = ThemeCatalogs.PlaceholderId, // the editor looks for models only in the folders of its own catalogs
      Materials = new Dictionary<string, ThmMaterial>
      {
        [Facade] = Colored("#0A141E"), [Wallpaper] = Colored("#28323c"), [Wood] = Colored("#46505A"), [Concrete] = Colored("#646E78"),
        [ColorlessMaterial] = new(), [BrokenMaterial] = Colored("#red"),
      },
      Assets = new Dictionary<string, ThmAsset>
      {
        [PanelKey] = new() { Kind = EnThmAssetKind.Panel, Fits = walls, Stretch = EnThmAxes.Y, MaterialSlots = [FromPiece("back", 0), FromPiece("front", 1)] },
        [ConcretePanelKey] = new() { Kind = EnThmAssetKind.Panel, Fits = walls, Stretch = EnThmAxes.Y, MaterialSlots = [Fixed("body", Concrete)] },
        [HalfPanelKey] = new() { Kind = EnThmAssetKind.HalfPanel, Stretch = EnThmAxes.X | EnThmAxes.Z, MaterialSlots = [FromPiece("front", 0)] },
        [FillerKey] = new()
        {
          Kind = EnThmAssetKind.Filler, Stretch = EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z,
          MaterialSlots = [FromPiece("x", 0), FromPiece("y", 1), FromPiece("z", 2)],
        },
        [DoorKey] = new()
        {
          Kind = EnThmAssetKind.Opening, Fits = InWalls(EnOpeningKind.Doorway), Clear = new ThmClear(0.7f, 1.8f), Frame = new LilInset(0.1f, 0.0f, 0.2f, 0.1f),
          FrameProtrusion = 0.03f, Depth = 0.05f, Place = EnOpeningPlace.Front, MaterialSlots = [Fixed("body", Wood)],
          Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["body"] = Concrete } }],
          Components =
          [
            new ThmOpeningComponent { Asset = DoorBackKey, Place = EnOpeningPlace.Back },
            new ThmOpeningComponent { Asset = LiningKey, Place = EnOpeningPlace.Through, Closes = EnOpeningEdges.MinU | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV },
            new ThmOpeningComponent { Asset = LeafKey, Place = EnOpeningPlace.Front, Anchor = Vector2.Zero, Moves = true },
            new ThmOpeningComponent { Asset = LeafKey, Place = EnOpeningPlace.Back, Anchor = Vector2.UnitX, Moves = true },
            new ThmOpeningComponent { Asset = BarKey, Place = EnOpeningPlace.Middle, Anchor = new Vector2(0.5f, 0.5f) },
          ],
        },
        [DoorBackKey] = new() { Kind = EnThmAssetKind.OpeningPart, Depth = 0.05f, MaterialSlots = [Fixed("body", Wood)] },
        [ChoiceDoorKey] = new()
        {
          Kind = EnThmAssetKind.Opening, Fits = InWalls(EnOpeningKind.Doorway), Clear = new ThmClear(0.8f, 1.9f), Frame = new LilInset(0.1f, 0f, 0.1f, 0.1f),
          Depth = 0.05f, MaterialSlots = [Fixed("body", Wood)],
          Components =
          [
            new ThmOpeningComponent { Asset = LiningKey, Place = EnOpeningPlace.Through, Closes = EnOpeningEdges.MinU | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV },
            new ThmOpeningComponent { Asset = LeafKey, Alternatives = [new ThmAlternative { Asset = GlassLeafKey }], Place = EnOpeningPlace.Front, Anchor = Vector2.Zero, Moves = true },
            new ThmOpeningComponent { Asset = LeafKey, Alternatives = [new ThmAlternative { Asset = GlassLeafKey }], Place = EnOpeningPlace.Back, Anchor = Vector2.UnitX, Moves = true },
          ],
        },
        [GlassLeafKey] = new()
        {
          Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f, MaterialSlots = [Fixed("body", Wood)],
          Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["body"] = Concrete } }],
        },
        [LiningKey] = new() { Kind = EnThmAssetKind.OpeningPart, Stretch = EnThmAxes.Y, MaterialSlots = [Fixed("body", Wood)] },
        [LeafKey] = new()
        {
          Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f, MaterialSlots = [Fixed("body", Facade)],
          Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["body"] = Concrete } }],
        },
        [BarKey] = new()
        {
          Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f, MaterialSlots = [Fixed("body", Concrete)], Box = new(new Vector3(-0.35f, -0.02f, -0.05f), new Vector3(0.35f, 0.02f, 0.05f)),
        },
        [WindowKey] = Window(0.9f, Vector2.Zero) with
        {
          Parts = new ThmOpeningParts { Left = WindowLeftKey, Middle = WindowLeftKey, Right = WindowLeftKey }, Mirror = WindowMirroredKey,
        },
        [WindowLeftKey] = Window(0.9f, new Vector2(0.5f, 0.5f)),
        [WindowMirroredKey] = Window(0.9f, Vector2.One) with { Mirror = WindowKey },
        [BlindKey] = new() { Kind = EnThmAssetKind.OpeningPart, Depth = 0.01f, MaterialSlots = [Fixed("body", Facade)] },
        [CasementWindowKey] = Window(0.9f, Vector2.Zero) with
        {
          MaterialSlots = [Fixed("frame", Concrete)],
          Components =
          [
            new ThmOpeningComponent { Asset = CasementKey, Place = EnOpeningPlace.Middle, Anchor = Vector2.Zero, Moves = true },
            new ThmOpeningComponent { Asset = SillKey, Place = EnOpeningPlace.Through },
          ],
        },
        [CasementKey] = new()
        {
          Kind = EnThmAssetKind.OpeningPart, Depth = 0.03f, MaterialSlots = [Fixed("glass", Wallpaper), Fixed("frame", Wood)],
          Box = new(Vector3.Zero, new Vector3(0.9f, 0.03f, 0.9f)),
        },
        [SillKey] = new()
        {
          Kind = EnThmAssetKind.OpeningPart, Stretch = EnThmAxes.Y, MaterialSlots = [Fixed("body", Wood)], Box = new(new Vector3(0, -0.6f, 0), new Vector3(1, 0, 0.03f)),
        },
        [ThresholdKey] = Threshold(FromPiece("back", 0), FromPiece("front", 1)),
        [FrontThresholdKey] = Threshold(FromPiece("front", 1)),
        [ConcreteThresholdKey] = Threshold(Fixed("body", Concrete)) with { Box = null },
        [SeamKey] = Seam(FromPiece("first", 0), FromPiece("second", 1)), [ConcreteSeamKey] = Seam(Fixed("body", Concrete)),
        [SecondSeamKey] = Seam(FromPiece("second", 1)) with { Box = null },
        [CurtainKey] = Dressing(EnThmAxes.X | EnThmAxes.Z), [ValanceKey] = Dressing(EnThmAxes.X), [LockKey] = Dressing(EnThmAxes.None),
        [PlateKey] = Dressing(EnThmAxes.X) with { Box = new(new Vector3(-0.1f, 0.0f, -0.05f), new Vector3(0.1f, 0.01f, 0.05f)) },
        [RampKey] = Feature(Vector3.Zero, new Vector3(2.0f, 4.0f, 0.5f)) with { Light = new ThmLight { Range = 2.0f, Offset = new Vector3(1.0f, 2.0f, 1.0f) } },
        [StairsKey] = Feature(new Vector3(-0.5f, 0.0f, 0.0f), new Vector3(0.5f, 1.0f, 1.0f)), [LadderKey] = Feature(new Vector3(-0.5f, 0.0f, 0.0f), new Vector3(0.5f, 1.0f, 1.0f)),
        [ChairKey] = Entity(), [SpawnKey] = Entity(),
        [LampKey] = Entity() with { Light = new ThmLight { Color = "#FFD6AA", Range = 4.0f, Offset = new Vector3(0.1f, 0.2f, 1.0f) } },
        [SpotLampKey] = Entity() with { Light = new ThmLight { Kind = EnThmLightKind.Spot, Range = 5.0f, Intensity = 2.0f, Direction = new Vector3(0.0f, 2.0f, 0.0f), Angle = 60.0f } },
      },
    }, new ThmDegeneration(), []);
  }

  /// <summary>Key of the theme of <see cref="Themed"/>.</summary>
  public const string ThemeKey = "cottage";

  /// <summary>A tag that occurs everywhere in <see cref="Themed"/> where tags are possible.</summary>
  public const string EveryTag = "t.every";

  /// <summary>Boundary type of <see cref="Themed"/>.</summary>
  public const string WallKey = "test.wall";

  /// <summary>
  /// <see cref="Surfaces"/> with a boundary type, a color set, a texture set, wear sets, a theme and degeneration data, each with entries of every sort.
  /// </summary>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog Themed()
  {
    ThmAssets assets = Surfaces().Assets;
    ThmContext every = new() { Prefer = new Dictionary<string, float> { [EveryTag] = 2.0f } };
    return ThmCatalog.Create(assets with
    {
      BoundaryTypes = new Dictionary<string, ThmBoundaryType>
      {
        [WallKey] = new() { Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.25f },
      },
      ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>> { [ColorSetKey] = [new ThmColor { Color = FirstColor }, new ThmColor { Color = SecondColor, Weight = 3.0f }] },
      TextureSets = new Dictionary<string, ThmTextureSet> { [TextureSetKey] = TextureSet },
      WearSets = WearSets,
      Materials = new Dictionary<string, ThmMaterial>(assets.Materials) { [Wood] = assets.Materials[Wood] with { Tags = [EveryTag] } },
      Assets = new Dictionary<string, ThmAsset>(assets.Assets) { [ChairKey] = Entity() with { Tags = [EveryTag] } },
    }, new ThmDegeneration
    {
      Context = every,
      Assets = [new ThmDegenerationInclude { Keys = [ChairKey], MinDegeneration = 0.5f }, new ThmDegenerationInclude { Tags = [EveryTag], MinDegeneration = 0.75f }],
      Materials = [new ThmDegenerationInclude { Tags = [EveryTag], MinDegeneration = 0.5f }],
    },
    [
      new ThmTheme
      {
        Key = ThemeKey, Name = "Cottage", Builder = "test.builder", Context = every,
        Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Floor] = Concrete } },
        Assets = [new ThmInclude { Keys = [LampKey] }, new ThmInclude { Tags = [EveryTag] }],
        Materials = [new ThmInclude { Tags = [EveryTag] }],
        Subthemes = new Dictionary<string, ThmSubtheme> { ["old_mill"] = new() { Name = "Old mill", Context = every, Zones = ["bath_room"] } },
        Zones = new Dictionary<string, ThmZone> { ["bath_room"] = new() { Name = "Bathroom", Context = every } },
        Knobs = new Dictionary<string, ThmKnob>
        {
          ["kitchen"] = new() { Default = "new", Values = new Dictionary<string, ThmKnobValue> { ["new"] = new(), ["old"] = new() { Weight = 3.0f, Context = every } } },
        },
      },
      new ThmTheme { Key = "attic", Name = "Attic", Builder = "test.builder" },
    ]);
  }

  /// <summary>
  /// Makes a catalog faulty, which the library allows only for one read from a file. Its JSON is changed in a saved world.
  /// </summary>
  /// <param name="catalog">Sound catalog.</param>
  /// <param name="changes">Text to replace everywhere in the JSON, and what replaces it: ASCII of the same length.</param>
  /// <returns>Faulty catalog.</returns>
  public static ThmCatalog Broken(ThmCatalog catalog, params (string Old, string New)[] changes)
  {
    using var written = new MemoryStream();
    LevelGenWorldSerializer.Write(new LilWorld { Meta = { Catalog = catalog } }, written);
    string content = Encoding.Latin1.GetString(written.ToArray()); // one character per byte
    foreach ((string old, string changed) in changes)
    {
      Assert.True(old.Length == changed.Length, $"'{old}' and '{changed}' differ in length.");
      Assert.True(content.Contains(old), $"'{old}' is not in the catalog.");
      content = content.Replace(old, changed);
    }
    using var read = new MemoryStream(Encoding.Latin1.GetBytes(content));
    return LevelGenWorldSerializer.Read(read).Meta.Catalog ?? throw new InvalidOperationException("The catalog got lost.");
  }

  /// <summary>Fits one kind of opening in walls.</summary>
  private static ThmFits InWalls(EnOpeningKind kind) => new()
  {
    Openings = new Dictionary<EnOpeningKind, IReadOnlyList<EnBoundaryKind>> { [kind] = [EnBoundaryKind.Wall] },
  };

  /// <summary>A window with a blind at an anchor.</summary>
  private static ThmAsset Window(float clearSize, Vector2 blind) => new()
  {
    Kind = EnThmAssetKind.Opening, Fits = InWalls(EnOpeningKind.Window), Clear = new ThmClear(clearSize, clearSize), Frame = new LilInset(0.05f, 0.05f, 0.05f, 0.05f),
    FrameProtrusion = 0.02f, Depth = 0.07f, Place = EnOpeningPlace.Middle, MaterialSlots = [Fixed("glass", Wallpaper), Fixed("frame", Concrete)],
    Components = [new ThmOpeningComponent { Asset = BlindKey, Place = EnOpeningPlace.Back, Anchor = blind }],
  };

  /// <summary>A threshold whose box is the gap it is scaled to.</summary>
  private static ThmAsset Threshold(params ThmMaterialSlot[] slots) => new()
  {
    Kind = EnThmAssetKind.Seam, Stretch = EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z, Box = new(new Vector3(0.0f, -0.5f, 0.0f), new Vector3(1.0f, 0.5f, 1.0f)),
    MaterialSlots = slots,
  };

  /// <summary>A strip along an edge whose box reaches farther to one side.</summary>
  private static ThmAsset Seam(params ThmMaterialSlot[] slots) => new()
  {
    Kind = EnThmAssetKind.Seam, Box = new(new Vector3(0.0f, 0.0f, -0.04f), new Vector3(1.0f, 0.02f, 0.06f)), MaterialSlots = slots,
  };

  /// <summary>A dressing of wood without a box.</summary>
  private static ThmAsset Dressing(EnThmAxes stretch) => new()
  {
    Kind = EnThmAssetKind.Dressing, Stretch = stretch, Fits = new ThmFits { Dresses = [EnOpeningKind.Doorway, EnOpeningKind.Window, EnOpeningKind.Hole] },
    MaterialSlots = [Fixed("body", Wood)], Variants = InConcrete,
  };

  /// <summary>A feature of wood that stretches along all axes.</summary>
  private static ThmAsset Feature(Vector3 min, Vector3 max) => new()
  {
    Kind = EnThmAssetKind.Feature, Stretch = EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z, Box = new(min, max), MaterialSlots = [Fixed("body", Wood)], Variants = InConcrete,
  };

  /// <summary>A thing of wood with metal parts, half a meter wide.</summary>
  private static ThmAsset Entity() => new()
  {
    Kind = EnThmAssetKind.Entity, Occupancy = EnOccupancy.Body, Box = new(new Vector3(-0.25f, -0.25f, 0.0f), new Vector3(0.25f, 0.25f, 0.9f)),
    MaterialSlots = [Fixed("body", Wood), Fixed("metal", Facade)], Variants = InConcrete,
  };

  /// <summary>One look, with a body of concrete.</summary>
  private static ThmVariant[] InConcrete => [new ThmVariant { Materials = new Dictionary<string, string> { ["body"] = Concrete } }];

  /// <summary>A slot with a material of its own.</summary>
  public static ThmMaterialSlot Fixed(string slot, string material) => new() { Slot = slot, From = EnThmMaterialSource.Fixed, Material = material };

  /// <summary>A slot that reads one of the piece's materials.</summary>
  public static ThmMaterialSlot FromPiece(string slot, int index) => new() { Slot = slot, From = EnThmMaterialSource.Piece, Index = index };

  /// <summary>A material with a color parameter.</summary>
  private static ThmMaterial Colored(string color) => new() { Params = new Dictionary<string, string> { ["color"] = color } };
}
