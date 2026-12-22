using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Maps;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Menu.Maps;

/// <summary>
/// Headless tests for <see cref="MapsPanelModel"/> over a made-up file system; work runs synchronously.
/// </summary>
public sealed class MapsPanelModelTests
{
  /// <summary>Default directory of the fake file system.</summary>
  private const string Home = @"C:\maps";

  /// <summary>Subdirectory of <see cref="Home"/>.</summary>
  private const string Sub = @"C:\maps\sub";

  /// <summary>
  /// <see cref="IMapFileService"/> over directories and files kept in memory.
  /// </summary>
  private sealed class FakeMapFiles : IMapFileService
  {
    /// <summary>Directories and their contents (subdirectory names, file names).</summary>
    public Dictionary<string, (List<string> Directories, List<string> Files)> Tree { get; } =
      new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Directories that exist but cannot be listed.</summary>
    public HashSet<string> Unreadable { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Failure thrown by <see cref="Read"/>; null to succeed.</summary>
    public Exception? ReadFailure { get; set; }

    /// <summary>Failure thrown by <see cref="Write"/>; null to succeed.</summary>
    public Exception? WriteFailure { get; set; }

    /// <summary>Paths read, in order.</summary>
    public List<string> Reads { get; } = [];

    /// <summary>Paths and worlds written, in order.</summary>
    public List<(string Path, LilWorld World)> Writes { get; } = [];

    /// <inheritdoc />
    public string DefaultDirectory => Home;

    /// <inheritdoc />
    public MapDirectoryResolution Resolve(string? text) => MapDirectoryResolver.Resolve(text, Home, Tree.ContainsKey);

    /// <inheritdoc />
    public MapDirectoryListing List(string directory)
    {
      if (Unreadable.Contains(directory)) throw new UnauthorizedAccessException("Access denied.");
      if (!Tree.TryGetValue(directory, out var content)) throw new DirectoryNotFoundException("Gone.");
      return new MapDirectoryListing(directory, Path.GetDirectoryName(directory), content.Directories.ToArray(), content.Files.ToArray());
    }

    /// <inheritdoc />
    public bool Exists(string path) =>
      Tree.TryGetValue(Path.GetDirectoryName(path)!, out var content) && content.Files.Contains(Path.GetFileName(path));

    /// <inheritdoc />
    public ImportedMap Read(string path)
    {
      Reads.Add(path);
      if (ReadFailure != null) throw ReadFailure;
      return new ImportedMap(path, new LilWorld(), [], "The world has no configuration.");
    }

    /// <inheritdoc />
    public void Write(string path, LilWorld world)
    {
      if (WriteFailure != null) throw WriteFailure;
      Writes.Add((path, world));
    }
  }

  /// <summary>
  /// Recording <see cref="IMapImportTarget"/>.
  /// </summary>
  private sealed class FakeTarget : IMapImportTarget
  {
    /// <inheritdoc />
    public bool CanImport { get; set; } = true;

    /// <summary>Result of <see cref="Import"/>.</summary>
    public bool ImportResult { get; set; } = true;

    /// <summary>Maps given to <see cref="Import"/>, in order.</summary>
    public List<ImportedMap> Imports { get; } = [];

    /// <summary>Exported paths, in order.</summary>
    public List<string> Exports { get; } = [];

    /// <inheritdoc />
    public bool Import(ImportedMap map)
    {
      Imports.Add(map);
      return ImportResult;
    }

    /// <inheritdoc />
    public void ReportExport(string filePath) => Exports.Add(filePath);
  }

  /// <summary>Fake file system: home with one subdirectory and two maps, an empty subdirectory, the drive root.</summary>
  private readonly FakeMapFiles _files = new();

  /// <summary>Fake import target.</summary>
  private readonly FakeTarget _target = new();

  /// <summary>Dialog for notices and questions.</summary>
  private readonly ConfirmDialogState _dialog = new();

  /// <summary>World returned as the current one; null for none.</summary>
  private LilWorld? _world = new();

  /// <summary>Number of <see cref="MapsPanelModel.Completed"/> events.</summary>
  private int _completed;

