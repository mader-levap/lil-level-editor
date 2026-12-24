using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Theme catalogs that differ from the debug catalog.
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
}
