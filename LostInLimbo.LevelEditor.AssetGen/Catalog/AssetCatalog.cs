using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// The part of a theme catalog that says what models and materials have to be. The editor and its tests check the catalog as a
/// whole; here only what models need is looked at.
/// </summary>
public sealed class AssetCatalog
{
  /// <summary>Parameter of a material that names its shared Stride material.</summary>
  public const string SharedMaterialParameter = "material";

  /// <summary>All assets; upper and lower case make no difference.</summary>
  private readonly Dictionary<string, ThmAsset> _assets;

  /// <summary>All materials; upper and lower case make no difference.</summary>
  private readonly Dictionary<string, ThmMaterial> _materials;

  /// <summary>Name of the file with each texture set.</summary>
  private readonly Dictionary<string, string> _textureSetFiles = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>Name of the file with each wear set.</summary>
  private readonly Dictionary<string, string> _wearSetFiles = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>The same assets and materials, and the color, texture and wear sets, whose keys may be written in any case too.</summary>
  private readonly ThmAssets _data;

  /// <summary>What holds for all assets; null when nobody wrote it.</summary>
  private readonly string? _general;

  /// <summary>Technical facts that hold for all assets; null for none.</summary>
  private readonly ThmCatalogMeta? _meta;

  /// <summary>Name of the file with each asset.</summary>
  private readonly Dictionary<string, string> _assetFiles = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>Name of the file with each material.</summary>
  private readonly Dictionary<string, string> _materialFiles = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>
  /// Uses the data of a catalog.
  /// </summary>
  /// <param name="theme">Folder of the theme.</param>
  /// <param name="data">Materials and assets.</param>
  /// <param name="parts">Files from which the data was joined; null when all of it is in the main one.</param>
  /// <exception cref="AssetGenException">Two keys differ only in case.</exception>
  public AssetCatalog(string theme, ThmAssets data, IReadOnlyList<(string File, ThmAssets Assets)>? parts = null)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(theme);
    ArgumentNullException.ThrowIfNull(data);
    Theme = theme;
    _general = Text(data.Description);
    _meta = data.Meta;
    foreach ((string file, ThmAssets assets) in parts ?? [])
    {
      foreach (string key in assets.Assets.Keys) _assetFiles[key] = file;
      foreach (string key in assets.Materials.Keys) _materialFiles[key] = file;
      foreach (string key in assets.TextureSets.Keys) _textureSetFiles[key] = file;
      foreach (string key in assets.WearSets.Keys) _wearSetFiles[key] = file;
    }
    try
    {
      _assets = new Dictionary<string, ThmAsset>(data.Assets, StringComparer.OrdinalIgnoreCase);
      _materials = new Dictionary<string, ThmMaterial>(data.Materials, StringComparer.OrdinalIgnoreCase);
      _data = data with
      {
        Assets = _assets, Materials = _materials, ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>>(data.ColorSets, StringComparer.OrdinalIgnoreCase),
        TextureSets = new Dictionary<string, ThmTextureSet>(data.TextureSets, StringComparer.OrdinalIgnoreCase),
        WearSets = new Dictionary<string, ThmWearSet>(data.WearSets, StringComparer.OrdinalIgnoreCase),
      };
    }
    catch (ArgumentException exception)
    {
      throw new AssetGenException($"The catalog of {theme} has two keys that differ only in case.", exception);
    }
    (Models, IReadOnlyList<CatalogProblem> problems) = FindModels();
    SharedMaterials = FindSharedMaterials();
    Problems = [.. problems, .. FindWrongNumbers(), .. FindWrongTextureSets(), .. FindUnknownWear()];
    WearSets = [.. _data.WearSets.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => (entry.Key, entry.Value.TextureSize))];
  }

  /// <summary>Folder of the theme.</summary>
  public string Theme { get; }

  /// <summary>Whether it gives triangle budgets to any tags. Otherwise nobody expects a model to have one.</summary>
  public bool HasTriangleBudgets => _meta is { TriangleBudget.Count: > 0 };

  /// <summary>Models that assets name, sorted by id.</summary>
  public IReadOnlyList<CatalogModel> Models { get; }

  /// <summary>Shared materials that materials of the catalog name, sorted by id, with the keys of those materials.</summary>
  public IReadOnlyList<(AssetLocation Location, IReadOnlyList<string> Keys)> SharedMaterials { get; }

  /// <summary>Ways to wear out, sorted, with the pixels along each side of their images.</summary>
  public IReadOnlyList<(string Key, int TextureSize)> WearSets { get; }

  /// <summary>Models and materials that aren't written like ids, wrong numbers of materials, texture sets that can't be drawn, and unknown wear.</summary>
  public IReadOnlyList<CatalogProblem> Problems { get; }

  /// <summary>Name of the file with an asset.</summary>
  /// <param name="key">Key of the asset, in any case.</param>
  /// <returns>Name; the main file's when it isn't known.</returns>
  public string FileOfAsset(string key) => _assetFiles.GetValueOrDefault(key, AssetsParts.MainFile);

  /// <summary>Name of the file with a material.</summary>
  /// <param name="key">Key of the material, in any case.</param>
  /// <returns>Name; the main file's when it isn't known.</returns>
  public string FileOfMaterial(string key) => _materialFiles.GetValueOrDefault(key, AssetsParts.MainFile);

  /// <summary>Name of the file with a wear set.</summary>
  /// <param name="key">Key of the set, in any case.</param>
  /// <returns>Name; the main file's when it isn't known.</returns>
  public string FileOfWearSet(string key) => _wearSetFiles.GetValueOrDefault(key, AssetsParts.MainFile);

  /// <summary>
  /// Reads the catalog of a theme from all its files.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="theme">Folder of the theme.</param>
  /// <returns>Catalog.</returns>
  /// <exception cref="AssetGenException">The main file is missing, a file is wrong, or two have the same entry.</exception>
  public static AssetCatalog Read(RepoPaths paths, string theme)
  {
    ArgumentNullException.ThrowIfNull(paths);
    string file = paths.CatalogFile(theme);
    if (!File.Exists(file)) throw new AssetGenException($"There is no catalog \"{theme}\": {paths.Show(file)} is missing.");
    (string File, ThmAssets Assets)[] parts = [.. paths.CatalogFiles(theme).Select(name => (name, ReadPart(paths, paths.CatalogFile(theme, name))))];
    try
    {
      return new AssetCatalog(theme, AssetsParts.Join(parts), parts);
    }
    catch (ArgumentException exception)
    {
      throw new AssetGenException($"{paths.Show(Path.GetDirectoryName(file)!)}: {exception.Message}", exception);
    }
  }

  /// <summary>
  /// Reads one file of a catalog.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="file">Path of the file.</param>
  /// <returns>Its content.</returns>
  /// <exception cref="AssetGenException">The file is wrong.</exception>
  private static ThmAssets ReadPart(RepoPaths paths, string file)
  {
    try
    {
      return LevelGenSerializer.DeserializeAssets(File.ReadAllText(file));
    }
    catch (ArgumentException exception)
    {
      throw new AssetGenException($"{paths.Show(file)}: {exception.InnerException?.Message ?? exception.Message}", exception);
    }
  }

  /// <summary>
  /// Tells everything about the model of an asset.
  /// </summary>
  /// <param name="key">Key of the asset, in any case.</param>
  /// <returns>Brief.</returns>
  /// <exception cref="AssetGenException">There is no such asset.</exception>
  public AssetBrief Brief(string key)
  {
    ArgumentNullException.ThrowIfNull(key);
    // The key as written in the catalog.
    string? known = _assets.Keys.FirstOrDefault(candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));
    if (known == null) throw new AssetGenException($"The catalog of {Theme} has no asset \"{key}\".{Similar(key)}");
    return BriefBuilder.Build(known, _data, _general, _meta);
  }

  /// <summary>
  /// Finds a model that assets name.
  /// </summary>
  /// <param name="id">Id of the model.</param>
  /// <returns>Model.</returns>
  /// <exception cref="AssetGenException">No asset names it.</exception>
  public CatalogModel Model(string id)
  {
    ArgumentNullException.ThrowIfNull(id);
    return Models.FirstOrDefault(model => model.Location.Id == id)
      ?? throw new AssetGenException($"No asset in the catalog of {Theme} has the model \"{id}\".");
  }

  /// <summary>
  /// Tells what the catalog says about a shared material in numbers.
  /// </summary>
  /// <param name="material">Shared material.</param>
  /// <returns>Numbers of the first material that names it; none when no material does.</returns>
  public MaterialNumbers NumbersOf(AssetLocation material) =>
    SharedMaterials.Where(entry => entry.Location == material).Select(entry => MaterialNumbers.Read(_materials[entry.Keys[0]]).Numbers).FirstOrDefault() ?? MaterialNumbers.None;

  /// <summary>
  /// Adds to shared materials what the catalog says about them in numbers.
  /// </summary>
  /// <param name="materials">Shared materials.</param>
  /// <returns>The same materials with their numbers.</returns>
  public IEnumerable<(AssetLocation Location, MaterialNumbers Numbers)> WithNumbers(IEnumerable<AssetLocation> materials) =>
    materials.Select(material => (material, NumbersOf(material)));

  /// <summary>
  /// Finds numbers that are wrong, or that differ although the Stride material is the same: only the color can.
  /// </summary>
  /// <returns>Problems.</returns>
  private IEnumerable<CatalogProblem> FindWrongNumbers()
  {
    foreach (string key in _materials.Keys.Order(StringComparer.Ordinal))
      foreach (string problem in MaterialNumbers.Read(_materials[key]).Problems.Concat(MaterialLight.Read(_materials[key]).Problems)) yield return new CatalogProblem(FileOfMaterial(key), $"materials/{key}: {problem}");
    foreach ((AssetLocation location, IReadOnlyList<string> keys) in SharedMaterials)
      if (keys.Select(key => MaterialNumbers.Read(_materials[key]).Numbers).Distinct().Count() > 1)
        yield return new CatalogProblem(FileOfMaterial(keys[0]), $"{string.Join(", ", keys)} name the same material \"{location.Id}\", but have different numbers for {MaterialNumbers.OpacityParameter}, {MaterialNumbers.RoughnessParameter}, {MaterialNumbers.FrostParameter}, {MaterialNumbers.GlowParameter}, {MaterialNumbers.MetalParameter} or {MaterialNumbers.RepeatParameter}.");
  }

  /// <summary>
  /// Finds materials with a texture set that the editor can't draw as meant, and pictures that overlap in their image. Whether each set makes
  /// sense by itself is checked by the library.
  /// </summary>
  /// <returns>Problems.</returns>
  private IEnumerable<CatalogProblem> FindWrongTextureSets()
  {
    var users = _materials.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => (entry.Key, Set: MaterialTextureSets.SetOf(entry.Value), Shared: Shared(entry.Value)))
      .Where(user => user.Set != null).ToList();
    foreach ((string key, string? set, string? shared) in users)
    {
      if (shared == null) yield return new CatalogProblem(FileOfMaterial(key), $"materials/{key}: it has the texture set \"{set}\", but no \"{SharedMaterialParameter}\" with the image.");
      if (MaterialNumbers.Read(_materials[key]).Numbers.Repeat != null)
        yield return new CatalogProblem(FileOfMaterial(key), $"materials/{key}: it has the texture set \"{set}\", which says how large its pictures are, so \"{MaterialNumbers.RepeatParameter}\" makes no sense.");
    }

    // Sets may share an image. A part that is the same in both is meant.
    foreach (var image in users.Where(user => user.Shared != null).GroupBy(user => user.Shared!, user => user.Set!, StringComparer.Ordinal))
    {
      var pictures = image.Distinct(StringComparer.OrdinalIgnoreCase)
        .SelectMany(set => (_data.TextureSets.GetValueOrDefault(set)?.Textures ?? []).Select((texture, index) => (Set: set, Index: index, texture.Rect))).ToList();
      for (int first = 0; first < pictures.Count; first++)
        for (int second = first + 1; second < pictures.Count; second++)
          if (pictures[first].Rect != pictures[second].Rect && Overlap(pictures[first].Rect, pictures[second].Rect))
            yield return new CatalogProblem(_textureSetFiles.GetValueOrDefault(pictures[second].Set, AssetsParts.MainFile),
              $"textureSets/{pictures[second].Set}: picture {pictures[second].Index} overlaps picture {pictures[first].Index} of {pictures[first].Set} in the image of \"{image.Key}\".");
    }
  }

  /// <summary>
  /// Finds materials that wear out in a way the catalog doesn't have.
  /// </summary>
  /// <returns>Problems.</returns>
  private IEnumerable<CatalogProblem> FindUnknownWear() => _materials.OrderBy(entry => entry.Key, StringComparer.Ordinal)
    .Select(entry => (entry.Key, Set: MaterialWearSets.SetOf(entry.Value)))
    .Where(user => user.Set != null && !_data.WearSets.ContainsKey(user.Set))
    .Select(user => new CatalogProblem(FileOfMaterial(user.Key), $"materials/{user.Key}: it has the wear \"{user.Set}\", which isn't in \"wearSets\"."));

  /// <summary>Whether two places in an image have pixels in common.</summary>
  private static bool Overlap(ThmPixelRect first, ThmPixelRect second) => first.Left < second.Left + second.Width && second.Left < first.Left + first.Width
    && first.Top < second.Top + second.Height && second.Top < first.Top + first.Height;

  /// <summary>
  /// Groups the assets by their model.
  /// </summary>
  /// <returns>Models, and the ones that aren't written like ids.</returns>
  private (IReadOnlyList<CatalogModel> Models, IReadOnlyList<CatalogProblem> Problems) FindModels()
  {
    var models = new SortedDictionary<string, List<AssetBrief>>(StringComparer.Ordinal);
    var problems = new List<CatalogProblem>();
    foreach (string key in _assets.Keys.Order(StringComparer.Ordinal))
    {
      if (Text(_assets[key].Model) is not { } id) continue;
      if (!AssetLocation.IsId(id))
      {
        problems.Add(new CatalogProblem(FileOfAsset(key), $"assets/{key}: the model \"{id}\" is not written like an id (small letters, digits, \"_\" and \"/\")."));
        continue;
      }
      if (!models.TryGetValue(id, out List<AssetBrief>? users)) models[id] = users = [];
      users.Add(Brief(key));
    }
    foreach (string key in _materials.Keys.Order(StringComparer.Ordinal))
      if (Shared(_materials[key]) is { } id && !AssetLocation.IsId(id))
        problems.Add(new CatalogProblem(FileOfMaterial(key), $"materials/{key}: the material \"{id}\" is not written like an id (small letters, digits, \"_\" and \"/\")."));

    var lights = new LightPictureFinder(_data);
    return ([.. models.Select(entry =>
    {
      IReadOnlyList<LightPicture>[] pictures = [.. entry.Value.Select(user => lights.Find(_assets[user.Key]))];
      string[] others = [.. entry.Value.Where((_, i) => !LightPictureFinder.IsSame(pictures[0], pictures[i])).Select(user => user.Key)];
      return new CatalogModel(
        new AssetLocation(Theme, EnAssetGroup.Models, entry.Key), entry.Value,
        [
          .. Differences(entry.Value), .. others.Select(other => $"{entry.Value[0].Key} and {other} name the same model, but need different pictures of their light."),
          .. entry.Value.SelectMany((user, i) => ColorSetsOf(pictures[i]).Select(slot =>
            $"{user.Key}: light shines through \"{slot.Name}\", whose material has the color set \"{slot.ColorSet}\". The picture of that light is made in one color, so the material needs a color of its own.")),
        ])
      {
        LightPictures = pictures[0],
      };
    })], problems);
  }

  /// <summary>
  /// Finds the parts of a lamp that color its light in a color of a set.
  /// </summary>
  /// <param name="pictures">Pictures of its light.</param>
  /// <returns>Each part once, also when several looks have it.</returns>
  private static IEnumerable<(string Name, string ColorSet)> ColorSetsOf(IReadOnlyList<LightPicture> pictures) =>
    pictures.SelectMany(picture => picture.Slots).Where(slot => slot.ColorSet != null).Select(slot => (slot.Name, slot.ColorSet!)).Distinct();

  /// <summary>
  /// Groups the materials by their shared Stride material.
  /// </summary>
  /// <returns>Shared materials and the keys that name them; without those not written like ids.</returns>
  private IReadOnlyList<(AssetLocation Location, IReadOnlyList<string> Keys)> FindSharedMaterials() =>
  [
    .. _materials
      .Select(entry => (entry.Key, Id: Shared(entry.Value)))
      .Where(entry => AssetLocation.IsId(entry.Id))
      .GroupBy(entry => entry.Id!, entry => entry.Key)
      .OrderBy(group => group.Key, StringComparer.Ordinal)
      .Select(group => (new AssetLocation(Theme, EnAssetGroup.Materials, group.Key), (IReadOnlyList<string>)[.. group.Order(StringComparer.Ordinal)])),
  ];

  /// <summary>
  /// Tells why assets can't share a model.
  /// </summary>
  /// <param name="users">Assets that name the same model.</param>
  /// <returns>Differences to the first asset.</returns>
  private static IReadOnlyList<string> Differences(IReadOnlyList<AssetBrief> users)
  {
    var problems = new List<string>();
    AssetBrief main = users[0];
    foreach (AssetBrief other in users.Skip(1))
    {
      if (!BoundsRules.IsSame(main.Bounds, other.Bounds))
        problems.Add($"{main.Key} and {other.Key} name the same model, but need different sizes.");
      if (!main.Slots.Select(slot => slot.Name).SequenceEqual(other.Slots.Select(slot => slot.Name), StringComparer.Ordinal))
        problems.Add($"{main.Key} and {other.Key} name the same model, but have different slots.");
    }
    return problems;
  }

  /// <summary>
  /// Id of the shared Stride material that a material names.
  /// </summary>
  /// <param name="material">Material of the catalog.</param>
  /// <returns>Id as written; null for none.</returns>
  internal static string? Shared(ThmMaterial material) => Text(material.Params.GetValueOrDefault(SharedMaterialParameter));

  /// <summary>
  /// Color of a material.
  /// </summary>
  /// <param name="data">Shared tables of its catalog.</param>
  /// <param name="material">Material.</param>
  /// <returns>Color as written, or the first one of its color set; null for none.</returns>
  internal static string? Color(ThmAssets data, ThmMaterial material) => Text(MaterialColorSets.ColorOf(data, material, 0));

  /// <summary>
  /// Name of the way in which a material wears out.
  /// </summary>
  /// <param name="material">Material of the catalog.</param>
  /// <returns>Name as written; null for none.</returns>
  internal static string? Wear(ThmMaterial material) => Text(MaterialWearSets.SetOf(material));

  /// <summary>
  /// Text without the difference between empty and missing.
  /// </summary>
  /// <param name="text">Text.</param>
  /// <returns>Text; null when it is empty.</returns>
  internal static string? Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

  /// <summary>
  /// Suggests keys for a misspelled or shortened one.
  /// </summary>
  /// <param name="key">Unknown key.</param>
  /// <returns>Sentence with a space before it; empty when nothing is similar.</returns>
  private string Similar(string key)
  {
    const int maxSuggestions = 5;
    string last = key[(key.LastIndexOf('.') + 1)..];
    if (last.Length == 0) return string.Empty;
    string[] similar = _assets.Keys.Where(candidate => candidate.Contains(last, StringComparison.OrdinalIgnoreCase))
      .Order(StringComparer.Ordinal).Take(maxSuggestions).ToArray();
    return similar.Length == 0 ? string.Empty : $" Similar: {string.Join(", ", similar)}.";
  }
}
