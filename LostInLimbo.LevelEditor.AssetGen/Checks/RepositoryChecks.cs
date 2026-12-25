using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Glb;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Checks whether catalog, exported files and Stride assets fit together. Changes nothing.
/// </summary>
public sealed class RepositoryChecks
{
  /// <summary>Repository.</summary>
  private readonly RepoPaths _paths;

  /// <summary>Catalog.</summary>
  private readonly AssetCatalog _catalog;

  /// <summary>Findings so far.</summary>
  private readonly List<Finding> _findings = [];

  /// <summary>Lines about the models.</summary>
  private readonly List<string> _models = [];

  /// <summary>Assets that are always compiled; empty when the package file can't be read.</summary>
  private IReadOnlyList<RootAssetInfo> _roots = [];

  /// <summary>
  /// Prepares the checks.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="catalog">Catalog.</param>
  private RepositoryChecks(RepoPaths paths, AssetCatalog catalog)
  {
    _paths = paths;
    _catalog = catalog;
  }

  /// <summary>
  /// Checks everything that belongs to a catalog.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="catalog">Catalog.</param>
  /// <returns>Report.</returns>
  public static CheckReport CheckAll(RepoPaths paths, AssetCatalog catalog)
  {
    ArgumentNullException.ThrowIfNull(paths);
    ArgumentNullException.ThrowIfNull(catalog);
    var checks = new RepositoryChecks(paths, catalog);
    checks.ReadPackage();
    foreach (string problem in catalog.Problems) checks._findings.Add(Finding.Error(paths.Show(paths.CatalogFile(catalog.Theme)), problem));
    foreach (CatalogModel model in catalog.Models) checks.CheckModel(model);
    foreach ((AssetLocation material, IReadOnlyList<string> keys) in catalog.SharedMaterials) checks.CheckMaterial(material, keys);
    checks.CheckLeftovers();
    checks.CheckNames();
    checks.CheckRootAssets();
    return new CheckReport(checks._findings, checks._models);
  }

  /// <summary>
  /// Checks some models and the shared materials they use.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="catalog">Catalog.</param>
  /// <param name="models">Models.</param>
  /// <returns>Report.</returns>
  public static CheckReport CheckModels(RepoPaths paths, AssetCatalog catalog, IReadOnlyList<CatalogModel> models)
  {
    ArgumentNullException.ThrowIfNull(paths);
    ArgumentNullException.ThrowIfNull(catalog);
    ArgumentNullException.ThrowIfNull(models);
    var checks = new RepositoryChecks(paths, catalog);
    checks.ReadPackage();
    foreach (CatalogModel model in models) checks.CheckModel(model);
    HashSet<string> used = [.. models.SelectMany(model => model.Assets).SelectMany(asset => asset.Slots).Select(slot => slot.Shared).OfType<string>()];
    foreach ((AssetLocation material, IReadOnlyList<string> keys) in catalog.SharedMaterials)
      if (used.Contains(material.Id)) checks.CheckMaterial(material, keys);
    return new CheckReport(checks._findings, checks._models);
  }

  /// <summary>
  /// Finds the slots of a model whose shared material has a texture, for any of the assets that use it.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="model">Model.</param>
  /// <returns>Names of slots. Materials that are missing or can't be read are reported elsewhere.</returns>
  public static IReadOnlySet<string> TexturedSlots(RepoPaths paths, CatalogModel model)
  {
    ArgumentNullException.ThrowIfNull(paths);
    ArgumentNullException.ThrowIfNull(model);
    var textured = new HashSet<string>(StringComparer.Ordinal);
    foreach (BriefSlot slot in model.Assets.SelectMany(asset => asset.Slots))
    {
      if (!AssetLocation.IsId(slot.Shared)) continue;
      string file = paths.AssetFile(new AssetLocation(model.Location.Theme, EnAssetGroup.Materials, slot.Shared!));
      if (Try(() => AssetReader.ReadMaterial(file), out _) is { IsTextured: true }) textured.Add(slot.Name);
    }
    return textured;
  }

  #region Models and materials

