using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelGen.Api.Theme;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Real level generation services for tests. They don't read the editor's catalog files, so editing those changes no test.
/// </summary>
internal static class TestLevelGenServices
{
  /// <summary>
  /// A service whose new runs use the library's debug catalog.
  /// </summary>
  /// <returns>A new service.</returns>
  public static LevelGenService Create() => Create(LoadedCatalog.Usable(DebugThemeCatalog.Create()));

  /// <summary>
  /// A service without a theme catalog.
  /// </summary>
  /// <param name="problems">Why there is none; at least one.</param>
  /// <returns>A new service.</returns>
  public static LevelGenService CreateWithoutCatalog(params string[] problems) => Create(LoadedCatalog.Unusable(problems));

  /// <summary>
  /// A service with a single catalog.
  /// </summary>
  /// <param name="catalog">The catalog, or why it can't be used.</param>
  /// <returns>A new service.</returns>
  private static LevelGenService Create(LoadedCatalog catalog) =>
    new(new CatalogLibrary([new ThemeCatalogSource(DebugThemeCatalog.Id, "Debug", "Debug")], _ => catalog));
}
