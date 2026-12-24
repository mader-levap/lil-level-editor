using System.Numerics;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Theme catalogs other than the debug catalog.
/// </summary>
internal static class TestCatalogs
{
  /// <summary>Key of the material only <see cref="WithExtraMaterial"/> has.</summary>
  public const string ExtraMaterialKey = "test.mat.extra";

  /// <summary>
  /// The debug catalog with one more material that nothing uses, so generation works with it as with the debug catalog.
  /// </summary>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog WithExtraMaterial()
  {
    ThmCatalog debug = DebugThemeCatalog.Create();
    var materials = new Dictionary<string, ThmMaterial>(debug.Assets.Materials) { [ExtraMaterialKey] = debug.Assets.Materials.Values.First() };
    return ThmCatalog.Create(debug.Assets with { Materials = materials }, debug.Degeneration, debug.Themes.Values);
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

  /// <summary>
  /// Window with a frame 5 cm wide in the middle of the wall and glass, named before the frame. Its left part in a joined row and
  /// its mirrored twin are other assets, with parts at other places.
  /// </summary>
  public const string WindowKey = "test.window", WindowLeftKey = "test.window.left", WindowMirroredKey = "test.window.mirrored";

  /// <summary>Blind that <see cref="WindowKey"/> has at its lower left, its left part at the middle and its twin at the upper right.</summary>
  public const string BlindKey = "test.window.blind";

  /// <summary>
  /// Seams that serve as thresholds: with the materials of both floors, with one floor's only, and of concrete without a box.
  /// </summary>
  public const string ThresholdKey = "test.threshold", FrontThresholdKey = "test.threshold.front", ConcreteThresholdKey = "test.threshold.concrete";

  /// <summary>
  /// A catalog made by hand, with assets of every kind made of surfaces, some doors and windows, and without a theme: enough to draw pieces with, but
  /// not to generate.
  /// </summary>
  /// <returns>A new catalog.</returns>
  public static ThmCatalog Surfaces()
  {
    var walls = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall] };
    return ThmCatalog.Create(new ThmAssets
    {
      Materials = new Dictionary<string, ThmMaterial>
      {
        [Facade] = Colored("#0A141E"), [Wallpaper] = Colored("#28323c"), [Wood] = Colored("#46505A"), [Concrete] = Colored("#646E78"),
        [ColorlessMaterial] = new(), [BrokenMaterial] = Colored("red"),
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
        [LiningKey] = new() { Kind = EnThmAssetKind.OpeningPart, Stretch = EnThmAxes.Y, MaterialSlots = [Fixed("body", Wood)] },
        [LeafKey] = new()
        {
          Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f, MaterialSlots = [Fixed("body", Facade)],
          Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["body"] = Concrete } }],
        },
        [BarKey] = new()
        {
          Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f, MaterialSlots = [Fixed("body", Concrete)], BoxMin = new Vector3(-0.35f, -0.02f, -0.05f), BoxMax = new Vector3(0.35f, 0.02f, 0.05f),
        },
        [WindowKey] = Window(0.9f, Vector2.Zero) with
        {
          Parts = new ThmOpeningParts { Left = WindowLeftKey, Middle = WindowLeftKey, Right = WindowLeftKey }, Mirror = WindowMirroredKey,
        },
        [WindowLeftKey] = Window(0.9f, new Vector2(0.5f, 0.5f)),
        [WindowMirroredKey] = Window(0.9f, Vector2.One) with { Mirror = WindowKey },
        [BlindKey] = new() { Kind = EnThmAssetKind.OpeningPart, Depth = 0.01f, MaterialSlots = [Fixed("body", Facade)] },
        [ThresholdKey] = Threshold(FromPiece("back", 0), FromPiece("front", 1)),
        [FrontThresholdKey] = Threshold(FromPiece("front", 1)),
        [ConcreteThresholdKey] = Threshold(Fixed("body", Concrete)) with { BoxMin = null, BoxMax = null },
      },
    }, new ThmDegeneration(), []);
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
    Kind = EnThmAssetKind.Seam, Stretch = EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z, BoxMin = new Vector3(0.0f, -0.5f, 0.0f), BoxMax = new Vector3(1.0f, 0.5f, 1.0f),
    MaterialSlots = slots,
  };

  /// <summary>A slot with a material of its own.</summary>
  public static ThmMaterialSlot Fixed(string slot, string material) => new() { Slot = slot, From = EnThmMaterialSource.Fixed, Material = material };

  /// <summary>A slot that reads one of the piece's materials.</summary>
  public static ThmMaterialSlot FromPiece(string slot, int index) => new() { Slot = slot, From = EnThmMaterialSource.Piece, Index = index };

  /// <summary>A material with a color parameter.</summary>
  private static ThmMaterial Colored(string color) => new() { Params = new Dictionary<string, string> { ["color"] = color } };
}
