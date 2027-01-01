using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelGen.Api.Graph;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config.Graph.Validator;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Tests for <see cref="CatalogFiles"/>, on files in a temporary folder and on those the editor comes with.
/// </summary>
public sealed class CatalogFilesTests : IDisposable
{
  /// <summary>File of the catalog's only theme.</summary>
  private const string ThemeFile = "debug.json";

  /// <summary>Folder with the files of <see cref="_catalog"/>.</summary>
  private readonly string _folder = Path.Combine(Path.GetTempPath(), "lil-catalog-tests", Guid.NewGuid().ToString("N"));

  /// <summary>The catalog the files are written from.</summary>
  private readonly ThmCatalog _catalog = TestCatalogs.Placeholder();

  /// <summary>
  /// Writes the catalog.
  /// </summary>
  public CatalogFilesTests()
  {
    Directory.CreateDirectory(_folder);
    Write(CatalogFiles.AssetsFile, LevelGenSerializer.SerializeAssets(_catalog.Assets));
    Write(CatalogFiles.DegenerationFile, LevelGenSerializer.SerializeDegeneration(_catalog.Degeneration));
    Write(ThemeFile, LevelGenSerializer.SerializeTheme(_catalog.Themes.Values.Single()));
  }

  /// <inheritdoc />
  public void Dispose() => Directory.Delete(_folder, recursive: true);

  /// <summary>
  /// Writes a file.
  /// </summary>
  /// <param name="file">File name.</param>
  /// <param name="text">Its text.</param>
  private void Write(string file, string text) => File.WriteAllText(Path.Combine(_folder, file), text);

  /// <summary>
  /// Replaces a text that a file has.
  /// </summary>
  /// <param name="file">File name.</param>
  /// <param name="old">Text to replace, everywhere.</param>
  /// <param name="replacement">New text.</param>
  private void Replace(string file, string old, string replacement)
  {
    string text = File.ReadAllText(Path.Combine(_folder, file));
    Assert.Contains(old, text);
    Write(file, text.Replace(old, replacement));
  }

  /// <summary>
  /// Loads the files and checks that they can't be used.
  /// </summary>
  /// <returns>Problems.</returns>
  private IReadOnlyList<string> Problems()
  {
    LoadedCatalog loaded = CatalogFiles.Load(_folder, ThemeCatalogs.PlaceholderId);
    Assert.Null(loaded.Catalog);
    Assert.NotEmpty(loaded.Problems);
    return loaded.Problems;
  }

  /// <summary>
  /// Good files give the catalog they were written from. Other files and folders don't matter.
  /// </summary>
  [Fact]
  public void Load_GoodFiles_SameCatalog()
  {
    // Arrange
    Write("notes.txt", "Not a part of the catalog.");
    Directory.CreateDirectory(Path.Combine(_folder, "old"));
    Write(Path.Combine("old", "broken.json"), "{");

    // Act
    LoadedCatalog loaded = CatalogFiles.Load(_folder, ThemeCatalogs.PlaceholderId);

    // Assert
    Assert.Empty(loaded.Problems);
    Assert.True(CatalogContent.AreEqual(_catalog, loaded.Catalog), "The files must give the same catalog.");
  }

  /// <summary>
  /// Every other file is a theme, whatever the case of its name.
  /// </summary>
  [Fact]
  public void Load_TwoThemes_Both()
  {
    // Arrange: A copy of the theme with another key.
    Write("Second.json", File.ReadAllText(Path.Combine(_folder, ThemeFile)).Replace("\"key\": \"debug\"", "\"key\": \"second\""));

    // Act
    LoadedCatalog loaded = CatalogFiles.Load(_folder, ThemeCatalogs.PlaceholderId);

    // Assert
    Assert.Empty(loaded.Problems);
    Assert.Equal(["debug", "second"], loaded.Catalog!.Themes.Keys);
  }

  /// <summary>
  /// A folder that doesn't exist is a problem, not an exception.
  /// </summary>
  [Fact]
  public void Load_NoFolder_Named()
  {
    // Arrange
    string folder = Path.Combine(_folder, "nowhere");

    // Act
    LoadedCatalog loaded = CatalogFiles.Load(folder, ThemeCatalogs.PlaceholderId);

    // Assert
    Assert.Null(loaded.Catalog);
    Assert.Contains(folder, Assert.Single(loaded.Problems));
  }

