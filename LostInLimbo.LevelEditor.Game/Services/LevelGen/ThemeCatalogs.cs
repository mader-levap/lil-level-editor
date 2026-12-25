using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// The theme catalogs the editor offers.
/// </summary>
public static class ThemeCatalogs
{
  /// <summary>Id of the placeholder catalog.</summary>
  public const string PlaceholderId = "placeholder";

  /// <summary>
  /// All catalogs in the order the user sees them. The first one is the default. To add a catalog, put its files into
  /// <c>Resources/Game/&lt;folder&gt;/Catalog/</c> and add it here; the generation form and the settings follow. Which realizers
  /// draw its levels is said by <see cref="LevelReal.Realizers.Common.ILevelRealizer.Draws"/>.
  /// </summary>
  public static IReadOnlyList<ThemeCatalogSource> All { get; } =
  [
    new(PlaceholderId, "Placeholder", "AdvPlaceholder"),
  ];
}