  /// <summary>Model under test.</summary>
  private readonly MapsPanelModel _model;

  /// <summary>
  /// Builds the fake file system and the model, with work run at once.
  /// </summary>
  public MapsPanelModelTests()
  {
    _files.Tree[@"C:\"] = (["maps"], []);
    _files.Tree[Home] = (["sub"], ["a.lilmap", "b.lilmap"]);
    _files.Tree[Sub] = ([], []);
    _model = new MapsPanelModel(_files, () => _world, _target, _dialog, RunAtOnce);
    _model.Completed += (_, _) => _completed++;
  }

  /// <summary>
  /// Runs work synchronously, as a finished task.
  /// </summary>
  /// <param name="work">Work.</param>
  /// <returns>Completed or faulted task.</returns>
  private static Task RunAtOnce(Action work)
  {
    try
    {
      work();
      return Task.CompletedTask;
    }
    catch (Exception exception)
    {
      return Task.FromException(exception);
    }
  }

  /// <summary>
  /// Index of a row.
  /// </summary>
  /// <param name="name">Row name.</param>
  /// <returns>Index in <see cref="MapsPanelModel.Entries"/>.</returns>
  private int Row(string name) => _model.Entries.ToList().FindIndex(entry => entry.Name == name);

  /// <summary>
  /// Opens the panel on a tab.
  /// </summary>
  /// <param name="tab">Tab.</param>
  private void OpenOn(EnMapsTab tab)
  {
    _model.Restore(new DatMapsSettings { Tab = tab.ToString() });
    _model.Open();
  }

  #region Browsing

  /// <summary>
  /// Opening without a saved directory shows the default one: parent, directories, files.
  /// </summary>
  [Fact]
  public void Open_Default_ListsParentDirectoriesFiles()
  {
    // Act
    _model.Open();

    // Assert
    Assert.True(_model.IsOpen);
    Assert.Equal(Home, _model.Directory);
    Assert.Equal(
      [
        new MapsEntry(EnMapsEntryKind.Parent, MapsPanelModel.ParentName),
        new MapsEntry(EnMapsEntryKind.Directory, "sub"),
        new MapsEntry(EnMapsEntryKind.File, "a.lilmap"),
        new MapsEntry(EnMapsEntryKind.File, "b.lilmap"),
      ],
      _model.Entries);
    Assert.Equal(@"sub\", _model.Entries[1].Text);
    Assert.False(_dialog.IsOpen);
  }

  /// <summary>
  /// At a drive root there is no parent row.
  /// </summary>
  [Fact]
  public void Open_DriveRoot_NoParentRow()
  {
    // Arrange
    _model.Restore(new DatMapsSettings { Directory = @"C:\" });

    // Act
    _model.Open();

    // Assert
    Assert.Equal([new MapsEntry(EnMapsEntryKind.Directory, "maps")], _model.Entries);
  }

  /// <summary>
  /// A saved directory that was deleted meanwhile leads to its closest existing parent, without a notice.
  /// </summary>
  [Fact]
  public void Open_SavedDirectoryDeleted_ClosestParent()
  {
    // Arrange
    _model.Restore(new DatMapsSettings { Directory = @"C:\maps\sub\deleted\deeper" });

    // Act
    _model.Open();

    // Assert
    Assert.Equal(Sub, _model.Directory);
    Assert.False(_dialog.IsOpen);
  }

  /// <summary>
  /// Rows enter directories and go up.
  /// </summary>
  [Fact]
  public void Activate_DirectoryAndParent_Navigate()
  {
    // Arrange
    _model.Open();

    // Act + Assert: Into "sub", where only the parent row is.
    _model.Activate(Row("sub"));
    Assert.Equal(Sub, _model.Directory);
    Assert.Equal([new MapsEntry(EnMapsEntryKind.Parent, MapsPanelModel.ParentName)], _model.Entries);

    // Act + Assert: Up twice, to the drive root.
    _model.Activate(Row(MapsPanelModel.ParentName));
    Assert.Equal(Home, _model.Directory);
    _model.Activate(Row(MapsPanelModel.ParentName));
    Assert.Equal(@"C:\", _model.Directory);
  }

  /// <summary>
  /// A file row selects the file in Import; leaving the directory drops the selection.
  /// </summary>
  [Fact]
  public void Activate_FileInImport_SelectsUntilDirectoryChanges()
  {
    // Arrange
    OpenOn(EnMapsTab.Import);
    Assert.False(_model.CanAct);

    // Act + Assert: Selected, the action can be used.
    _model.Activate(Row("b.lilmap"));
    Assert.Equal("b.lilmap", _model.SelectedFile);
    Assert.Equal("b.lilmap", _model.MarkedFile);
    Assert.True(_model.CanAct);

    // Act + Assert: Another directory, no selection.
    _model.Activate(Row("sub"));
    Assert.Null(_model.SelectedFile);
    Assert.False(_model.CanAct);
  }

  /// <summary>
  /// A file row in Export puts its name, without extension, into the name box.
  /// </summary>
  [Fact]
  public void Activate_FileInExport_FillsName()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);

    // Act
    _model.Activate(Row("a.lilmap"));

    // Assert
    Assert.Equal("a", _model.ExportName);
    Assert.Equal("a.lilmap", _model.MarkedFile);
    Assert.Null(_model.SelectedFile);
  }

  /// <summary>
  /// Out-of-range rows are ignored.
  /// </summary>
  [Fact]
  public void Activate_OutOfRange_Ignored()
  {
    // Arrange
    _model.Open();
    int version = _model.Version;

    // Act
    _model.Activate(-1);
    _model.Activate(_model.Entries.Count);

    // Assert
    Assert.Equal(Home, _model.Directory);
    Assert.Equal(version, _model.Version);
  }

  /// <summary>
  /// A typed directory is shown; a missing one leads to its closest existing parent.
  /// </summary>
  [Fact]
  public void CommitDirectory_TypedOrMissing()
  {
    // Arrange
    _model.Open();

    // Act + Assert: Existing.
    _model.CommitDirectory(@"  C:\maps\sub  ", byFocusLoss: false);
    Assert.Equal(Sub, _model.Directory);

    // Act + Assert: Missing leaf.
    _model.CommitDirectory(@"C:\maps\gone", byFocusLoss: false);
    Assert.Equal(Home, _model.Directory);
    Assert.False(_dialog.IsOpen);
  }

  /// <summary>
  /// An unreadable directory is reported and the shown one stays.
  /// </summary>
  [Fact]
  public void CommitDirectory_Unreadable_NoticeAndStays()
  {
    // Arrange
    _model.Open();
    _files.Unreadable.Add(Sub);

    // Act
    _model.CommitDirectory(Sub, byFocusLoss: false);

    // Assert
    Assert.Equal(Home, _model.Directory);
    Assert.True(_dialog.IsOpen);
    Assert.False(_dialog.HasCancel);
    Assert.Contains(Sub, _dialog.Message);
  }

  /// <summary>
  /// Switching tabs reads the directory again, so files added meanwhile appear.
  /// </summary>
  [Fact]
  public void SelectTab_ListsAgain()
  {
    // Arrange
    OpenOn(EnMapsTab.Import);
    _files.Tree[Home].Files.Add("c.lilmap");

    // Act
    _model.SelectTab(EnMapsTab.Export);

    // Assert
    Assert.Equal(EnMapsTab.Export, _model.Tab);
    Assert.Contains(new MapsEntry(EnMapsEntryKind.File, "c.lilmap"), _model.Entries);
  }

  #endregion

  #region Import

  /// <summary>
  /// A successful import reads the chosen file, hands the map over, closes the panel and raises Completed.
  /// </summary>
  [Fact]
  public void Import_Success_HandsOverAndCloses()
  {
    // Arrange
    OpenOn(EnMapsTab.Import);
    _model.Activate(Row("a.lilmap"));

    // Act: Start, then finish on the next update.
    _model.Import();
    Assert.True(_model.IsBusy);
    _model.Update();

    // Assert
    Assert.Equal([@"C:\maps\a.lilmap"], _files.Reads);
    Assert.Equal(@"C:\maps\a.lilmap", Assert.Single(_target.Imports).FilePath);
    Assert.False(_model.IsOpen);
    Assert.False(_model.IsBusy);
    Assert.Equal(1, _completed);
    Assert.False(_dialog.IsOpen);
  }

  /// <summary>
  /// Import is refused with a notice, before reading, while generation blocks it.
  /// </summary>
  [Fact]
  public void Import_Blocked_NoticeWithoutReading()
  {
    // Arrange
    OpenOn(EnMapsTab.Import);
    _model.Activate(Row("a.lilmap"));
    _target.CanImport = false;

    // Act
    _model.Import();
    _model.Update();

    // Assert
    Assert.Empty(_files.Reads);
    Assert.Equal(MapsPanelModel.ImportBlocked, _dialog.Message);
    Assert.True(_model.IsOpen);
  }

  /// <summary>
  /// When generation started while reading, the read map is dropped with a notice.
  /// </summary>
  [Fact]
  public void Import_TargetRefusesAfterRead_NoticeAndStaysOpen()
  {
    // Arrange
    OpenOn(EnMapsTab.Import);
    _model.Activate(Row("a.lilmap"));
    _target.ImportResult = false;

    // Act
    _model.Import();
    _model.Update();

    // Assert
    Assert.Single(_target.Imports);
    Assert.Equal(MapsPanelModel.ImportBlocked, _dialog.Message);
    Assert.True(_model.IsOpen);
    Assert.Equal(0, _completed);
  }

  /// <summary>
  /// Read failures are explained by kind; the panel stays open and nothing is handed over.
  /// </summary>
  /// <param name="kind">Failure kind: "missing", "invalid" or "other".</param>
  /// <param name="expectedTitle">Title of the notice.</param>
  /// <param name="expectedText">Text the notice contains.</param>
  [Theory]
  [InlineData("missing", MapsPanelModel.ProblemTitle, "no longer exists")]
  [InlineData("invalid", MapsPanelModel.InvalidFileTitle, "not a valid map file")]
  [InlineData("other", MapsPanelModel.ProblemTitle, "could not be imported")]
  public void Import_ReadFails_NoticeByKind(string kind, string expectedTitle, string expectedText)
  {
    // Arrange
    OpenOn(EnMapsTab.Import);
    _model.Activate(Row("a.lilmap"));
    _files.ReadFailure = kind switch
    {
      "missing" => new FileNotFoundException("Gone."),
      "invalid" => new InvalidDataException("Bad header."),
      _ => new IOException("Disk error."),
    };

    // Act
    _model.Import();
    _model.Update();

    // Assert: Titled by kind, wide, with the full path in bold.
    Assert.Equal(expectedTitle, _dialog.Title);
    Assert.Contains(expectedText, _dialog.Message);
    Assert.Contains("\n" + DialogMarkup.Bold(@"C:\maps\a.lilmap") + "\n", _dialog.Message);
    Assert.Equal(EnDialogIcon.Warning, _dialog.Icon);
    Assert.Equal(kind == "missing" ? string.Empty : _files.ReadFailure.Message, _dialog.Detail);
    Assert.DoesNotContain(_files.ReadFailure.Message, _dialog.Message);
    Assert.Equal(EnDialogWidth.Wide, _dialog.Width);
    Assert.False(_dialog.HasCancel);
    Assert.Empty(_target.Imports);
    Assert.True(_model.IsOpen);
    Assert.False(_model.IsBusy);
  }

  /// <summary>
  /// While work runs, commands and closing are ignored; afterwards the panel closes normally.
  /// </summary>
  [Fact]
  public void Busy_IgnoresCommandsUntilDone()
  {
    // Arrange: Work that ends only when the test says so.
    var pending = new TaskCompletionSource();
    Action? work = null;
    var model = new MapsPanelModel(_files, () => _world, _target, _dialog, action =>
    {
      work = action;
      return pending.Task;
    });
    model.Restore(new DatMapsSettings { Tab = nameof(EnMapsTab.Import) });
    model.Open();
    model.Activate(model.Entries.ToList().FindIndex(entry => entry.Name == "a.lilmap"));
    model.Import();

    // Act + Assert: Busy; closing, navigating and updating change nothing.
    Assert.True(model.IsBusy);
    Assert.False(model.CanAct);
    Assert.False(model.TryClose());
    model.Activate(0);
    model.Update();
    Assert.Equal(Home, model.Directory);
    Assert.True(model.IsOpen);

    // Act + Assert: The work ends; the update finishes the import.
    work!();
    pending.SetResult();
    model.Update();
    Assert.False(model.IsBusy);
    Assert.False(model.IsOpen);
    Assert.Single(_target.Imports);
  }

  #endregion

  #region Export

  /// <summary>
  /// Export to a new file writes the current world, reports it, closes the panel and raises Completed.
  /// </summary>
  [Fact]
  public void Export_NewFile_WritesAndCloses()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);
    _model.ExportName = " new.lilmap ";

    // Act
    _model.Export();
    _model.Update();

    // Assert
    (string path, LilWorld world) = Assert.Single(_files.Writes);
    Assert.Equal(@"C:\maps\new.lilmap", path);
    Assert.Same(_world, world);
    Assert.Equal([path], _target.Exports);
    Assert.False(_model.IsOpen);
    Assert.Equal(1, _completed);
  }

  /// <summary>
  /// Export over an existing file asks first; cancelling writes nothing, confirming writes.
  /// </summary>
  [Fact]
  public void Export_ExistingFile_AsksBeforeOverwrite()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "a";

    // Act + Assert: Asked, nothing written; cancelled.
    _model.Export();
    Assert.True(_dialog.IsOpen);
    Assert.True(_dialog.HasCancel);
    Assert.Equal(MapsPanelModel.OverwriteTitle, _dialog.Title);
    _dialog.Cancel();
    _model.Update();
    Assert.Empty(_files.Writes);
    Assert.True(_model.IsOpen);

    // Act + Assert: Asked again and confirmed: written.
    _model.Export();
    _dialog.Confirm();
    _model.Update();
    Assert.Equal(@"C:\maps\a.lilmap", Assert.Single(_files.Writes).Path);
    Assert.False(_model.IsOpen);
  }