  /// <summary>
  /// A missing file is named; what refers to its content isn't reported as well.
  /// </summary>
  /// <param name="file">File name.</param>
  [Theory]
  [InlineData(CatalogFiles.AssetsFile)]
  [InlineData(CatalogFiles.DegenerationFile)]
  public void Load_FileMissing_Named(string file)
  {
    // Arrange
    File.Delete(Path.Combine(_folder, file));

    // Act + Assert
    Assert.Equal($"{file}: The file is missing.", Assert.Single(Problems()));
  }

  /// <summary>A second file with assets.</summary>
  private const string PartFile = "_assets-materials.json";

  /// <summary>
  /// Moves the materials to a file of their own.
  /// </summary>
  /// <param name="file">File name.</param>
  private void SplitMaterials(string file)
  {
    Write(file, LevelGenSerializer.SerializeAssets(new ThmAssets { Materials = _catalog.Assets.Materials }));
    Write(CatalogFiles.AssetsFile, LevelGenSerializer.SerializeAssets(_catalog.Assets with { Materials = new Dictionary<string, ThmMaterial>() }));
  }

  /// <summary>
  /// Assets in several files give the same catalog as in one.
  /// </summary>
  [Fact]
  public void Load_AssetsInTwoFiles_SameCatalog()
  {
    // Arrange
    SplitMaterials(PartFile);

    // Act
    LoadedCatalog loaded = CatalogFiles.Load(_folder, ThemeCatalogs.PlaceholderId);

    // Assert
    Assert.Empty(loaded.Problems);
    Assert.True(CatalogContent.AreEqual(_catalog, loaded.Catalog), "The files must give the same catalog.");
  }

  /// <summary>
  /// An entry that two files have is refused, not overwritten.
  /// </summary>
  [Fact]
  public void Load_EntryInTwoFiles_NamesBoth()
  {
    // Arrange: One material is in the main file as well.
    SplitMaterials(PartFile);
    KeyValuePair<string, ThmMaterial> copy = _catalog.Assets.Materials.First();
    Write(CatalogFiles.AssetsFile, LevelGenSerializer.SerializeAssets(_catalog.Assets with { Materials = new Dictionary<string, ThmMaterial>([copy]) }));

    // Act
    string problem = Assert.Single(Problems());

    // Assert
    Assert.StartsWith($"materials/{copy.Key} is in {CatalogFiles.AssetsFile} and in {PartFile}", problem);
    Assert.DoesNotContain("Parameter", problem);
  }

  /// <summary>
  /// Problems of all files with assets are listed at once, each with its file and line. The main file must be there.
  /// </summary>
  [Fact]
  public void Load_SeveralWrongParts_All()
  {
    // Arrange: The main file is missing, and the other one is broken in its second line.
    File.Delete(Path.Combine(_folder, CatalogFiles.AssetsFile));
    Write(PartFile, "{\n  oops\n}");

    // Act
    IReadOnlyList<string> problems = Problems();

    // Assert
    Assert.Equal(2, problems.Count);
    Assert.Equal($"{CatalogFiles.AssetsFile}: The file is missing.", problems[0]);
    Assert.StartsWith($"{PartFile}, line 2: ", problems[1]);
  }

  /// <summary>
  /// A file whose name is nearly that of one with assets is reported, not ignored.
  /// </summary>
  [Fact]
  public void Load_MisspelledPart_Named()
  {
    // Arrange
    SplitMaterials("_asset-materials.json");

    // Act + Assert
    Assert.Contains(Problems(), problem => problem.StartsWith("_asset-materials.json: Unknown file."));
  }

  /// <summary>
  /// Files whose names begin with an underscore are no themes: an unknown one is reported, and doesn't count as the catalog's theme.
  /// </summary>
  [Fact]
  public void Load_UnknownSharedFile_Named()
  {
    // Arrange: A good theme in a file that can't be one.
    File.Move(Path.Combine(_folder, ThemeFile), Path.Combine(_folder, "_debug.json"));

    // Act
    IReadOnlyList<string> problems = Problems();

    // Assert
    Assert.Equal(2, problems.Count);
    Assert.StartsWith("_debug.json: Unknown file.", problems[0]);
    Assert.Contains("no file of a theme", problems[1]);
  }

