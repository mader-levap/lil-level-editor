using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Answers requests about the theme catalog of the world shown (<see cref="LilWorldMeta.Catalog"/>), which may differ from the
/// editor's own when the map was imported. Engine-free and only reading, like <see cref="WorldInspector"/>, which calls it.
/// </summary>
/// <remarks>
/// Entries are named by the paths that validation issues use (<c>assets/home.tv.crt</c>, <c>home/zones/bathroom</c>), so the key
/// of an issue's subject can be looked up as it is.
/// </remarks>
internal static class CatalogInspector
{
  /// <summary>Kinds accepted by <c>catalog/entries</c>.</summary>
  public static readonly IReadOnlyList<string> Kinds = [AssetsPath, MaterialsPath, BoundaryTypesPath, ColorSetsPath, TextureSetsPath, WearSetsPath, "themes"];

  /// <summary>Path of the assets.</summary>
  private const string AssetsPath = "assets";

  /// <summary>Path of the materials.</summary>
  private const string MaterialsPath = "materials";

  /// <summary>Path of the boundary types.</summary>
  private const string BoundaryTypesPath = "boundaryTypes";

  /// <summary>Path of the color sets.</summary>
  private const string ColorSetsPath = "colorSets";

  /// <summary>Path of the texture sets.</summary>
  private const string TextureSetsPath = "textureSets";

  /// <summary>Path of the wear sets.</summary>
  private const string WearSetsPath = "wearSets";

  /// <summary>Path of the degeneration data.</summary>
  private const string DegenerationPath = "degeneration";

  /// <summary>Path of the description of all assets and materials.</summary>
  private const string DescriptionPath = "description";

  /// <summary>Path of a theme without a key, which only a faulty catalog has.</summary>
  private const string NoKeyPath = "(no key)";

  /// <summary>
  /// Lists the catalog's entries of one kind in short form, in key order.
  /// </summary>
  /// <param name="request">Request (<c>kind</c>, paging).</param>
  /// <param name="world">World.</param>
  /// <returns>Page of entries.</returns>
  /// <exception cref="InspectException">Missing or unknown kind, bad paging, or a world without a catalog.</exception>
  public static DatInspectPage Entries(InspectRequest request, LilWorld world)
  {
    string kind = request.Text("kind") ?? throw new InspectException($"Parameter 'kind' is required: {string.Join(", ", Kinds)}.");
    ThmCatalog catalog = RequireCatalog(world);
    return WorldInspector.NormalizeKind(kind) switch
    {
      "assets" => WorldInspector.Page(request, catalog.Assets.Assets.ToList(), pair =>
        new DatInspectCatalogItem($"{AssetsPath}/{pair.Key}", null, pair.Value.Kind.ToString(), NullIfEmpty(pair.Value.Tags))),
      "materials" => WorldInspector.Page(request, catalog.Assets.Materials.ToList(), pair =>
        new DatInspectCatalogItem($"{MaterialsPath}/{pair.Key}", null, null, NullIfEmpty(pair.Value.Tags))),
      "boundarytypes" => WorldInspector.Page(request, catalog.Assets.BoundaryTypes.ToList(), pair =>
        new DatInspectCatalogItem($"{BoundaryTypesPath}/{pair.Key}", null, pair.Value.Kind.ToString(), null)),
      "colorsets" => WorldInspector.Page(request, catalog.Assets.ColorSets.Keys.ToList(), key =>
        new DatInspectCatalogItem($"{ColorSetsPath}/{key}", null, null, null)),
      "texturesets" => WorldInspector.Page(request, catalog.Assets.TextureSets.Keys.ToList(), key =>
        new DatInspectCatalogItem($"{TextureSetsPath}/{key}", null, null, null)),
      "wearsets" => WorldInspector.Page(request, catalog.Assets.WearSets.Keys.ToList(), key =>
        new DatInspectCatalogItem($"{WearSetsPath}/{key}", null, null, null)),
      "themes" => WorldInspector.Page(request, catalog.Themes.Values.ToList(), theme =>
        new DatInspectCatalogItem(PathOf(theme), theme.Name, null, null)),
      _ => throw new InspectException($"Unknown kind '{kind}'. Kinds: {string.Join(", ", Kinds)}."),
    };
  }

