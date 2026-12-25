using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// The theme catalogs new levels can be made from, and which of them is picked. The files of a catalog are read when they are first
/// needed. Game thread only.
/// </summary>
public interface ICatalogLibrary
{
  /// <summary>All catalogs, in the order to show them. Never empty; the first is the default.</summary>
  IReadOnlyList<ThemeCatalogSource> Sources { get; }

  /// <summary>The catalog new levels are made from.</summary>
  ThemeCatalogSource Selected { get; }

  /// <summary>
  /// Finds a catalog by its id.
  /// </summary>
  /// <param name="id">Id, in any case; null for none.</param>
  /// <returns>The catalog; null when there is none with this id.</returns>
  ThemeCatalogSource? Find(string? id);

  /// <summary>
  /// Picks the catalog new levels are made from. Its files aren't read yet.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  /// <exception cref="ArgumentException">There is no such catalog.</exception>
  void Select(string id);

  /// <summary>
  /// Gives the content of a catalog, or why it can't be used. Reads the files at the first call only, also when they are wrong.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  /// <returns>Always the same outcome for the same catalog.</returns>
  /// <exception cref="ArgumentException">There is no such catalog.</exception>
  LoadedCatalog Get(string id);
}

/// <summary>
/// Library of the editor's theme catalogs. Logs what is wrong with a catalog when it is read.
/// </summary>
public sealed class CatalogLibrary : GameServiceBase, ICatalogLibrary
{
  /// <summary>Reads the files of a catalog.</summary>
  private readonly Func<ThemeCatalogSource, LoadedCatalog> _load;

  /// <summary>Catalogs read so far, by id.</summary>
  private readonly Dictionary<string, LoadedCatalog> _loaded = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>
  /// Creates the library. Reads nothing.
  /// </summary>
  /// <param name="sources">Catalogs to choose from, in the order to show them.</param>
  /// <param name="load">Reads the files of a catalog; must not throw because of what is in them.</param>
  /// <param name="selectedId">Id of the catalog picked first; the first catalog is taken when null or unknown.</param>
  /// <exception cref="ArgumentNullException"><paramref name="sources"/> or <paramref name="load"/> is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="sources"/> is empty, or two of them have the same id.</exception>
  public CatalogLibrary(IReadOnlyList<ThemeCatalogSource> sources, Func<ThemeCatalogSource, LoadedCatalog> load, string? selectedId = null)
  {
    ArgumentNullException.ThrowIfNull(sources);
    _load = load ?? throw new ArgumentNullException(nameof(load));
    if (sources.Count == 0) throw new ArgumentException("At least one catalog is needed.", nameof(sources));
    if (sources.DistinctBy(source => source.Id, StringComparer.OrdinalIgnoreCase).Count() != sources.Count)
      throw new ArgumentException("Two catalogs have the same id.", nameof(sources));

    Sources = [.. sources];
    Selected = Find(selectedId) ?? Sources[0];
  }

  /// <inheritdoc />
  public IReadOnlyList<ThemeCatalogSource> Sources { get; }

  /// <inheritdoc />
  public ThemeCatalogSource Selected { get; private set; }

  /// <inheritdoc />
  public ThemeCatalogSource? Find(string? id) =>
    Sources.FirstOrDefault(source => string.Equals(source.Id, id, StringComparison.OrdinalIgnoreCase));

  /// <inheritdoc />
  public void Select(string id) => Selected = Require(id);

  /// <inheritdoc />
  public LoadedCatalog Get(string id)
  {
    ThemeCatalogSource source = Require(id);
    if (_loaded.TryGetValue(source.Id, out LoadedCatalog? known)) return known;

    LoadedCatalog catalog = _load(source);
    _loaded.Add(source.Id, catalog);
    foreach (string problem in catalog.Problems) Log.Error($"LevelGen: The theme catalog \"{source.Name}\" can't be used - {problem}");
    foreach (string warning in catalog.Warnings) Log.Warning($"LevelGen: Theme catalog \"{source.Name}\" - {warning}");
    return catalog;
  }

  /// <summary>
  /// Finds a catalog that must exist.
  /// </summary>
  /// <param name="id">Id.</param>
  /// <returns>The catalog.</returns>
  /// <exception cref="ArgumentException">There is no such catalog.</exception>
  private ThemeCatalogSource Require(string id) =>
    Find(id) ?? throw new ArgumentException($"There is no theme catalog \"{id}\".", nameof(id));
}