  /// <summary>
  /// A catalog needs a theme.
  /// </summary>
  [Fact]
  public void Load_NoTheme_Problem()
  {
    // Arrange
    File.Delete(Path.Combine(_folder, ThemeFile));

    // Act + Assert
    Assert.Contains("no file of a theme", Assert.Single(Problems()));
  }

  /// <summary>
  /// A syntax error is told with the file and the line as editors count them.
  /// </summary>
  [Fact]
  public void Load_BrokenJson_FileAndLine()
  {
    // Arrange: The error is in the third line.
    Write(CatalogFiles.DegenerationFile, "{\n  \"catalogVersion\": 1,\n  oops\n}");

    // Act
    string problem = Assert.Single(Problems());

    // Assert: Without the place as the serializer tells it, whose lines start at 0.
    Assert.StartsWith($"{CatalogFiles.DegenerationFile}, line 3: ", problem);
    Assert.DoesNotContain("LineNumber", problem);
    Assert.DoesNotContain("$", problem);
    Assert.DoesNotContain("Parameter", problem);
  }

  /// <summary>
  /// A misspelled field is refused instead of ignored.
  /// </summary>
  [Fact]
  public void Load_UnknownField_Named()
  {
    // Arrange
    Replace(ThemeFile, "\"weight\"", "\"wieght\"");

    // Act
    string problem = Assert.Single(Problems());

    // Assert
    Assert.StartsWith($"{ThemeFile}, line ", problem);
    Assert.Contains("wieght", problem);
  }

  /// <summary>
  /// An empty file and one of another version have no line to tell.
  /// </summary>
  /// <param name="text">Text of the file.</param>
  /// <param name="expected">What the problem mentions.</param>
  [Theory]
  [InlineData("", "empty")]
  [InlineData("{ \"catalogVersion\": 999 }", "999")]
  public void Load_UnusableText_Told(string text, string expected)
  {
    // Arrange
    Write(CatalogFiles.DegenerationFile, text);

    // Act
    string problem = Assert.Single(Problems());

    // Assert
    Assert.StartsWith($"{CatalogFiles.DegenerationFile}: ", problem);
    Assert.Contains(expected, problem);
    Assert.DoesNotContain("Parameter", problem);
  }

  /// <summary>
  /// The file of a theme must have the name of its key.
  /// </summary>
  [Fact]
  public void Load_ThemeInOtherFile_Problem()
  {
    // Arrange
    File.Move(Path.Combine(_folder, ThemeFile), Path.Combine(_folder, "home.json"));

    // Act
    string problem = Assert.Single(Problems());

    // Assert: Both names.
    Assert.StartsWith("home.json: ", problem);
    Assert.Contains("\"debug\"", problem);
  }

  /// <summary>
  /// The parts are checked together: a reference to something that doesn't exist is a problem.
  /// </summary>
  [Fact]
  public void Load_UnknownReference_Named()
  {
    // Arrange
    Replace(ThemeFile, "\"debug.fin.ceiling\"", "\"debug.fin.nothing\"");

    // Act
    IReadOnlyList<string> problems = Problems();

    // Assert: The place and the name.
    Assert.Contains(problems, problem => problem.StartsWith("debug/defaults: ") && problem.Contains("debug.fin.nothing"));
  }

  /// <summary>
  /// Problems of all files are listed at once.
  /// </summary>
  [Fact]
  public void Load_SeveralProblems_All()
  {
    // Arrange
    Write(CatalogFiles.AssetsFile, "{");
    File.Delete(Path.Combine(_folder, CatalogFiles.DegenerationFile));
    Write("home.json", "[]");

    // Act
    IReadOnlyList<string> problems = Problems();

    // Assert
    Assert.Equal(3, problems.Count);
    Assert.StartsWith(CatalogFiles.AssetsFile, problems[0]);
    Assert.StartsWith(CatalogFiles.DegenerationFile, problems[1]);
    Assert.StartsWith("home.json", problems[2]);
  }