  /// <summary>
  /// Finds one entry, or a part of one, by its path.
  /// </summary>
  /// <param name="request">Request (<c>key</c>).</param>
  /// <param name="world">World.</param>
  /// <returns>Entry in the library's catalog format, whose keys keep their spelling.</returns>
  /// <exception cref="InspectException">Missing key, a key that names a whole table, no such entry, or a world without a catalog.</exception>
  public static DatInspectCatalogEntry Entry(InspectRequest request, LilWorld world)
  {
    string key = request.Text("key") ?? throw new InspectException(
      $"Parameter 'key' is required: the path of an entry, for example '{AssetsPath}/<key>', '<theme>/zones/<key>', '{DegenerationPath}' or '{DescriptionPath}'.");
    ThmCatalog catalog = RequireCatalog(world);
    if (IsTable(key))
      throw new InspectException($"'{key}' is a whole table. List it with catalog/entries, or name an entry: '{key}/<key>'.");

    if (key == DescriptionPath)
      return new DatInspectCatalogEntry(key, catalog.Assets.Description is { Length: > 0 } description
        ? JsonValue.Create(description)
        : throw new InspectException("The catalog has no general description.", InspectResponse.NotFound));

    string[] parts = key.Split('/');
    if (IsTable(parts[0]))
      return new DatInspectCatalogEntry(key, Follow(Parse(LevelGenSerializer.SerializeAssets(catalog.Assets)), key, parts, 0, false));
    if (parts[0] == DegenerationPath)
      return new DatInspectCatalogEntry(key, Follow(Parse(LevelGenSerializer.SerializeDegeneration(catalog.Degeneration)), key, parts, 1, false));

    foreach (ThmTheme theme in catalog.Themes.Values)
    {
      string path = PathOf(theme);
      if (!key.Equals(path, System.StringComparison.OrdinalIgnoreCase) && !key.StartsWith(path + "/", System.StringComparison.OrdinalIgnoreCase)) continue;
      return new DatInspectCatalogEntry(
        key, Follow(Parse(LevelGenSerializer.SerializeTheme(theme)), key, parts, path.Split('/').Length, true));
    }
    throw new InspectException($"No catalog entry '{key}': there is no theme '{parts[0]}'.{Hint(catalog, key)}", InspectResponse.NotFound);
  }

  /// <summary>
  /// Whether a path names one of the shared tables.
  /// </summary>
  /// <param name="path">First part of a path.</param>
  /// <returns>True for a table.</returns>
  private static bool IsTable(string path) => path is AssetsPath or MaterialsPath or BoundaryTypesPath or ColorSetsPath or TextureSetsPath or WearSetsPath;

  /// <summary>
  /// Follows a path through the JSON of a catalog file.
  /// </summary>
  /// <param name="root">The file.</param>
  /// <param name="key">Whole path, for the error message.</param>
  /// <param name="parts">Parts of the path.</param>
  /// <param name="index">First part to follow.</param>
  /// <param name="isTheme">Whether the file is a theme.</param>
  /// <returns>What the path leads to.</returns>
  /// <exception cref="InspectException">The path leads nowhere.</exception>
  private static JsonNode Follow(JsonNode root, string key, string[] parts, int index, bool isTheme)
  {
    JsonNode node = root;
    string? firstStep = null;
    for (int steps = 0; index < parts.Length; steps++)
    {
      // Paths name a value of a knob right after the knob; in the file, the knob has a table of them.
      bool isKnob = isTheme && steps == 2 && firstStep == "knobs";
      JsonNode? next = null;
      int used = isKnob && node["values"] is { } values ? Step(values, parts, index, out next) : 0;
      if (used == 0) used = Step(node, parts, index, out next);
      if (used == 0 || next == null)
        throw new InspectException(
          $"No catalog entry '{key}': '{string.Join('/', parts, 0, index)}' has no '{parts[index]}'.", InspectResponse.NotFound);

      firstStep ??= parts[index];
      index += used;
      node = next;
    }
    return node;
  }

