using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Blender;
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
    foreach (CatalogProblem problem in catalog.Problems) checks._findings.Add(Finding.Error(paths.Show(paths.CatalogFile(catalog.Theme, problem.File)), problem.Message));
    foreach ((string wear, int size) in catalog.WearSets) checks.CheckWear(wear, size);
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
  /// Finds the slots of a model whose material has images, for any of the assets that use it.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="model">Model.</param>
  /// <returns>Names of slots. Materials that are missing or can't be read are reported elsewhere.</returns>
  public static MappedSlots FindMappedSlots(RepoPaths paths, CatalogModel model)
  {
    ArgumentNullException.ThrowIfNull(paths);
    ArgumentNullException.ThrowIfNull(model);
    var textured = new HashSet<string>(StringComparer.Ordinal);
    var normalMapped = new HashSet<string>(StringComparer.Ordinal);
    var images = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
    foreach (BriefSlot slot in model.Assets.SelectMany(asset => asset.Slots))
    {
      if (paths.MaterialOf(model.Location, slot.Name, slot.Shared) is not { } place) continue;
      // Materials are made from their images after the export, so at first there are only the images.
      MaterialAssetInfo? material = Try(() => AssetReader.ReadMaterial(place.AssetFile), out _);
      if (material is { HasNormalMap: true } || File.Exists(place.Normal.File)) normalMapped.Add(slot.Name);
      if (material is { IsTextured: true } || place.Images.Any(image => File.Exists(image.File))) textured.Add(slot.Name);

      if (!images.TryGetValue(slot.Name, out SortedSet<string>? files)) images[slot.Name] = files = new SortedSet<string>(StringComparer.Ordinal);
      files.Add(place.Color.File);
      // Without a shared material, a look has only a color.
      foreach (string shared in slot.Replacements.Select(other => other.Shared).OfType<string>())
        if (paths.MaterialOf(model.Location, slot.Name, shared) is { } other) files.Add(other.Color.File);
    }
    return new MappedSlots(textured, normalMapped)
    {
      ColorImages = images.ToDictionary(
        entry => entry.Key, entry => (IReadOnlyList<ColorImage>)[.. entry.Value.Select(file => Try(() => ColorImage.Read(file), out _)).OfType<ColorImage>()]),
    };
  }

  #region Models and materials

  /// <summary>
  /// Checks the images of a way to wear out: all are there and as large as the catalog says.
  /// </summary>
  /// <param name="wear">Key of the wear set.</param>
  /// <param name="size">Pixels along each side.</param>
  private void CheckWear(string wear, int size)
  {
    foreach ((string file, bool exists) in _paths.WearImages(wear))
    {
      if (!exists) Error(_paths.CatalogFile(_catalog.Theme, _catalog.FileOfWearSet(wear)), $"wearSets/{wear}: there is no image {_paths.Show(file)}, written exactly like this.");
      else if (ColorImage.Read(file) is not { } image) Error(file, "This is no PNG image.");
      else if (image.Width != size || image.Height != size)
        Error(file, $"The image has {image.Width} x {image.Height} pixels, but \"textureSize\" of wearSets/{wear} says {size} x {size}.");
    }
  }

  /// <summary>
  /// Checks a model that the catalog names.
  /// </summary>
  /// <param name="model">Model.</param>
  private void CheckModel(CatalogModel model)
  {
    string catalogFile = _paths.CatalogFile(_catalog.Theme, _catalog.FileOfAsset(model.Main.Key));
    foreach (string problem in model.Problems) Error(catalogFile, problem);
    if (_catalog.HasTriangleBudgets && model.Main.TriangleLimit == null)
      Warning(catalogFile, $"The model \"{model.Location.Id}\" has no triangle budget. {string.Join(", ", model.Assets.Select(asset => asset.Key))} need(s) a tag from \"triangleBudget\", or \"triangles\" in \"meta\".");
    string file = _paths.GlbFile(model.Location);
    if (!File.Exists(file))
    {
      Warning(file, $"There is no model yet, but {string.Join(", ", model.Assets.Select(asset => asset.Key))} name(s) it.");
      return;
    }
    if (Try(() => GlbReader.Read(file), out string? problemOfFile) is { } content)
    {
      MappedSlots mapped = FindMappedSlots(_paths, model);
      _findings.AddRange(ModelFileChecks.Check(_paths.Show(file), content, model.Main, mapped));
      _models.Add($"{model.Location.Id}: {content.Surfaces.Sum(surface => surface.TriangleCount)} triangles, slots {string.Join(", ", model.Main.Slots.Select(slot => slot.Name))}");
      _models.AddRange(TextureChecks.Describe(content, model.Main, mapped));
      _models.AddRange(model.Main.Slots.Select(slot => DescribeMissingImages(model.Location, slot)).OfType<string>());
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
    CheckIsRoot(assetFile, asset.Id, model.Location.Url);
    CheckMaterialsOf(model, asset);
    CheckLightPictures(model);
  }

  /// <summary>
  /// Checks the pictures of a lamp's light: they have to be there, made from the model, materials and images as they are now, and readable
  /// for the editor.
  /// </summary>
  /// <param name="model">Model with an exported file.</param>
  private void CheckLightPictures(CatalogModel model)
  {
    string command = $"The command \"light {model.Location.Id}\" makes it";
    var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (LightPicture picture in model.LightPictures)
    {
      ImagePlace place = _paths.LightPicture(model.Location, picture.Look);
      needed.Add(place.File);
      if (!File.Exists(place.File))
      {
        Error(place.File, $"The shade of the lamp lets light through, but there is no picture of that. {command}.");
        continue;
      }
      if (Try(() => new LightPictureJob(_paths, model.Location, picture), out string? problemOfJob) is not { } job) Error(place.File, problemOfJob!);
      else if (LightPictureFile.Read(place.File) is not { Size: { Width: LightPictureJob.Width, Height: LightPictureJob.Height } } file || file.Stamp != job.Stamp)
        Error(place.File, $"The model, its materials or their images have changed since the picture was made. {command} again.");

      if (!File.Exists(place.TextureFile)) Error(place.TextureFile, "The image has no Stride asset. The command \"assets\" creates it.");
      else if (Try(() => AssetReader.ReadLightPicture(place.TextureFile), out string? problem) is not { } texture) Error(place.TextureFile, problem!);
      else
      {
        CheckSource(place.TextureFile, texture.Source, place.File);
        if (texture.Problem != null) Error(place.TextureFile, texture.Problem);
        CheckIsRoot(place.TextureFile, texture.Id, place.Url);
      }
    }
    foreach (string file in _paths.LightPictures(model.Location))
      if (!needed.Contains(file)) Warning(file, "No look of the lamp needs this picture of its light.");
  }

  /// <summary>
  /// Tells which images the material of a slot lacks. That is no finding: whether it needs them is said by its description in the
  /// catalog, which only a reader understands.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="slot">Slot.</param>
  /// <returns>Line; null when nothing is missing, or the place in the level decides about the material.</returns>
  private string? DescribeMissingImages(AssetLocation model, BriefSlot slot)
  {
    if (slot.Material == null || _paths.MaterialOf(model, slot.Name, slot.Shared) is not { } place) return null;
    var missing = new List<string>();
    if (!File.Exists(place.Color.File)) missing.Add("color");
    if (!File.Exists(place.Normal.File)) missing.Add("normal");
    if (!File.Exists(place.Specular.File) && !File.Exists(place.Metal.File) && slot.Numbers.Metal == null) missing.Add("specular or metal");
    if (!File.Exists(place.Roughness.File)) missing.Add("roughness");
    if (!File.Exists(place.Occlusion.File)) missing.Add("ao");
    return missing.Count == 0 ? null : $"  {slot.Name}: no image for {string.Join(", ", missing)}. Right only if the description of {slot.Material} says so; an even surface needs none for roughness and metalness.";
  }

  /// <summary>
  /// Checks the materials that belong to a model, and that its slots have one.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="asset">Its Stride asset.</param>
  private void CheckMaterialsOf(CatalogModel model, ModelAssetInfo asset)
  {
    var images = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var materials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (BriefSlot slot in model.Main.Slots)
    {
      if (_paths.MaterialOf(model.Location, slot.Name, slot.Shared) is not { } place) continue;
      if (!place.IsShared)
      {
        images.UnionWith(place.Images.Select(image => image.File));
        materials.Add(place.AssetFile);
        if (File.Exists(place.AssetFile))
        {
          if (Try(() => AssetReader.ReadMaterial(place.AssetFile), out string? problem) is { } material)
          {
            CheckHasMaps(place, material);
            CheckNumbers(place.AssetFile, material, slot.Numbers);
          }
          else Error(place.AssetFile, problem!);
        }
        else if (place.Images.Any(image => File.Exists(image.File)))
          Error(place.AssetFile, "The image has no material. The command \"assets\" creates it.");
        CheckTextures(place, slot.Numbers);
      }
      if (File.Exists(place.AssetFile) && asset.EmptySlots.Contains(slot.Name, StringComparer.Ordinal))
        Error(_paths.AssetFile(model.Location), $"Its slot \"{slot.Name}\" is empty, but there is {place.Url} for it. The command \"assets\" corrects it.");
    }

    foreach (string ending in RepoPaths.ImageEndings)
      WarnUnused(_paths.ResourceFolder(model.Location), ending + RepoPaths.ImageExtension, images);
    WarnUnused(_paths.AssetFolder(model.Location), RepoPaths.MaterialExtension, materials);
  }

  /// <summary>
  /// Finds files of materials in the folder of a model that no slot uses.
  /// </summary>
  /// <param name="folder">Folder.</param>
  /// <param name="ending">End of the files' names.</param>
  /// <param name="used">Files that slots use.</param>
  private void WarnUnused(string folder, string ending, HashSet<string> used)
  {
    if (!Directory.Exists(folder)) return;
    foreach (string file in Directory.EnumerateFiles(folder, "*" + ending).Order(StringComparer.Ordinal))
      if (!used.Contains(file)) Warning(file, "No slot of the model uses it. It has to be named after model and slot, and the catalog may not name a shared material for that slot.");
  }

  /// <summary>
  /// Checks a shared material that the catalog names.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <param name="keys">Materials of the catalog that name it.</param>
  private void CheckMaterial(AssetLocation material, IReadOnlyList<string> keys)
  {
    string file = _paths.AssetFile(material);
    if (!File.Exists(file))
      Error(file, $"The material is missing, but {string.Join(", ", keys)} name(s) it. The command \"material {material.Id}\" creates it.");
    else if (Try(() => AssetReader.ReadMaterial(file), out string? problem) is not { } asset) Error(file, problem!);
    else
    {
      if (!asset.IsTintable) Error(file, "It can't be tinted. Its diffuse color has to be a plain color, a texture times a plain color, or a texture over a plain color.");
      if (asset.LacksWear) Error(file, "The editor can't damage it. The command \"assets\" adds what it needs for that.");
      CheckHasMaps(_paths.SharedMaterial(material), asset);
      CheckNumbers(file, asset, _catalog.NumbersOf(material));
      CheckIsRoot(file, asset.Id, material.Url);
    }

    CheckTextures(_paths.SharedMaterial(material), _catalog.NumbersOf(material));
  }

  /// <summary>
  /// Checks that a material glows, is metal, printed, transparent and frosted exactly as the catalog says, and that its images are as large as it says. Otherwise simple shapes would look different from
  /// models, and nobody would notice that a number was changed in only one place.
  /// </summary>
  /// <param name="file">File of the material.</param>
  /// <param name="material">Material.</param>
  /// <param name="numbers">What the catalog says about it.</param>
  private void CheckNumbers(string file, MaterialAssetInfo material, MaterialNumbers numbers)
  {
    if (numbers.Glow != null && material.Glow == null)
      Error(file, $"It doesn't glow in its own color, but the catalog gives it {MaterialNumbers.GlowParameter}. The command \"assets\" corrects it if nothing else is in the place for glow.");
    if (numbers.Glow == null && material.Glow != null) Error(file, $"It glows in its own color, but the catalog gives it no {MaterialNumbers.GlowParameter}.");
    CheckNumber(file, MaterialNumbers.GlowParameter, numbers.Glow, material.Glow);
    CheckNumber(file, MaterialNumbers.MetalParameter, numbers.Metal, material.Metal);
    if (numbers.Metal == null && material.Metal > 0f) Error(file, $"It is metal, but the catalog gives it no {MaterialNumbers.MetalParameter}.");
    // Without an image there is nothing to print; then only a texture is missing, and that is told elsewhere.
    if (material.IsTextured && numbers.IsPrinted != material.IsPrinted)
      Error(file, (numbers.IsPrinted ? "Its color tints its image" : "Its image lies over its color like a print")
        + $", but the catalog {(numbers.IsPrinted ? "says" : "doesn't say")} that it is {MaterialNumbers.PrintedParameter}. Delete it and its color texture, and let the tool create them again.");
    if (material.IsTextured) CheckRepeat(file, numbers.Repeat ?? 1f, material.Repeat);
    if (numbers.IsTransparent && !material.IsTransparent)
      Error(file, $"It is opaque, but the catalog gives it an {MaterialNumbers.OpacityParameter}. Set its transparency in Game Studio, or delete it and let the tool create it again.");
    if (!numbers.IsTransparent && material.IsTransparent)
      Error(file, $"It is transparent, but the catalog gives it no {MaterialNumbers.OpacityParameter}.");
    CheckNumber(file, MaterialNumbers.OpacityParameter, numbers.Opacity, material.Opacity);
    // The rest makes no sense before it is transparent.
    if (!numbers.IsTransparent || !material.IsTransparent) return;
    if (numbers.Frost != null && !material.IsFrosted)
      Error(file, $"It shows sharply what is behind it, but the catalog gives it {MaterialNumbers.FrostParameter}. The command \"assets\" corrects it if the material doesn't glow.");
    if (numbers.Frost == null && material.IsFrosted) Error(file, $"It blurs what is behind it, but the catalog gives it no {MaterialNumbers.FrostParameter}.");
    CheckNumber(file, MaterialNumbers.FrostParameter, numbers.Frost, material.Frost);
  }

  /// <summary>
  /// Checks how large the images of a material are.
  /// </summary>
  /// <param name="file">File of the material.</param>
  /// <param name="wanted">Meters that they should cover along each side.</param>
  /// <param name="actual">Meters that they cover; null when they differ.</param>
  private void CheckRepeat(string file, float wanted, float? actual)
  {
    const float tolerance = 0.001f;
    if (actual is { } meters && MathF.Abs(meters - wanted) <= tolerance) return;
    string covered = actual is { } size ? FormattableString.Invariant($"{size:0.###} m") : "different sizes";
    Error(file, FormattableString.Invariant($"Its images cover {covered}, but by the {MaterialNumbers.RepeatParameter} of the catalog they should cover {wanted:0.###} m. ")
      + "The command \"assets\" corrects those that cover 1 m; for others, change the scale of the textures in Game Studio.");
  }

  /// <summary>
  /// Checks that a material has the number that the catalog says.
  /// </summary>
  /// <param name="file">File of the material.</param>
  /// <param name="name">What the number is.</param>
  /// <param name="wanted">Number of the catalog; null when it has none.</param>
  /// <param name="actual">Number of the material; null when it has none, or something else instead of a number.</param>
  private void CheckNumber(string file, string name, float? wanted, float? actual)
  {
    const float tolerance = 0.001f;
    if (wanted is { } right && actual is { } number && MathF.Abs(right - number) > tolerance)
      Error(file, FormattableString.Invariant($"Its {name} is {number:0.###}, but the catalog says {right:0.###}. Change one of them; Game Studio can change the material."));
  }

  /// <summary>
  /// Checks that a material has the maps that are there for it.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="material">Material.</param>
  private void CheckHasMaps(MaterialPlace place, MaterialAssetInfo material)
  {
    CheckHasMap(place, place.Normal, material.HasNormalMap, "normal map");
    CheckHasMap(place, place.Roughness, material.HasRoughnessMap, "roughness map");
    CheckHasMap(place, place.Occlusion, material.HasOcclusionMap, "ambient occlusion map");
    CheckHasMap(place, place.Emissive, material.HasEmissiveMap, "emissive map");
    if (File.Exists(place.Specular.File) && File.Exists(place.Metal.File))
    {
      Error(place.Specular.File, $"There is {_paths.Show(place.Metal.File)} too, but Stride takes only one of them. Surfaces with metal need the metal map, all others the specular map.");
      return;
    }
    CheckHasMap(place, place.Specular, material.HasSpecularMap, "specular map");
    CheckHasMap(place, place.Metal, material.HasMetalMap, "metal map");
  }

  /// <summary>
  /// Checks that a material has a map if there is an image for it.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="image">Image.</param>
  /// <param name="hasMap">Whether the material has such a map.</param>
  /// <param name="name">What the map is called.</param>
  private void CheckHasMap(MaterialPlace place, ImagePlace image, bool hasMap, string name)
  {
    if (File.Exists(image.File) && !hasMap)
      Error(place.AssetFile, $"It has no {name}, but there is {_paths.Show(image.File)}. The command \"assets\" adds it, unless something else was set in Game Studio.");
  }

  /// <summary>
  /// Checks the textures of a material.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="numbers">What the catalog says about it.</param>
  private void CheckTextures(MaterialPlace place, MaterialNumbers numbers)
  {
    if (CheckTexture(place.Color) is { IsRightForPrint: false } && numbers.IsPrinted)
      Error(place.Color.TextureFile, "It has to be of the type Color, with PremultiplyAlpha off. Otherwise the ink of the print would be too dark where it is half transparent.");
    if (CheckTexture(place.Normal) is { IsRightNormalMap: false })
      Error(place.Normal.TextureFile, "It has to be of the type Normal Map, with InvertY off. Otherwise Stride would show the relief the wrong way round.");
    foreach (ImagePlace image in new[] { place.Specular, place.Metal, place.Roughness, place.Occlusion })
      if (CheckTexture(image) is { HasPlainNumbers: false })
        Error(image.TextureFile, "It has to be of the type Grayscale. As a color, Stride would change its numbers.");
    if (CheckTexture(place.Emissive) is { HasPlainNumbers: true })
      Error(place.Emissive.TextureFile, "It has to be of the type Color. Otherwise it would glow in wrong colors.");
  }

  /// <summary>
  /// Checks the texture of an image, if there is any of them.
  /// </summary>
  /// <param name="image">Image and texture.</param>
  /// <returns>Texture; null when it is missing or can't be read.</returns>
  private TextureAssetInfo? CheckTexture(ImagePlace image)
  {
    if (File.Exists(image.File) && !File.Exists(image.TextureFile)) Error(image.TextureFile, "The image has no Stride asset. The command \"assets\" creates it.");
    if (!File.Exists(image.TextureFile)) return null;
    TextureAssetInfo? texture = Try(() => AssetReader.ReadTexture(image.TextureFile), out string? problem);
    if (texture != null) CheckSource(image.TextureFile, texture.Source, image.File);
    else Error(image.TextureFile, problem!);
    return texture;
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
  /// <param name="url">Its URL.</param>
  private void CheckIsRoot(string file, string id, string url)
  {
    if (!_roots.Contains(new RootAssetInfo(id, url)))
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
  internal static T? Try<T>(Func<T?> read, out string? problem) where T : class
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