  /// <summary>
  /// Without a current world, export shows a notice and writes nothing.
  /// </summary>
  [Fact]
  public void Export_NoWorld_Notice()
  {
    // Arrange
    _world = null;
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "new";

    // Act
    _model.Export();

    // Assert: An information notice titled "Missing map".
    Assert.Equal(MapsPanelModel.NoMapTitle, _dialog.Title);
    Assert.Equal(MapsPanelModel.NoMapToExport, _dialog.Message);
    Assert.Equal(EnDialogIcon.Information, _dialog.Icon);
    Assert.Empty(_files.Writes);
  }

  /// <summary>
  /// A blank name disables the action; a reserved one is refused with a notice.
  /// </summary>
  [Fact]
  public void Export_BadName_DisabledOrNotice()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);

    // Act + Assert: Blank (also a bare extension) cannot be used.
    _model.ExportName = "  .lilmap ";
    Assert.False(_model.CanAct);

    // Act + Assert: Reserved name.
    _model.ExportName = "con";
    Assert.True(_model.CanAct);
    _model.Export();
    Assert.True(_dialog.IsOpen);
    Assert.Contains("reserved", _dialog.Message);
    Assert.Empty(_files.Writes);
  }

  /// <summary>
  /// A failed write shows a notice with the path; the panel stays open.
  /// </summary>
  [Fact]
  public void Export_WriteFails_Notice()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "new";
    _files.WriteFailure = new UnauthorizedAccessException("Denied.");

    // Act
    _model.Export();
    _model.Update();

    // Assert
    Assert.Contains(@"C:\maps\new.lilmap", _dialog.Message);
    Assert.Empty(_target.Exports);
    Assert.True(_model.IsOpen);
  }

  /// <summary>
  /// A missing directory replaced when the box lost focus is reported once before the next export, which then writes.
  /// </summary>
  [Fact]
  public void Export_AfterCorrectionByFocusLoss_ReportedOnce()
  {
    // Arrange: A missing directory left by clicking elsewhere.
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "new";
    _model.CommitDirectory(@"C:\maps\typo", byFocusLoss: true);

    // Act + Assert: The first export only reports the shown directory.
    _model.Export();
    Assert.Contains(@"C:\maps\typo", _dialog.Message);
    Assert.Contains(Home, _dialog.Message);
    Assert.Empty(_files.Writes);
    _dialog.Confirm();

    // Act + Assert: The second export writes there.
    _model.Export();
    _model.Update();
    Assert.Equal(@"C:\maps\new.lilmap", Assert.Single(_files.Writes).Path);
  }

  /// <summary>
  /// A correct directory entered after a replaced one makes the report outdated, so the export goes on at once (BUG-04).
  /// It may be another directory, or the shown one confirmed with Enter.
  /// </summary>
  /// <param name="directory">Directory entered second.</param>
  /// <param name="byFocusLoss">Whether it was entered by leaving the box.</param>
  [Theory]
  [InlineData(Sub, false)]
  [InlineData(Sub, true)]
  [InlineData(Home, false)]
  public void Export_CorrectDirectoryAfterCorrection_NotReported(string directory, bool byFocusLoss)
  {
    // Arrange: A missing directory left by clicking elsewhere, then a correct one.
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "new";
    _model.CommitDirectory(@"C:\maps\typo", byFocusLoss: true);
    _model.CommitDirectory(directory, byFocusLoss);

    // Act
    _model.Export();
    _model.Update();

    // Assert: Written to the entered directory, nothing reported.
    Assert.False(_dialog.IsOpen);
    Assert.Equal(Path.Combine(directory, "new.lilmap"), Assert.Single(_files.Writes).Path);
  }

  /// <summary>
  /// Leaving the box without a change does not count as entering a directory: the replacement is still reported.
  /// </summary>
  [Fact]
  public void Export_BoxLeftUnchangedAfterCorrection_StillReported()
  {
    // Arrange: A missing directory left by clicking elsewhere; the box then shows the replacement and is left again.
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "new";
    _model.CommitDirectory(@"C:\maps\typo", byFocusLoss: true);
    _model.CommitDirectory(Home, byFocusLoss: true);

    // Act
    _model.Export();

    // Assert
    Assert.Contains(@"C:\maps\typo", _dialog.Message);
    Assert.Empty(_files.Writes);
  }

  /// <summary>
  /// A replacement made on Enter is seen by the user, so the export goes on at once.
  /// </summary>
  [Fact]
  public void Export_AfterCorrectionByEnter_NotReported()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "new";
    _model.CommitDirectory(@"C:\maps\typo", byFocusLoss: false);

    // Act
    _model.Export();
    _model.Update();

    // Assert
    Assert.Single(_files.Writes);
  }

  #endregion

  #region Settings

  /// <summary>
  /// The tab and directory are kept when the panel closes and captured for saving.
  /// </summary>
  [Fact]
  public void Capture_AfterClose_KeepsTabAndDirectory()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);
    _model.Activate(Row("sub"));

    // Act
    Assert.True(_model.TryClose());
    DatMapsSettings settings = _model.Capture();
    _model.Open();

    // Assert
    Assert.Equal(new DatMapsSettings { Tab = "Export", Directory = Sub }, settings);
    Assert.Equal(EnMapsTab.Export, _model.Tab);
    Assert.Equal(Sub, _model.Directory);
  }

  /// <summary>
  /// An unknown or missing saved tab means Import; case is ignored.
  /// </summary>
  /// <param name="tab">Saved tab.</param>
  /// <param name="expected">Restored tab.</param>
  [Theory]
  [InlineData(null, EnMapsTab.Import)]
  [InlineData("nonsense", EnMapsTab.Import)]
  [InlineData(" export ", EnMapsTab.Export)]
  public void Restore_Tab(string? tab, EnMapsTab expected)
  {
    // Act
    _model.Restore(new DatMapsSettings { Tab = tab });

    // Assert
    Assert.Equal(expected, _model.Tab);
  }

  #endregion
}