  /// <summary>
  /// Goes from an object to one of its members, or from a list to one of its items. Upper and lower case make no difference in keys;
  /// a member spelled exactly as asked for comes first.
  /// </summary>
  /// <param name="node">Where to start.</param>
  /// <param name="parts">Parts of the path.</param>
  /// <param name="index">Part that names the member or item.</param>
  /// <param name="next">Member or item; null when there is none.</param>
  /// <returns>Number of parts used: more than one for a faulty key with slashes in it, 0 when nothing was found.</returns>
  private static int Step(JsonNode node, string[] parts, int index, out JsonNode? next)
  {
    next = null;
    if (node is JsonArray items)
    {
      if (!int.TryParse(parts[index], NumberStyles.None, CultureInfo.InvariantCulture, out int item) || item >= items.Count) return 0;
      next = items[item];
      return 1;
    }
    if (node is not JsonObject members) return 0;
    for (int count = parts.Length - index; count > 0; count--)
    {
      string name = string.Join('/', parts, index, count);
      if (!members.TryGetPropertyValue(name, out next))
        next = members.FirstOrDefault(member => member.Key.Equals(name, System.StringComparison.OrdinalIgnoreCase)).Value;
      if (next != null) return count;
    }
    return 0;
  }

  /// <summary>
  /// Suggests the path of an entry that was named by its key alone, as map objects name their assets.
  /// </summary>
  /// <param name="catalog">Catalog.</param>
  /// <param name="key">Key as given.</param>
  /// <returns>Sentence with a leading space; empty when no table has the key.</returns>
  private static string Hint(ThmCatalog catalog, string key)
  {
    string? path = catalog.Assets.Assets.ContainsKey(key) ? AssetsPath
      : catalog.Assets.Materials.ContainsKey(key) ? MaterialsPath
      : catalog.Assets.BoundaryTypes.ContainsKey(key) ? BoundaryTypesPath
      : catalog.Assets.ColorSets.ContainsKey(key) ? ColorSetsPath
      : catalog.Assets.TextureSets.ContainsKey(key) ? TextureSetsPath
      : catalog.Assets.WearSets.ContainsKey(key) ? WearSetsPath : null;
    return path == null ? "" : $" Did you mean '{path}/{key}'?";
  }

  /// <summary>
  /// Returns the world's catalog or fails.
  /// </summary>
  /// <param name="world">World.</param>
  /// <returns>Catalog.</returns>
  /// <exception cref="InspectException">The world has none.</exception>
  private static ThmCatalog RequireCatalog(LilWorld world) => world.Meta.Catalog ?? throw new InspectException(
    "The world has no theme catalog (it was not made by a generation run).", InspectResponse.Conflict);

  /// <summary>
  /// Path of a theme, as issues write it.
  /// </summary>
  /// <param name="theme">Theme.</param>
  /// <returns>Its key; never empty.</returns>
  private static string PathOf(ThmTheme theme) => theme.Key.Length == 0 ? NoKeyPath : theme.Key;

  /// <summary>
  /// Parses JSON written by the library.
  /// </summary>
  /// <param name="json">JSON object.</param>
  /// <returns>JSON tree.</returns>
  private static JsonNode Parse(string json) => JsonNode.Parse(json)!; // An object, never the literal null.

  /// <summary>
  /// Leaves out an empty list.
  /// </summary>
  /// <param name="items">List.</param>
  /// <returns>The list; null when it is empty.</returns>
  private static IReadOnlyList<string>? NullIfEmpty(IReadOnlyList<string> items) => items.Count == 0 ? null : items;
}
