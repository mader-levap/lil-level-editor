using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Real level generation services for tests.
/// </summary>
internal static class TestLevelGenServices
{
  /// <summary>
  /// A service whose new runs use the editor's placeholder catalog.
  /// </summary>
  /// <returns>A new service.</returns>
  public static LevelGenService Create() => Create(TestCatalogs.Placeholder());

  /// <summary>
  /// A service whose new runs use a certain catalog.
  /// </summary>
  /// <param name="catalog">The catalog, without errors.</param>
  /// <returns>A new service.</returns>
  public static LevelGenService Create(ThmCatalog catalog) => Create(LoadedCatalog.Usable(catalog));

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
    new(new CatalogLibrary([new ThemeCatalogSource(ThemeCatalogs.PlaceholderId, "Placeholder", "Placeholder", [StartForm.LibraryBuilder])], _ => catalog));
}
