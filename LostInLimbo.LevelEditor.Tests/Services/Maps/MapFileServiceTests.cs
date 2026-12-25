using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Services.Maps;

/// <summary>
/// Tests for <see cref="MapFileService"/> on real files in a temporary folder (no engine).
/// </summary>
public sealed class MapFileServiceTests : IDisposable
{
  /// <summary>Longest wait for the generation of the test world.</summary>
  private static readonly TimeSpan GenerationTimeout = TimeSpan.FromSeconds(60);

  /// <summary>A fully generated world, made once for all tests.</summary>
  private static readonly Lazy<LilWorld> GeneratedWorld = new(Generate);

  /// <summary>Temporary folder of one test; deleted afterward.</summary>
  private readonly string _root = Path.Combine(Path.GetTempPath(), "lil-map-file-tests", Guid.NewGuid().ToString("N"));

  /// <summary>Default directory of the service under test (inside <see cref="_root"/>, not created yet).</summary>
  private readonly string _defaultDirectory;

  /// <summary>Service under test.</summary>
  private readonly MapFileService _service;

  /// <summary>
  /// Creates the temporary folder and the service.
  /// </summary>
  public MapFileServiceTests()
  {
    Directory.CreateDirectory(_root);
    _defaultDirectory = Path.Combine(_root, "Maps");
    _service = new MapFileService(_defaultDirectory);
  }

  /// <summary>Deletes the temporary folder.</summary>
  public void Dispose()
  {
    foreach (string path in Directory.EnumerateFileSystemEntries(_root, "*", SearchOption.AllDirectories))
      File.SetAttributes(path, FileAttributes.Normal); // hidden or system entries would block deletion
    Directory.Delete(_root, recursive: true);
  }

  /// <summary>
  /// Generates a whole level with a fixed seed.
  /// </summary>
  /// <returns>World.</returns>
  private static LilWorld Generate()
  {
    var service = TestLevelGenServices.Create();
    Assert.True(service.Start(PropMain.Default with { TextSeed = "map-file-tests" }));
    var clock = Stopwatch.StartNew();
    while (service.Status().Result == EnGenResult.Running)
    {
      Assert.True(clock.Elapsed < GenerationTimeout, "The generation did not end in time.");
      Thread.Sleep(1);
    }
    return service.World() ?? throw new InvalidOperationException("The generation left no world.");
  }

  /// <summary>
  /// Writes a world into memory, to compare worlds by content.
  /// </summary>
  /// <param name="world">World.</param>
  /// <returns>Bytes of the world format.</returns>
  private static byte[] Bytes(LilWorld world)
  {
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    return stream.ToArray();
  }

  /// <summary>
  /// Resolving creates the missing default directory and returns it for blank text.
  /// </summary>
  [Fact]
  public void Resolve_Blank_CreatesDefaultDirectory()
  {
    // Act
    MapDirectoryResolution result = _service.Resolve(null);

    // Assert: The default directory exists and is used.
    Assert.True(Directory.Exists(_defaultDirectory));
    Assert.Equal(_defaultDirectory, result.Directory);
  }

  /// <summary>
  /// A missing directory leads to its closest existing parent on the real file system.
  /// </summary>
  [Fact]
  public void Resolve_MissingDirectory_ClosestParent()
  {
    // Act
    MapDirectoryResolution result = _service.Resolve(Path.Combine(_root, "aa", "bb", "cc"));

    // Assert: The closest existing parent, corrected.
    Assert.Equal(new MapDirectoryResolution(_root, true), result);
  }

