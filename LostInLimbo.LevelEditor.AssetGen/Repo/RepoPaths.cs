using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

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

  /// <summary>File of the materials and assets of a catalog.</summary>
  public const string AssetsFile = "_assets.json";

  /// <summary>End of the name of a color texture, without extension.</summary>
  public const string ColorEnding = "_color";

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

  /// <summary>File of a theme's materials and assets.</summary>
  /// <param name="theme">Folder of the theme.</param>
  /// <returns>Path.</returns>
  public string CatalogFile(string theme) => Path.Combine(ResourcesRoot, theme, CatalogFolder, AssetsFile);

  /// <summary>The Blender file of a model.</summary>
  /// <param name="location">Model.</param>
  /// <returns>Path.</returns>
  public string BlendFile(AssetLocation location) => Path.Combine(FolderIn(ArtRoot, location), location.Name + ".blend");

  /// <summary>The exported model.</summary>
  /// <param name="location">Model.</param>
  /// <returns>Path.</returns>
  public string GlbFile(AssetLocation location) => Path.Combine(ResourceFolder(location), location.Name + ".glb");

  /// <summary>The color image of a shared material.</summary>
  /// <param name="location">Material.</param>
  /// <returns>Path.</returns>
  public string ColorImage(AssetLocation location) => Path.Combine(ResourceFolder(location), location.Name + ColorEnding + ".png");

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
    Path.Combine(AssetFolder(location), location.Name + (location.Group == EnAssetGroup.Models ? ".sdm3d" : ".sdmat"));

  /// <summary>The Stride asset of a shared material's color texture.</summary>
  /// <param name="location">Material.</param>
  /// <returns>Path.</returns>
  public string ColorTextureFile(AssetLocation location) => Path.Combine(AssetFolder(location), location.Name + ColorEnding + ".sdtex");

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

  /// <summary>Folder of a model or material below one of the mirrored folders.</summary>
  /// <param name="root">Mirrored folder.</param>
  /// <param name="location">Model or material.</param>
  /// <returns>Path.</returns>
  private static string FolderIn(string root, AssetLocation location) =>
    Path.Combine([root, .. location.RelativeFolder.Split(AssetLocation.Separator)]);
}
