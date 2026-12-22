using System.IO;
using LostInLimbo.LevelEditor.Services.Settings;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Tests.Services.Settings;

/// <summary>
/// Headless tests for <see cref="SettingsService"/>, on a temporary folder deleted afterwards.
/// </summary>
public sealed class SettingsServiceTests : IDisposable
{
  /// <summary>Temporary folder of this test instance.</summary>
  private readonly string _folder = Path.Combine(Path.GetTempPath(), "lil-settings-tests-" + Guid.NewGuid().ToString("N"));

  /// <summary>Settings file path inside a not yet existing sub-folder.</summary>
  private string FilePath => Path.Combine(_folder, "sub", "editor-settings.json");

  /// <summary>Path of the copy kept of a file that could not be read completely.</summary>
  private string BackupPath => Path.Combine(_folder, "sub", "editor-settings.bad.json");

  /// <summary>Settings file with a good maps section and an unknown window mode.</summary>
  private const string PartlyBadContent =
    """{ "settingsVersion": 1, "maps": { "directory": "D:\\Levels" }, "options": { "graphics": { "windowMode": "Fullscreen" } } }""";

  /// <summary>Writes the settings file.</summary>
  /// <param name="content">File content.</param>
  private void WriteFile(string content)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
    File.WriteAllText(FilePath, content);
  }

  /// <summary>Deletes the temporary folder.</summary>
  public void Dispose()
  {
    if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
  }

  /// <summary>
  /// Verifies that a missing file gives the defaults.
  /// </summary>
  [Fact]
  public void Load_MissingFile_ReturnsDefault()
  {
    // Act: Load without a file.
    DatEditorSettings result = new SettingsService(FilePath).Load();

    // Assert: Defaults.
    Assert.Same(DatEditorSettings.Default, result);
  }

  /// <summary>
  /// Verifies that saved settings load back, missing folders are created, and no temporary
  /// file is left behind.
  /// </summary>
  [Fact]
  public void SaveThenLoad_RoundTrips()
  {
    // Arrange: Non-default settings.
    var settings = DatEditorSettings.Default with
    {
      LevelGen = new DatLevelGenSettings
      {
        Properties = PropMain.Default with { TextSeed = "007", Difficulty = PropMain.MaxDifficulty },
        Configuration = new DatConfigFormSettings { Active = true, GraphBuilder = EnGraphBuilder.Simple },
      },
    };
    var service = new SettingsService(FilePath);

    // Act: Save, then load with a new service.
    bool saved = service.Save(settings);
    DatEditorSettings result = new SettingsService(FilePath).Load();

    // Assert: Saved, equal, and only the settings file in the folder.
    Assert.True(saved);
    Assert.Equal(settings, result);
    Assert.Equal([FilePath], Directory.GetFiles(Path.GetDirectoryName(FilePath)!));
  }

  /// <summary>
  /// Verifies that a corrupt file gives the defaults and is left untouched.
  /// </summary>
  [Fact]
  public void Load_CorruptFile_ReturnsDefaultAndKeepsFile()
  {
    // Arrange: A file that is not JSON.
    Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
    const string content = "{ broken";
    File.WriteAllText(FilePath, content);

    // Act: Load.
    DatEditorSettings result = new SettingsService(FilePath).Load();

    // Assert: Defaults, file unchanged.
    Assert.Same(DatEditorSettings.Default, result);
    Assert.Equal(content, File.ReadAllText(FilePath));
  }

  #region Files with problems

  /// <summary>
  /// Verifies that a save after loading a partly bad file keeps the good sections, and the old file as a copy.
  /// </summary>
  [Fact]
  public void LoadThenSave_PartlyBadFile_KeepsGoodSectionsAndCopy()
  {
    // Arrange: One bad value.
    WriteFile(PartlyBadContent);
    var service = new SettingsService(FilePath);

    // Act: Load, then save what was loaded.
    DatEditorSettings loaded = service.Load();
    bool saved = service.Save(loaded);

    // Assert: Maps directory survived; the copy is the old file, exactly.
    Assert.True(saved);
    Assert.Equal(@"D:\Levels", new SettingsService(FilePath).Load().Maps.Directory);
    Assert.Equal(PartlyBadContent, File.ReadAllText(BackupPath));
  }

  /// <summary>
  /// Verifies that a corrupt file is copied by the first save, not by loading, and only once.
  /// </summary>
  [Fact]
  public void Save_AfterCorruptFile_CopiesItOnce()
  {
    // Arrange: A file that is not JSON.
    const string content = "{ broken";
    WriteFile(content);
    var service = new SettingsService(FilePath);

    // Act + Assert: Loading makes no copy.
    service.Load();
    Assert.False(File.Exists(BackupPath));

    // Act: Save twice; the second save replaces a good file.
    Assert.True(service.Save(DatEditorSettings.Default));
    Assert.True(service.Save(DatEditorSettings.Default));

    // Assert: The copy still holds the corrupt file.
    Assert.Equal(content, File.ReadAllText(BackupPath));
  }

  /// <summary>
  /// Verifies that a file locked by another program is never replaced without a copy.
  /// </summary>
  [Fact]
  public void LockedFile_NotReplacedUntilCopied()
  {
    // Arrange: A good file, locked.
    WriteFile("""{ "settingsVersion": 1, "maps": { "tab": "Export" } }""");
    string content = File.ReadAllText(FilePath);
    var service = new SettingsService(FilePath);
    DatEditorSettings loaded;
    bool savedWhileLocked;

    // Act: Load and save while locked.
    using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
    {
      loaded = service.Load();
      savedWhileLocked = service.Save(loaded);
    }

    // Assert: Defaults; the save was refused and the file stayed.
    Assert.Same(DatEditorSettings.Default, loaded);
    Assert.False(savedWhileLocked);
    Assert.Equal(content, File.ReadAllText(FilePath));

    // Act + Assert: Once released, the save copies the file first.
    Assert.True(service.Save(loaded));
    Assert.Equal(content, File.ReadAllText(BackupPath));
  }

  /// <summary>
  /// Verifies that a missing or good file has no issues.
  /// </summary>
  [Fact]
  public void LoadIssues_MissingOrGoodFile_Null()
  {
    // Arrange: No file yet.
    var service = new SettingsService(FilePath);

    // Act + Assert: Nothing before loading, after loading no file, and after loading a good file.
    Assert.Null(service.LoadIssues);
    service.Load();
    Assert.Null(service.LoadIssues);
    service.Save(DatEditorSettings.Default);
    service.Load();
    Assert.Null(service.LoadIssues);
  }

  /// <summary>
  /// Verifies that issues name the files and problems, and that loading again does not repeat them.
  /// </summary>
  [Fact]
  public void LoadIssues_PartlyBadFile_FilledOnce()
  {
    // Arrange: One bad value.
    WriteFile(PartlyBadContent);
    var service = new SettingsService(FilePath);

    // Act: Load as often as the editor does at startup.
    service.Load();
    service.Load();
    service.Load();

    // Assert: One problem, not everything reset.
    SettingsLoadIssues issues = Assert.IsType<SettingsLoadIssues>(service.LoadIssues);
    Assert.Equal(FilePath, issues.FilePath);
    Assert.Equal(BackupPath, issues.BackupPath);
    Assert.False(issues.AllReset);
    Assert.Contains("options.graphics.windowMode", Assert.Single(issues.Problems));
  }

  /// <summary>
  /// Verifies that an unreadable file is reported as reset completely, and that a later good load keeps the issue but
  /// no longer says that everything was reset.
  /// </summary>
  [Fact]
  public void LoadIssues_CorruptThenGoodFile_IssueKept()
  {
    // Arrange: A file that is not JSON.
    WriteFile("{ broken");
    var service = new SettingsService(FilePath);

    // Act + Assert: Everything reset.
    service.Load();
    Assert.True(service.LoadIssues?.AllReset);

    // Act: The file is good at the next load.
    WriteFile("""{ "settingsVersion": 1 }""");
    service.Load();

    // Assert: Still reported.
    Assert.False(service.LoadIssues?.AllReset);
    Assert.Single(service.LoadIssues!.Problems);
  }

  #endregion

  /// <summary>
  /// Verifies that invalid settings are not saved and the previous file stays.
  /// </summary>
  [Fact]
  public void Save_InvalidSettings_ReturnsFalseAndKeepsFile()
  {
    // Arrange: A valid saved file, then settings with an invalid difficulty.
    var service = new SettingsService(FilePath);
    service.Save(DatEditorSettings.Default);
    string before = File.ReadAllText(FilePath);
    var invalid = DatEditorSettings.Default with
    {
      LevelGen = DatLevelGenSettings.Default with { Properties = PropMain.Default with { Difficulty = -1 } },
    };

    // Act: Try to save.
    bool saved = service.Save(invalid);

    // Assert: Refused, previous file intact.
    Assert.False(saved);
    Assert.Equal(before, File.ReadAllText(FilePath));
  }

  /// <summary>
  /// Verifies that an empty path is rejected.
  /// </summary>
  [Fact]
  public void Constructor_EmptyPath_Throws()
  {
    // Act + Assert: No file to work with.
    Assert.Throws<ArgumentException>(() => new SettingsService(" "));
  }
}