  /// <summary>
  /// Two keys that differ only in case make the library throw; that is a problem like any other.
  /// </summary>
  [Fact]
  public void Load_KeysDifferInCaseOnly_Problem()
  {
    // Arrange
    Replace(CatalogFiles.AssetsFile, "\"debug.fin.ceiling\": {", "\"debug.fin.CEILING\": {},\n    \"debug.fin.ceiling\": {");

    // Act + Assert
    Assert.Contains(Problems(), problem => problem.Contains("debug.fin.ceiling", StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>
  /// The catalog must have the id the editor knows it by, in any case. It must have one at all.
  /// </summary>
  /// <param name="id">Id in the file.</param>
  /// <param name="problem">Part of the expected problem; null for none.</param>
  [Theory]
  [InlineData("PLACEHOLDER", null)]
  [InlineData("other", "The catalog's id is \"other\", but it must be \"placeholder\".")]
  [InlineData("", "the catalog has no id")]
  public void Load_Id_MustBeTheExpectedOne(string id, string? problem)
  {
    // Arrange
    Replace(CatalogFiles.AssetsFile, "\"id\": \"placeholder\"", $"\"id\": \"{id}\"");

    // Act
    LoadedCatalog loaded = CatalogFiles.Load(_folder, ThemeCatalogs.PlaceholderId);

    // Assert
    if (problem == null) Assert.Empty(loaded.Problems);
    else Assert.Contains(problem, Assert.Single(loaded.Problems));
  }

  /// <summary>Asset of a piece that stands in for something the catalog lacks.</summary>
  private const string MissingKey = "debug.missing";

  /// <summary>Levels generated with each builder of the editor's catalogs.</summary>
  private const int LevelsPerBuilder = 5;

  /// <summary>Ids of the editor's own catalogs.</summary>
  public static TheoryData<string> OwnCatalogs => [.. ThemeCatalogs.All.Select(source => source.Id)];

  /// <summary>Ids of the editor's own catalogs, with each of their builders.</summary>
  public static TheoryData<string, string> OwnBuilders
  {
    get
    {
      var data = new TheoryData<string, string>();
      foreach (ThemeCatalogSource source in ThemeCatalogs.All)
        foreach (string builder in source.Builders) data.Add(source.Id, builder);
      return data;
    }
  }

  /// <summary>
  /// The editor's own files are copied to the output and have neither errors nor warnings.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  [Theory]
  [MemberData(nameof(OwnCatalogs))]
  public void Load_OwnFiles_Sound(string id)
  {
    // Act
    LoadedCatalog loaded = CatalogFiles.Load(ThemeCatalogs.All.Single(source => source.Id == id));

    // Assert
    Assert.Empty(loaded.Problems);
    Assert.Empty(loaded.Warnings);
    Assert.NotNull(loaded.Catalog);
  }

  /// <summary>
  /// Levels can be generated from each of the editor's catalogs with every builder it lists: it has all the builder asks for by name,
  /// and an asset for every piece.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  /// <param name="builder">Name of the builder.</param>
  [Theory]
  [MemberData(nameof(OwnBuilders))]
  public void Load_OwnFiles_GenerateSoundLevels(string id, string builder)
  {
    // Arrange
    ThmCatalog? catalog = CatalogFiles.Load(ThemeCatalogs.All.Single(source => source.Id == id)).Catalog;
    Assert.NotNull(catalog);

    for (int seed = 0; seed < LevelsPerBuilder; seed++)
    {
      // Act
      LilWorld world = GeneratedRooms.Steps($"catalog-{seed}", catalog, new CnfMapStart { Builder = builder }).Last();

      // Assert
      Assert.Empty(LevelGraphValidation.Validate(world, CnfValidGraphOpt.DefEnabled).Issues);
      Assert.Empty(LevelMapValidation.Validate(world, CnfValidMapOpt.DefEnabled).Issues);
      Assert.DoesNotContain(world.Map.Pieces, piece => world.Map.Strings[piece.AssetKey] == MissingKey);
    }
  }

  /// <summary>
  /// The editor's catalogs name a fill panel for every kind of wall, slab and railing. The library makes the strips that close the
  /// visible edges from it, and leaves them open without one: then a railing is two thin sheets.
  /// </summary>
  [Fact]
  public void Load_OwnCatalogs_CloseEdgesOfAllPanels()
  {
    foreach (ThemeCatalogSource source in ThemeCatalogs.All)
    {
      // Act
      LoadedCatalog loaded = CatalogFiles.Load(source);

      // Assert
      Assert.Empty(loaded.Problems);
      foreach (ThmTheme theme in loaded.Catalog!.Themes.Values)
      {
        if (theme.Defaults?.Panels is not { } panels) continue;
        Assert.All(panels.ByType, entry => Assert.True(entry.Value.Fill != null, $"{source.Id}, {theme.Key}: {entry.Key} has no fill panel."));
      }
    }
  }
}
