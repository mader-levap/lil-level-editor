using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// <see cref="ICatalogLibrary"/> of two catalogs whose content the test can change at any time; both are good at first.
/// </summary>
internal sealed class FakeCatalogLibrary : ICatalogLibrary
{
  /// <summary>Id of the first catalog, that of the placeholder catalog, so the default.</summary>
  public const string First = ThemeCatalogs.PlaceholderId;

  /// <summary>Id of the second catalog.</summary>
  public const string Second = "second";

  /// <summary>A builder both catalogs have, the default of the second.</summary>
  public const string RoomBuilder = "room.bathroom";

  /// <summary>A builder that only the first catalog has.</summary>
  public const string FirstOnlyBuilder = "room.toilet";

  /// <summary>
  /// Creates the library with the first catalog picked.
  /// </summary>
  public FakeCatalogLibrary()
  {
    Selected = Sources[0];
    Contents = Sources.ToDictionary(source => source.Id, source => LoadedCatalog.Usable(TestCatalogs.WithId(source.Id)));
  }

  /// <summary>Outcome of <see cref="Get"/> by catalog id.</summary>
  public Dictionary<string, LoadedCatalog> Contents { get; }

  /// <summary>Ids that <see cref="Get"/> was asked for, in order.</summary>
  public List<string> Requests { get; } = [];

  /// <inheritdoc />
  public IReadOnlyList<ThemeCatalogSource> Sources { get; } = 
  [
    new(First, "First one", "FirstFolder", [StartForm.LibraryBuilder, RoomBuilder, FirstOnlyBuilder]),
    new(Second, "Second one", "SecondFolder", [RoomBuilder, StartForm.LibraryBuilder]),
  ];

  /// <inheritdoc />
  public ThemeCatalogSource Selected { get; private set; }

  /// <inheritdoc />
  public ThemeCatalogSource? Find(string? id) => Sources.FirstOrDefault(source => string.Equals(source.Id, id, StringComparison.OrdinalIgnoreCase));

  /// <inheritdoc />
  public void Select(string id) => Selected = Find(id) ?? throw new ArgumentException("No such catalog.", nameof(id));

  /// <inheritdoc />
  public LoadedCatalog Get(string id)
  {
    Requests.Add(id);
    return Contents[Find(id)!.Id];
  }

  /// <summary>
  /// Makes a catalog unusable.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  /// <param name="problems">Why it can't be used; at least one.</param>
  public void Break(string id, params string[] problems) => Contents[id] = LoadedCatalog.Unusable(problems);
}
