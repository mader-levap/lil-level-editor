using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;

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
  /// A catalog made by hand, with an asset of every kind made of surfaces and without a theme: enough to draw pieces with, but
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
      },
    }, new ThmDegeneration(), []);
  }

  /// <summary>A slot with a material of its own.</summary>
  public static ThmMaterialSlot Fixed(string slot, string material) => new() { Slot = slot, From = EnThmMaterialSource.Fixed, Material = material };

  /// <summary>A slot that reads one of the piece's materials.</summary>
  public static ThmMaterialSlot FromPiece(string slot, int index) => new() { Slot = slot, From = EnThmMaterialSource.Piece, Index = index };

  /// <summary>A material with a color parameter.</summary>
  private static ThmMaterial Colored(string color) => new() { Params = new Dictionary<string, string> { ["color"] = color } };
}