  /// <summary>
  /// Checks a model that the catalog names.
  /// </summary>
  /// <param name="model">Model.</param>
  private void CheckModel(CatalogModel model)
  {
    foreach (string problem in model.Problems) Error(_paths.CatalogFile(_catalog.Theme), problem);
    string file = _paths.GlbFile(model.Location);
    if (!File.Exists(file))
    {
      Warning(file, $"There is no model yet, but {string.Join(", ", model.Assets.Select(asset => asset.Key))} name(s) it.");
      return;
    }
    if (Try(() => GlbReader.Read(file), out string? problemOfFile) is { } content)
    {
      _findings.AddRange(ModelFileChecks.Check(_paths.Show(file), content, model.Main, TexturedSlots(_paths, model)));
      _models.Add($"{model.Location.Id}: {content.Surfaces.Sum(surface => surface.TriangleCount)} triangles, slots {string.Join(", ", model.Main.Slots.Select(slot => slot.Name))}");
    }
    else Error(file, problemOfFile!);

    string assetFile = _paths.AssetFile(model.Location);
    if (!File.Exists(assetFile))
    {
      Error(assetFile, "The model has no Stride asset. The command \"assets\" creates it.");
      return;
    }
    if (Try(() => AssetReader.ReadModel(assetFile), out string? problemOfAsset) is not { } asset)
    {
      Error(assetFile, problemOfAsset!);
      return;
    }
    CheckSource(assetFile, asset.Source, file);
    string[] slots = [.. model.Main.Slots.Select(slot => slot.Name)];
    if (!asset.Slots.SequenceEqual(slots, StringComparer.Ordinal))
      Error(assetFile, $"Its slots are {string.Join(", ", asset.Slots)}, those of the catalog {string.Join(", ", slots)}. The command \"assets\" corrects it.");
    if (!asset.KeepsSize) Warning(assetFile, "It scales or moves the model, so its size isn't that of the exported file.");
    CheckIsRoot(assetFile, asset.Id, model.Location);
  }

  /// <summary>
  /// Checks a shared material that the catalog names.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <param name="keys">Materials of the catalog that name it.</param>
  private void CheckMaterial(AssetLocation material, IReadOnlyList<string> keys)
  {
    string file = _paths.AssetFile(material), image = _paths.ColorImage(material), texture = _paths.ColorTextureFile(material);
    if (!File.Exists(file))
      Error(file, $"The material is missing, but {string.Join(", ", keys)} name(s) it. The command \"material {material.Id}\" creates it.");
    else if (Try(() => AssetReader.ReadMaterial(file), out string? problem) is not { } asset) Error(file, problem!);
    else
    {
      if (!asset.IsTintable) Error(file, "It can't be tinted. Its diffuse color has to be a plain color, or a texture times a plain color.");
      CheckIsRoot(file, asset.Id, material);
    }

    if (File.Exists(image) && !File.Exists(texture)) Error(texture, "The image has no Stride asset. The command \"assets\" creates it.");
    if (!File.Exists(texture)) return;
    if (Try(() => AssetReader.ReadTexture(texture), out string? problemOfTexture) is { } color) CheckSource(texture, color.Source, image);
    else Error(texture, problemOfTexture!);
  }

  /// <summary>
  /// Checks that an asset is made from the right file.
  /// </summary>
  /// <param name="assetFile">File of the asset.</param>
  /// <param name="source">Source of the asset.</param>
  /// <param name="expected">Source it should have.</param>
  private void CheckSource(string assetFile, string? source, string expected)
  {
    if (source == null) Error(assetFile, $"It has no source, but should have {_paths.Show(expected)}.");
    else if (!string.Equals(source, expected, StringComparison.OrdinalIgnoreCase))
      Error(assetFile, $"Its source is {_paths.Show(source)}, but should be {_paths.Show(expected)}.");
    else if (!File.Exists(source)) Error(assetFile, $"Its source {_paths.Show(source)} is missing.");
  }

  /// <summary>
  /// Checks that an asset is always compiled.
  /// </summary>
  /// <param name="file">File of the asset.</param>
  /// <param name="id">Id of the asset.</param>
  /// <param name="location">Model or material.</param>
  private void CheckIsRoot(string file, string id, AssetLocation location)
  {
    if (!_roots.Contains(new RootAssetInfo(id, location.Url)))
      Error(file, "It is not in RootAssets of the .sdpkg, so Stride wouldn't compile it. The command \"assets\" adds it.");
  }

  #endregion

  #region Whole folders

