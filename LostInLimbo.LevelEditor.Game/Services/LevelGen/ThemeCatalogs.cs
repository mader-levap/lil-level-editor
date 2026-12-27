using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// The theme catalogs the editor offers.
/// </summary>
public static class ThemeCatalogs
{
  /// <summary>Id of the placeholder catalog.</summary>
  public const string PlaceholderId = "placeholder";

  /// <summary>Id of the catalog of homes.</summary>
  public const string HomeId = "home";

  /// <summary>
  /// All catalogs in the order the user sees them. The first one is the default. To add a catalog, put its files into
  /// <c>Resources/Game/&lt;folder&gt;/Catalog/</c> and add it here; the generation form and the settings follow, and all realizers draw
  /// its levels. When the library gets a new map builder for a catalog, name it there too.
  /// </summary>
  public static IReadOnlyList<ThemeCatalogSource> All { get; } =
  [
    new(PlaceholderId, "Placeholder", "AdvPlaceholder", ["placeholder"]),
    new(HomeId, "Home", "Home", ["room.bathroom", "room.toilet"]),
  ];

  /// <summary>
  /// Finds a catalog of the editor.
  /// </summary>
  /// <param name="id">Id, in any case; null for none.</param>
  /// <returns>The catalog; null when the editor has none with this id.</returns>
  public static ThemeCatalogSource? Find(string? id) => All.FirstOrDefault(source => string.Equals(source.Id, id, StringComparison.OrdinalIgnoreCase));
}