  /// <summary>
  /// The listing holds subdirectories and map files only, sorted ignoring case, without hidden system entries.
  /// </summary>
  [Fact]
  public void List_FiltersAndSorts()
  {
    // Arrange: Directories, map files in mixed case, a foreign file, a temporary file and a hidden system directory.
    Directory.CreateDirectory(Path.Combine(_root, "beta"));
    Directory.CreateDirectory(Path.Combine(_root, "Alpha"));
    string protectedDirectory = Path.Combine(_root, "$protected");
    Directory.CreateDirectory(protectedDirectory);
    File.SetAttributes(protectedDirectory, FileAttributes.Directory | FileAttributes.Hidden | FileAttributes.System);
    File.WriteAllText(Path.Combine(_root, "zeta.lilmap"), "x");
    File.WriteAllText(Path.Combine(_root, "Gamma.LILMAP"), "x");
    File.WriteAllText(Path.Combine(_root, "notes.txt"), "x");
    File.WriteAllText(Path.Combine(_root, "half.lilmap.tmp"), "x");

    // Act
    MapDirectoryListing listing = _service.List(_root);

    // Assert: Both sorted groups, without the text file, the temporary file and the hidden system directory.
    Assert.Equal(_root, listing.Directory);
    Assert.Equal(Path.GetDirectoryName(_root), listing.Parent);
    Assert.Equal(["Alpha", "beta"], listing.Directories);
    Assert.Equal(["Gamma.LILMAP", "zeta.lilmap"], listing.Files);
  }

  /// <summary>
  /// Listing a missing directory throws an <see cref="IOException"/>, so the caller can report it.
  /// </summary>
  [Fact]
  public void List_MissingDirectory_Throws()
  {
    // Act + Assert: Reported as an I/O error.
    Assert.ThrowsAny<IOException>(() => _service.List(Path.Combine(_root, "missing")));
  }

  /// <summary>
  /// A generated world written and read back is the same world; validation of a complete world runs and no temporary
  /// file is left.
  /// </summary>
  [Fact]
  public void WriteThenRead_RoundTrip()
  {
    // Arrange
    LilWorld world = GeneratedWorld.Value;
    string path = Path.Combine(_root, "level.lilmap");

    // Act
    _service.Write(path, world);
    ImportedMap map = _service.Read(path);

    // Assert: Same content and phase, the path is kept, nothing else in the folder.
    Assert.Equal(path, map.FilePath);
    Assert.Equal(world.Phase, map.World.Phase);
    Assert.Equal(Bytes(world), Bytes(map.World));
    Assert.DoesNotContain(map.Issues, issue => issue.IsError);
    Assert.Equal([path], Directory.GetFiles(_root));
  }

  /// <summary>
  /// Reading tells whether generation of the map can be continued, and why not: it needs a configuration and a catalog.
  /// </summary>
  [Fact]
  public void Read_ReportsWhetherMapCanBeContinued()
  {
    // Arrange: A complete map, one paused before its first step, that one without its catalog, and one without anything.
    string path = Path.Combine(_root, "level.lilmap");
    LilWorld complete = GeneratedWorld.Value;
    var paused = new LilWorld { Meta = { Props = complete.Meta.Props, Config = complete.Meta.Config, Catalog = complete.Meta.Catalog } };
    var withoutCatalog = new LilWorld { Meta = { Props = complete.Meta.Props, Config = complete.Meta.Config } };
    var foreign = new LilWorld();

    // Act
    string? completeProblem = ReadBack(complete).ContinueProblem;
    string? pausedProblem = ReadBack(paused).ContinueProblem;
    string? catalogProblem = ReadBack(withoutCatalog).ContinueProblem;
    string? foreignProblem = ReadBack(foreign).ContinueProblem;

    // Assert: The library's reasons, and none for the paused map.
    Assert.Contains("complete", completeProblem);
    Assert.Null(pausedProblem);
    Assert.Contains("catalog", catalogProblem);
    Assert.Contains("configuration", foreignProblem);

    ImportedMap ReadBack(LilWorld world)
    {
      _service.Write(path, world);
      return _service.Read(path);
    }
  }

