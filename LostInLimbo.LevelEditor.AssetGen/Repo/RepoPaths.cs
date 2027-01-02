using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelGen.Api.Theme;

namespace LostInLimbo.LevelEditor.AssetGen.Repo;

/// <summary>
/// Where everything is in the repository. Art, resources and assets mirror each other: what is in <c>Art/&lt;path&gt;/</c> is
/// exported to <c>Resources/Game/&lt;path&gt;/</c> and has its Stride assets in <c>Assets/Game/&lt;path&gt;/</c>.
/// </summary>
public sealed class RepoPaths
{
  /// <summary>File that marks the root of the repository.</summary>
  public const string SolutionFile = "LostInLimbo.LevelEditor.slnx";

  /// <summary>Name of the Game project and its folder.</summary>
  private const string GameProject = "LostInLimbo.LevelEditor.Game";

  /// <summary>Folder of a theme catalog in the folder of its theme.</summary>
  private const string CatalogFolder = "Catalog";

  /// <summary>Folder with the images of wear, next to the folders of the themes: all of them share it.</summary>
  private const string WearFolder = "Wear";

  /// <summary>Folder of a theme with the patterns of walls and floors.</summary>
  private const string PatternFolder = "Geometry";

  /// <summary>End of the name of a wear set's mask.</summary>
  private const string MaskEnding = "_mask";

  /// <summary>End of the name of a pattern's normal map.</summary>
  private const string PatternNormalEnding = "_N";

  /// <summary>Ends of the names of a pattern's roughness, ambient occlusion, specular and metalness images.</summary>
  private static readonly string[] PatternValueEndings = ["_R", "_AO", "_S", "_M"];

  /// <summary>File that every catalog has. Others beside it may have materials and assets too (<see cref="CatalogFiles"/>).</summary>
  public const string AssetsFile = AssetsParts.MainFile;

  /// <summary>End of the name of a color texture, without extension.</summary>
  public const string ColorEnding = "_color";

  /// <summary>End of the name of a normal map, without extension.</summary>
  public const string NormalEnding = "_normal";

  /// <summary>End of the name of a specular map, without extension.</summary>
  public const string SpecularEnding = "_specular";

  /// <summary>End of the name of a metalness map, without extension.</summary>
  public const string MetalEnding = "_metal";

  /// <summary>End of the name of a roughness map, without extension.</summary>
  public const string RoughnessEnding = "_roughness";

  /// <summary>End of the name of an ambient occlusion map, without extension.</summary>
  public const string OcclusionEnding = "_ao";

  /// <summary>End of the name of an image of what glows, without extension.</summary>
  public const string EmissiveEnding = "_emissive";

  /// <summary>End of the name of a picture of a lamp's light, without extension. The editor has the same in <c>ModelUrls</c>.</summary>
  public const string LightEnding = "_light";

  /// <summary>Ends of the names of all images a material can have, without extension.</summary>
  public static IReadOnlyList<string> ImageEndings { get; } = [ColorEnding, NormalEnding, SpecularEnding, MetalEnding, RoughnessEnding, OcclusionEnding, EmissiveEnding];

  /// <summary>Extension of images.</summary>
  public const string ImageExtension = ".png";

  /// <summary>Extension of Stride's materials.</summary>
  public const string MaterialExtension = ".sdmat";

  /// <summary>Extension of Stride's textures.</summary>
  public const string TextureExtension = ".sdtex";

