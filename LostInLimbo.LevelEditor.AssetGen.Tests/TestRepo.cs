using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests;

/// <summary>
/// A repository in a temporary folder, with only what the tool needs. Deleted at the end of the test.
/// </summary>
internal sealed class TestRepo : IDisposable
{
  /// <summary>Package file as Game Studio writes it, with a setting that has to survive. Stride sorts the
  /// root assets by id, so the one here has a very low id to stay the first.</summary>
  public const string Package = """
    !Package
    SerializedVersion: {Assets: 3.1.0.0}
    Meta:
        Name: LostInLimbo.LevelEditor
        Version: 1.0.0
        Authors: []
        Owners: []
        Dependencies: null
    AssetFolders:
        -   Path: !dir Assets
    ResourceFolders:
        - !dir Resources
        - !dir More
    RootAssets:
        - 00000000-0000-4000-8000-000000000001:Other/thing

    """;

  /// <summary>Temporary folder.</summary>
  private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("lil-assetgen-test-");

  /// <summary>
  /// Creates a repository.
  /// </summary>
  /// <param name="data">Its catalog; null for the chair with the slot <c>body</c>.</param>
  public TestRepo(ThmAssets? data = null)
  {
    File.WriteAllText(Path.Combine(_folder.FullName, RepoPaths.SolutionFile), "<Solution />");
    Paths = new RepoPaths(_folder.FullName);
    Directory.CreateDirectory(Paths.Assets);
    File.WriteAllText(Paths.PackageFile, Package.ReplaceLineEndings("\r\n"));
    SetCatalog(data ?? TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))));
  }

  /// <summary>Paths of the repository.</summary>
  public RepoPaths Paths { get; }

  /// <summary>The model of the chair.</summary>
  public static AssetLocation Chair { get; } = new(TestCatalogs.Theme, EnAssetGroup.Models, TestCatalogs.ChairModel);

  /// <summary>The shared material.</summary>
  public static AssetLocation Wood { get; } = new(TestCatalogs.Theme, EnAssetGroup.Materials, TestCatalogs.Wood);

  /// <summary>
  /// Replaces the catalog.
  /// </summary>
  /// <param name="data">Data.</param>
  public void SetCatalog(ThmAssets data) => Write(Paths.CatalogFile(TestCatalogs.Theme), System.Text.Encoding.UTF8.GetBytes(LevelGenSerializer.SerializeAssets(data)));

  /// <summary>
  /// Moves the materials of the catalog to a file of their own.
  /// </summary>
  /// <param name="file">Name of the file.</param>
  public void SplitMaterials(string file)
  {
    ThmAssets data = LevelGenSerializer.DeserializeAssets(File.ReadAllText(Paths.CatalogFile(TestCatalogs.Theme)));
    Write(Paths.CatalogFile(TestCatalogs.Theme, file), System.Text.Encoding.UTF8.GetBytes(LevelGenSerializer.SerializeAssets(new ThmAssets { Materials = data.Materials })));
    SetCatalog(data with { Materials = new Dictionary<string, ThmMaterial>() });
  }

  /// <summary>
  /// Reads the catalog.
  /// </summary>
  /// <returns>Catalog.</returns>
  public AssetCatalog Catalog() => AssetCatalog.Read(Paths, TestCatalogs.Theme);

  /// <summary>
  /// Writes an exported chair that fits its box.
  /// </summary>
  /// <param name="slots">Materials.</param>
  public void ExportChair(params string[] slots) => Write(Paths.GlbFile(Chair), ChairFile(slots));

  /// <summary>
  /// Content of an exported chair that fits its box.
  /// </summary>
  /// <param name="slots">Materials.</param>
  /// <returns>Content.</returns>
  public static byte[] ChairFile(params string[] slots) => TestGlb.Box(new(-0.25f, -0.25f, 0f), new(0.25f, 0.25f, 1f), slots).ToBytes();

  /// <summary>
  /// Works out and writes all changes of Stride assets.
  /// </summary>
  /// <returns>The changes.</returns>
  public IReadOnlyList<AssetChange> UpdateAssets()
  {
    IReadOnlyList<AssetChange> changes = PlanAssets();
    AssetPlanner.Apply(changes);
    return changes;
  }

  /// <summary>
  /// Works out all changes of Stride assets.
  /// </summary>
  /// <returns>The changes.</returns>
  public IReadOnlyList<AssetChange> PlanAssets()
  {
    AssetCatalog catalog = Catalog();
    return new AssetPlanner(Paths).Plan(catalog.Models, catalog.WithNumbers(catalog.SharedMaterials.Select(material => material.Location)));
  }

  /// <summary>
  /// Writes a file, with its folder.
  /// </summary>
  /// <param name="path">Path.</param>
  /// <param name="content">Content.</param>
  public static void Write(string path, byte[] content)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllBytes(path, content);
  }

  /// <summary>
  /// The beginning of a PNG, as far as sizes are read from it.
  /// </summary>
  /// <param name="width">Width in pixels, below 65536.</param>
  /// <param name="height">Height in pixels, below 65536.</param>
  /// <returns>Content.</returns>
  public static byte[] Png(int width, int height) =>
  [
    0x89, .. "PNG\r\n"u8, 0x1A, 0x0A, 0, 0, 0, 13, .. "IHDR"u8,
    0, 0, (byte)(width >> 8), (byte)width, 0, 0, (byte)(height >> 8), (byte)height,
  ];

  /// <summary>
  /// Replaces text in a file, which must be there.
  /// </summary>
  /// <param name="path">Path.</param>
  /// <param name="old">Text.</param>
  /// <param name="replacement">New text.</param>
  public static void Replace(string path, string old, string replacement)
  {
    string text = File.ReadAllText(path);
    Assert.Contains(old, text);
    File.WriteAllText(path, text.Replace(old, replacement));
  }

  /// <summary>
  /// Content of all files, to see whether something changed.
  /// </summary>
  /// <returns>Paths and contents.</returns>
  public IReadOnlyDictionary<string, string> Snapshot() =>
    Directory.EnumerateFiles(_folder.FullName, "*", SearchOption.AllDirectories)
      .ToDictionary(file => file, file => Convert.ToBase64String(File.ReadAllBytes(file)));

  /// <inheritdoc/>
  public void Dispose() => _folder.Delete(recursive: true);
}