  /// <summary>
  /// The catalog a file brings is validated, whatever the phase of its map, and errors name the entry; a map without one has no
  /// such issues.
  /// </summary>
  [Fact]
  public void Read_ValidatesCatalog()
  {
    // Arrange: A map paused before its first step, once with a sound catalog, once with a faulty tag in an asset, once with none.
    string path = Path.Combine(_root, "level.lilmap");
    var changed = ($"\"tags\":[\"{TestCatalogs.EveryTag}\"],\"boxMin\"", $"\"tags\":[\"{TestCatalogs.EveryTag.Replace('.', '-')}\"],\"boxMin\"");
    var sound = new LilWorld { Meta = { Catalog = GeneratedWorld.Value.Meta.Catalog } };
    var faulty = new LilWorld { Meta = { Catalog = TestCatalogs.Broken(TestCatalogs.Themed(), changed) } };

    // Act
    IReadOnlyList<LilIssue> soundIssues = Issues(sound), faultyIssues = Issues(faulty), noIssues = Issues(new LilWorld());

    // Assert: Only the faulty one has an error, about the asset.
    Assert.DoesNotContain(soundIssues, issue => issue.Subjects.Any(subject => subject.Kind == EnIssueSubjectKind.Catalog));
    LilIssue error = Assert.Single(faultyIssues, issue => issue.IsError);
    Assert.Equal(EnIssueCode.CatalogTagInvalid, error.Code);
    Assert.Equal([LilIssueSubject.Catalog($"assets/{TestCatalogs.ChairKey}")], error.Subjects);
    Assert.Empty(noIssues);

    IReadOnlyList<LilIssue> Issues(LilWorld world)
    {
      _service.Write(path, world);
      return _service.Read(path).Issues;
    }
  }

  /// <summary>
  /// Writing over an existing file replaces it.
  /// </summary>
  [Fact]
  public void Write_ExistingFile_Replaced()
  {
    // Arrange: Something else at the path.
    string path = Path.Combine(_root, "level.lilmap");
    File.WriteAllText(path, "old content");

    // Act
    _service.Write(path, GeneratedWorld.Value);

    // Assert: The map can be read; no temporary file.
    Assert.Equal(Bytes(GeneratedWorld.Value), Bytes(_service.Read(path).World));
    Assert.Equal([path], Directory.GetFiles(_root));
  }

  /// <summary>
  /// A write that cannot replace the target throws and leaves no temporary file behind.
  /// </summary>
  [Fact]
  public void Write_Fails_NoTemporaryFileLeft()
  {
    // Arrange: A directory where the file should go.
    string path = Path.Combine(_root, "level.lilmap");
    Directory.CreateDirectory(path);

    // Act + Assert: Throws.
    Assert.ThrowsAny<Exception>(() => _service.Write(path, GeneratedWorld.Value));

    // Assert: The directory is untouched, no files in the folder.
    Assert.True(Directory.Exists(path));
    Assert.Empty(Directory.GetFiles(_root));
  }

  /// <summary>
  /// Files that are not map files, or are cut short, are refused with <see cref="InvalidDataException"/>.
  /// </summary>
  [Fact]
  public void Read_ForeignOrTruncated_InvalidData()
  {
    // Arrange: A text file, the first half of a real map file, and an empty file.
    string foreign = Path.Combine(_root, "foreign.lilmap");
    File.WriteAllText(foreign, "This is not a map.");
    string truncated = Path.Combine(_root, "truncated.lilmap");
    byte[] bytes = Bytes(GeneratedWorld.Value);
    File.WriteAllBytes(truncated, bytes[..(bytes.Length / 2)]);
    string empty = Path.Combine(_root, "empty.lilmap");
    File.WriteAllBytes(empty, []);

    // Act + Assert: All three are refused.
    Assert.Throws<InvalidDataException>(() => _service.Read(foreign));
    Assert.Throws<InvalidDataException>(() => _service.Read(truncated));
    Assert.Throws<InvalidDataException>(() => _service.Read(empty));
  }

  /// <summary>
  /// Reading a missing file throws <see cref="FileNotFoundException"/>.
  /// </summary>
  [Fact]
  public void Read_Missing_FileNotFound()
  {
    // Act + Assert: Reported as missing, by both methods.
    Assert.Throws<FileNotFoundException>(() => _service.Read(Path.Combine(_root, "missing.lilmap")));
    Assert.False(_service.Exists(Path.Combine(_root, "missing.lilmap")));
  }
}