  /// <summary>
  /// Uses a folder as the root.
  /// </summary>
  /// <param name="root">Root of the repository.</param>
  /// <exception cref="AssetGenException">The folder isn't the root of the repository.</exception>
  public RepoPaths(string root)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(root);
    Root = Path.GetFullPath(root);
    if (!File.Exists(Path.Combine(Root, SolutionFile)))
      throw new AssetGenException($"\"{Root}\" is not the root of the repository: {SolutionFile} is missing.");
    Project = Path.Combine(Root, GameProject);
    Assets = Path.Combine(Project, "Assets");
    ArtRoot = Path.Combine(Root, "Art");
    ResourcesRoot = Path.Combine(Project, "Resources", "Game");
    AssetsRoot = Path.Combine(Assets, "Game");
    PackageFile = Path.Combine(Project, GameProject + ".sdpkg");
    ScriptsFolder = Path.Combine(Root, "LostInLimbo.LevelEditor.AssetGen", "Blender");
  }

  /// <summary>Root of the repository.</summary>
  public string Root { get; }

  /// <summary>Folder of the Game project.</summary>
  public string Project { get; }

  /// <summary>Folder that asset URLs start from.</summary>
  public string Assets { get; }

  /// <summary>Folder of the Blender files; not in Git, so it may be missing.</summary>
  public string ArtRoot { get; }

  /// <summary>Folder of the exported files.</summary>
  public string ResourcesRoot { get; }

  /// <summary>Folder of their Stride assets.</summary>
  public string AssetsRoot { get; }

  /// <summary>Stride package file of the Game project.</summary>
  public string PackageFile { get; }

  /// <summary>Folder of the Blender scripts. They run from there, so a changed script needs no build.</summary>
  public string ScriptsFolder { get; }

  /// <summary>
  /// Finds the repository.
  /// </summary>
  /// <param name="start">Folder in the repository.</param>
  /// <returns>Paths.</returns>
  /// <exception cref="AssetGenException">The folder isn't in the repository.</exception>
  public static RepoPaths Find(string start)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(start);
    for (DirectoryInfo? folder = new(start); folder != null; folder = folder.Parent)
      if (File.Exists(Path.Combine(folder.FullName, SolutionFile))) return new RepoPaths(folder.FullName);
    throw new AssetGenException($"\"{start}\" is not in the repository: no folder above it has {SolutionFile}. Say where it is with --root.");
  }

  /// <summary>
  /// Finds the folders with a theme catalog.
  /// </summary>
  /// <returns>Names, sorted.</returns>
  public IReadOnlyList<string> Themes() =>
    !Directory.Exists(ResourcesRoot) ? [] : Directory.EnumerateDirectories(ResourcesRoot)
      .Select(folder => Path.GetFileName(folder))
      .Where(theme => File.Exists(CatalogFile(theme)))
      .Order(StringComparer.Ordinal)
      .ToArray();

  /// <summary>A file with materials and assets of a theme.</summary>
  /// <param name="theme">Folder of the theme.</param>
  /// <param name="file">Name of the file.</param>
  /// <returns>Path.</returns>
  public string CatalogFile(string theme, string file = AssetsFile) => Path.Combine(ResourcesRoot, theme, CatalogFolder, file);

  /// <summary>
  /// Finds all files with materials and assets of a theme.
  /// </summary>
  /// <param name="theme">Folder of the theme, which has a catalog.</param>
  /// <returns>Names, sorted.</returns>
  public IReadOnlyList<string> CatalogFiles(string theme) =>
    Directory.EnumerateFiles(Path.Combine(ResourcesRoot, theme, CatalogFolder))
      .Select(path => Path.GetFileName(path))
      .Where(AssetsParts.IsPart)
      .Order(StringComparer.OrdinalIgnoreCase)
      .ToArray();

  /// <summary>
  /// The images of a way to wear out: mask, color and normal map. Each set needs all of them.
  /// </summary>
  /// <param name="wear">Key of the wear set.</param>
  /// <returns>Paths, and whether there is such a file. The editor needs folder and file in the upper and lower case of the key.</returns>
  public IReadOnlyList<(string File, bool Exists)> WearImages(string wear)
  {
    string root = Path.Combine(ResourcesRoot, WearFolder), folder = Path.Combine(root, wear);
    bool hasFolder = Directory.Exists(root) && Directory.EnumerateDirectories(root).Any(entry => Path.GetFileName(entry) == wear);
    HashSet<string> names = hasFolder ? [.. Directory.EnumerateFiles(folder).Select(file => Path.GetFileName(file))] : [];
    return [.. new[] { MaskEnding, ColorEnding, NormalEnding }.Select(ending => wear + ending + ImageExtension)
      .Select(name => (Path.Combine(folder, name), names.Contains(name)))];
  }

  /// <summary>
  /// Finds the images that the editor draws on surfaces itself: patterns (<c>&lt;theme&gt;/Geometry/</c>) and wear sets (<c>Wear/&lt;set&gt;/</c>).
  /// </summary>
  /// <returns>Images, sorted by path.</returns>
  public IReadOnlyList<SurfaceImage> SurfaceImages() =>
    [.. FindSurfaceFiles(ResourcesRoot, ImageExtension).Select(file =>
    {
      string relative = Path.ChangeExtension(Path.GetRelativePath(ResourcesRoot, file), null);
      string url = AssetLocation.RootUrl + relative.Replace('\\', AssetLocation.Separator);
      return new SurfaceImage(new ImagePlace(file, url, Path.Combine(AssetsRoot, relative + TextureExtension)), KindOf(url));
    })];

  /// <summary>
  /// Finds the texture assets in the folders of <see cref="SurfaceImages"/>, whether there is an image for them or not.
  /// </summary>
  /// <returns>Paths, sorted.</returns>
  public IReadOnlyList<string> SurfaceTextures() => FindSurfaceFiles(AssetsRoot, TextureExtension);

  /// <summary>
  /// Whether an asset lies in one of the folders of <see cref="SurfaceImages"/>.
  /// </summary>
  /// <param name="url">URL of the asset.</param>
  /// <returns>True when it does.</returns>
  public static bool IsSurfaceUrl(string url)
  {
    ArgumentNullException.ThrowIfNull(url);
    return url.StartsWith(AssetLocation.RootUrl, StringComparison.Ordinal)
      && url[AssetLocation.RootUrl.Length..].Split(AssetLocation.Separator) is { Length: > 2 } parts && (parts[0] == WearFolder || parts[1] == PatternFolder);
  }

  /// <summary>Finds files in the folders of patterns and wear sets.</summary>
  /// <param name="root"><see cref="ResourcesRoot"/> or <see cref="AssetsRoot"/>.</param>
  /// <param name="extension">Extension, with dot.</param>
  /// <returns>Paths, sorted.</returns>
  private static IReadOnlyList<string> FindSurfaceFiles(string root, string extension)
  {
    if (!Directory.Exists(root)) return [];
    IEnumerable<string> folders = Directory.EnumerateDirectories(root).Select(theme => Path.Combine(theme, PatternFolder)).Append(Path.Combine(root, WearFolder));
    return [.. folders.Where(Directory.Exists).SelectMany(folder => Directory.EnumerateFiles(folder, "*" + extension, SearchOption.AllDirectories)).Order(StringComparer.Ordinal)];
  }

  /// <summary>Tells by its name what an image of surfaces is for.</summary>
  /// <param name="url">URL of its texture.</param>
  /// <returns>Kind; an image without a known ending is a color image.</returns>
  private static EnSurfaceImage KindOf(string url)
  {
    if (url.StartsWith(AssetLocation.RootUrl + WearFolder + AssetLocation.Separator, StringComparison.Ordinal))
      return url.EndsWith(MaskEnding, StringComparison.Ordinal) ? EnSurfaceImage.Mask
        : url.EndsWith(NormalEnding, StringComparison.Ordinal) ? EnSurfaceImage.Normal : EnSurfaceImage.Color;
    if (url.EndsWith(PatternNormalEnding, StringComparison.Ordinal)) return EnSurfaceImage.Normal;
    return PatternValueEndings.Any(ending => url.EndsWith(ending, StringComparison.Ordinal)) ? EnSurfaceImage.Values : EnSurfaceImage.Color;
  }

  /// <summary>The Blender file of a model.</summary>
  /// <param name="location">Model.</param>
  /// <returns>Path.</returns>
  public string BlendFile(AssetLocation location) => Path.Combine(FolderIn(ArtRoot, location), location.Name + ".blend");

  /// <summary>The picture of an exported model; next to the Blender file, because it isn't for Git either.</summary>
  /// <param name="location">Model.</param>
  /// <returns>Path.</returns>
  public string LookPicture(AssetLocation location) => Path.Combine(FolderIn(ArtRoot, location), location.Name + "_look.png");

  /// <summary>The exported model.</summary>
  /// <param name="location">Model.</param>
  /// <returns>Path.</returns>
  public string GlbFile(AssetLocation location) => Path.Combine(ResourceFolder(location), location.Name + ".glb");

  /// <summary>Folder of the exported files of a model or material.</summary>
  /// <param name="location">Model or material.</param>
  /// <returns>Path.</returns>
  public string ResourceFolder(AssetLocation location) => FolderIn(ResourcesRoot, location);

  /// <summary>Folder of the Stride assets of a model or material.</summary>
  /// <param name="location">Model or material.</param>
  /// <returns>Path.</returns>
  public string AssetFolder(AssetLocation location) => FolderIn(AssetsRoot, location);

  /// <summary>
  /// The Stride asset of a model or material.
  /// </summary>
  /// <param name="location">Model or material.</param>
  /// <returns>Path.</returns>
  public string AssetFile(AssetLocation location) =>
    Path.Combine(AssetFolder(location), location.Name + (location.Group == EnAssetGroup.Models ? ".sdm3d" : MaterialExtension));

  /// <summary>
  /// Files of a picture of a lamp's light. They are in the model's folder: <c>lamp_light.png</c>, and <c>lamp_light_1.png</c> for its first variant.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="look">Number of the look; 0 for the asset itself.</param>
  /// <returns>Files, which may not exist.</returns>
  public ImagePlace LightPicture(AssetLocation model, int look)
  {
    ArgumentNullException.ThrowIfNull(model);
    ArgumentOutOfRangeException.ThrowIfNegative(look);
    return Image(model, model.Name + LightEnding + (look == 0 ? string.Empty : $"_{look}"));
  }

  /// <summary>
  /// Finds the pictures of a lamp's light that exist, needed or not.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <returns>Paths of the images, sorted.</returns>
  public IReadOnlyList<string> LightPictures(AssetLocation model)
  {
    ArgumentNullException.ThrowIfNull(model);
    string folder = ResourceFolder(model), start = model.Name + LightEnding;
    if (!Directory.Exists(folder)) return [];
    return [.. Directory.EnumerateFiles(folder, start + "*" + ImageExtension)
      .Where(file => Path.GetFileNameWithoutExtension(file)[start.Length..] is var end && (end.Length == 0 || end[0] == '_' && end.Length > 1 && end.Skip(1).All(char.IsAsciiDigit)))
      .Order(StringComparer.Ordinal)];
  }

  /// <summary>
  /// Files of a shared material.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <returns>Files.</returns>
  public MaterialPlace SharedMaterial(AssetLocation material)
  {
    ArgumentNullException.ThrowIfNull(material);
    return Place(material, material.Name, isShared: true);
  }

  /// <summary>
  /// Files of a material that only one model uses. They are in the model's folder and named after model and slot:
  /// <c>tv_crt_screen.sdmat</c> with <c>tv_crt_screen_color.png</c>.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="slot">Slot that gets the material.</param>
  /// <returns>Files; null when the slot's name can't be part of a file name.</returns>
  public MaterialPlace? OwnMaterial(AssetLocation model, string slot)
  {
    ArgumentNullException.ThrowIfNull(model);
    return AssetLocation.IsId(slot) && !slot.Contains(AssetLocation.Separator) ? Place(model, $"{model.Name}_{slot}", isShared: false) : null;
  }

  /// <summary>
  /// Files of the material that a slot gets: the shared one if the catalog names one, otherwise the model's own.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="slot">Slot that gets the material.</param>
  /// <param name="shared">Id of the shared material; null when the catalog names none.</param>
  /// <returns>Files, which may not exist; null when there can't be any.</returns>
  public MaterialPlace? MaterialOf(AssetLocation model, string slot, string? shared)
  {
    ArgumentNullException.ThrowIfNull(model);
    if (shared == null) return OwnMaterial(model, slot);
    return AssetLocation.IsId(shared) ? SharedMaterial(new AssetLocation(model.Theme, EnAssetGroup.Materials, shared)) : null;
  }

  /// <summary>
  /// Finds the models or materials that have a file of their own name.
  /// </summary>
  /// <param name="root">Folder to look in: <see cref="ArtRoot"/>, <see cref="ResourcesRoot"/> or <see cref="AssetsRoot"/>.</param>
  /// <param name="theme">Folder of the theme.</param>
  /// <param name="group">Models or materials.</param>
  /// <param name="extension">Extension of the files, with dot.</param>
  /// <param name="misplaced">Gets the files that aren't named after their folder, or whose folder isn't an id.</param>
  /// <returns>Models or materials, sorted by id.</returns>
  public static IReadOnlyList<AssetLocation> Locate(string root, string theme, EnAssetGroup group, string extension, ICollection<string>? misplaced = null)
  {
    string folder = Path.Combine(root, theme, group.ToString());
    if (!Directory.Exists(folder)) return [];

    var found = new List<AssetLocation>();
    foreach (string file in Directory.EnumerateFiles(folder, "*" + extension, SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
      string id = Path.GetRelativePath(folder, Path.GetDirectoryName(file)!).Replace('\\', AssetLocation.Separator);
      if (AssetLocation.IsId(id) && new AssetLocation(theme, group, id) is { } location && location.Name + extension == Path.GetFileName(file))
        found.Add(location);
      else misplaced?.Add(file);
    }
    return found;
  }

  /// <summary>
  /// Path as shown to the user.
  /// </summary>
  /// <param name="path">Path.</param>
  /// <returns>Path relative to the root with "/".</returns>
  public string Show(string path) => Path.GetRelativePath(Root, path).Replace('\\', AssetLocation.Separator);

  /// <summary>Files of a material in the folder of a model or material.</summary>
  /// <param name="folder">Model or material.</param>
  /// <param name="name">Name of the material.</param>
  /// <param name="isShared">Whether it is shared.</param>
  /// <returns>Files.</returns>
  private MaterialPlace Place(AssetLocation folder, string name, bool isShared) => new(
    name, folder.UrlOf(name), Path.Combine(AssetFolder(folder), name + MaterialExtension),
    Image(folder, name + ColorEnding), Image(folder, name + NormalEnding), Image(folder, name + SpecularEnding), Image(folder, name + MetalEnding),
    Image(folder, name + RoughnessEnding), Image(folder, name + OcclusionEnding), Image(folder, name + EmissiveEnding), isShared);

  /// <summary>Files of an image in the folder of a model or material.</summary>
  /// <param name="folder">Model or material.</param>
  /// <param name="image">Name of the image, without extension.</param>
  /// <returns>Files.</returns>
  private ImagePlace Image(AssetLocation folder, string image) =>
    new(Path.Combine(ResourceFolder(folder), image + ImageExtension), folder.UrlOf(image), Path.Combine(AssetFolder(folder), image + TextureExtension));

  /// <summary>Folder of a model or material below one of the mirrored folders.</summary>
  /// <param name="root">Mirrored folder.</param>
  /// <param name="location">Model or material.</param>
  /// <returns>Path.</returns>
  private static string FolderIn(string root, AssetLocation location) =>
    Path.Combine([root, .. location.RelativeFolder.Split(AssetLocation.Separator)]);
}