  /// <summary>
  /// Finds files that nothing uses.
  /// </summary>
  private void CheckLeftovers()
  {
    HashSet<string> models = [.. _catalog.Models.Select(model => model.Location.Id)];
    HashSet<string> materials = [.. _catalog.SharedMaterials.Select(material => material.Location.Id)];
    var misplaced = new List<string>();
    foreach (AssetLocation model in RepoPaths.Locate(_paths.ResourcesRoot, _catalog.Theme, EnAssetGroup.Models, ".glb", misplaced))
      if (!models.Contains(model.Id)) Warning(_paths.GlbFile(model), "No asset of the catalog names this model.");
    foreach (AssetLocation model in RepoPaths.Locate(_paths.AssetsRoot, _catalog.Theme, EnAssetGroup.Models, ".sdm3d", misplaced))
      if (!File.Exists(_paths.GlbFile(model))) Error(_paths.AssetFile(model), $"Its source {_paths.Show(_paths.GlbFile(model))} is missing.");
    foreach (AssetLocation material in RepoPaths.Locate(_paths.AssetsRoot, _catalog.Theme, EnAssetGroup.Materials, ".sdmat", misplaced))
      if (!materials.Contains(material.Id)) Warning(_paths.AssetFile(material), "No material of the catalog names this one.");
    foreach (string file in misplaced)
      Warning(file, "It isn't named after its folder, so nothing uses it.");
  }

  /// <summary>
  /// Finds assets with the same name in one folder: Stride gives one of them another URL, without a word.
  /// </summary>
  private void CheckNames()
  {
    string folder = Path.Combine(_paths.AssetsRoot, _catalog.Theme);
    if (!Directory.Exists(folder)) return;
    foreach (IGrouping<string, string> same in Directory.EnumerateFiles(folder, "*.sd*", SearchOption.AllDirectories)
      .Order(StringComparer.Ordinal)
      .GroupBy(file => Path.ChangeExtension(file, null), StringComparer.OrdinalIgnoreCase))
      if (same.Count() > 1) Error(same.First(), $"Several assets have the same name: {string.Join(", ", same.Select(Path.GetFileName))}.");
  }

  /// <summary>
  /// Reads the package file.
  /// </summary>
  private void ReadPackage()
  {
    if (Try(() => AssetReader.ReadRootAssets(_paths.PackageFile), out string? problem) is { } roots) _roots = roots;
    else Error(_paths.PackageFile, problem!);
  }

  /// <summary>
  /// Finds assets of this catalog that should be compiled but don't exist.
  /// </summary>
  private void CheckRootAssets()
  {
    foreach (EnAssetGroup group in Enum.GetValues<EnAssetGroup>())
    {
      string prefix = AssetLocation.UrlPrefix(_catalog.Theme, group);
      string folder = Path.Combine(_paths.AssetsRoot, _catalog.Theme, group.ToString());
      foreach (RootAssetInfo root in _roots.Where(root => root.Url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
      {
        string file = Path.Combine(folder, root.Url[prefix.Length..].Replace(AssetLocation.Separator, Path.DirectorySeparatorChar));
        if (!Directory.Exists(Path.GetDirectoryName(file)) || Directory.GetFiles(Path.GetDirectoryName(file)!, Path.GetFileName(file) + ".sd*").Length == 0)
          Error(_paths.PackageFile, $"RootAssets has {root.Url}, which doesn't exist.");
      }
    }
  }

  #endregion

  /// <summary>
  /// Notes an error.
  /// </summary>
  /// <param name="file">File.</param>
  /// <param name="message">What is wrong.</param>
  private void Error(string file, string message) => _findings.Add(Finding.Error(_paths.Show(file), message));

  /// <summary>
  /// Notes a warning.
  /// </summary>
  /// <param name="file">File.</param>
  /// <param name="message">What is odd.</param>
  private void Warning(string file, string message) => _findings.Add(Finding.Warning(_paths.Show(file), message));

  /// <summary>
  /// Reads a file that may be missing or wrong.
  /// </summary>
  /// <typeparam name="T">What is read.</typeparam>
  /// <param name="read">Reads it.</param>
  /// <param name="problem">Why it failed; null when it didn't.</param>
  /// <returns>Content; null when it failed.</returns>
  private static T? Try<T>(Func<T> read, out string? problem) where T : class
  {
    problem = null;
    try
    {
      return read();
    }
    catch (Exception exception) when (exception is AssetGenException or IOException or UnauthorizedAccessException)
    {
      problem = exception.Message;
      return null;
    }
  }
}
