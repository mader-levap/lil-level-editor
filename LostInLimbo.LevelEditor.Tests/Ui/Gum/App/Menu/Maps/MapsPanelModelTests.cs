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

    /// <summary>Directories listed, in order.</summary>
    public List<string> Listed { get; } = [];

    /// <summary>Failure of an unexpected kind thrown by <see cref="Resolve"/>; null to succeed.</summary>
    public Exception? ResolveFailure { get; set; }

    /// <summary>Paths read, in order.</summary>
    public List<string> Reads { get; } = [];

    /// <summary>Paths and worlds written, in order.</summary>
    public List<(string Path, LilWorld World)> Writes { get; } = [];

    /// <inheritdoc />
    public string DefaultDirectory => Home;

    /// <inheritdoc />
    public MapDirectoryResolution Resolve(string? text)
    {
      if (ResolveFailure != null) throw ResolveFailure;
      return MapDirectoryResolver.Resolve(text, Home, Tree.ContainsKey);
    }

    /// <inheritdoc />
    public MapDirectoryListing List(string directory)
    {
      Listed.Add(directory);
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
    public event EventHandler<ImportedMap>? Imported;

    /// <inheritdoc />
    public bool CanImport { get; set; } = true;

    /// <summary>Result of <see cref="Import"/>.</summary>
    public bool ImportResult { get; set; } = true;

    /// <summary>Maps given to <see cref="Import"/>, in order.</summary>
    public List<ImportedMap> Imports { get; } = [];

    /// <summary>Maps given to <see cref="Restore"/>, in order.</summary>
    public List<ImportedMap> Restored { get; } = [];

    /// <summary>Exported paths, in order.</summary>
    public List<string> Exports { get; } = [];

    /// <inheritdoc />
    public bool Import(ImportedMap map)
    {
      Imports.Add(map);
      if (ImportResult) Imported?.Invoke(this, map);
      return ImportResult;
    }

    /// <inheritdoc />
    public bool Restore(ImportedMap map)
    {
      Restored.Add(map);
      return ImportResult;
    }

    /// <inheritdoc />
    public void ReportExport(string filePath) => Exports.Add(filePath);
  }

  /// <summary>
  /// Clock that moves only when the test says so.
  /// </summary>
  private sealed class FakeTime : TimeProvider
  {
    /// <summary>Time since the start of the test.</summary>
    private TimeSpan _elapsed;

    /// <inheritdoc />
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc />
    public override long GetTimestamp() => _elapsed.Ticks;

    /// <summary>
    /// Moves the clock.
    /// </summary>
    /// <param name="time">Time that passes.</param>
    public void Advance(TimeSpan time) => _elapsed += time;
  }

  /// <summary>
  /// Background work that runs only when the test says so, in any order.
  /// </summary>
  private sealed class ManualWork
  {
    /// <summary>Work started and not yet run, oldest first.</summary>
    private readonly List<(Action Work, TaskCompletionSource Done)> _waiting = [];

    /// <summary>Number of started pieces of work that have not run yet.</summary>
    public int Count => _waiting.Count;

    /// <summary>
    /// Takes work, as <see cref="Task.Run(Action)"/> would.
    /// </summary>
    /// <param name="work">Work.</param>
    /// <returns>Task that ends in <see cref="Finish"/>.</returns>
    public Task Start(Action work)
    {
      var done = new TaskCompletionSource();
      _waiting.Add((work, done));
      return done.Task;
    }

    /// <summary>
    /// Runs one piece of work to its end.
    /// </summary>
    /// <param name="index">Index among the waiting ones, oldest first.</param>
    public void Finish(int index = 0)
    {
      (Action work, TaskCompletionSource done) = _waiting[index];
      _waiting.RemoveAt(index);
      try
      {
        work();
        done.SetResult();
      }
      catch (Exception exception)
      {
        done.SetException(exception);
      }
    }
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
  /// Creates a model whose background work waits until the test runs it, with a clock moved by the test.
  /// </summary>
  /// <param name="tab">Tab to open on.</param>
  /// <param name="directory">Saved directory; null for the default.</param>
  /// <returns>Model (not opened), its work and its clock.</returns>
  private (MapsPanelModel Model, ManualWork Work, FakeTime Time) CreateWaiting(EnMapsTab tab, string? directory = null)
  {
    var work = new ManualWork();
    var time = new FakeTime();
    var model = new MapsPanelModel(_files, () => _world, _target, _dialog, work.Start, time);
    model.Restore(new DatMapsSettings { Tab = tab.ToString(), Directory = directory });
    return (model, work, time);
  }

  /// <summary>
  /// Runs one piece of background work and lets the model take its result.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="work">Its work.</param>
  /// <param name="index">Index among the waiting pieces, oldest first.</param>
  private static void Finish(MapsPanelModel model, ManualWork work, int index = 0)
  {
    work.Finish(index);
    model.Update();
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

    // Assert: Open on the default directory, its rows in order, and no notice.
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

    // Assert: Only the subdirectory.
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

    // Assert: The closest directory that exists, and no notice.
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

    // Assert: The name is filled in and the row marked; no file is chosen for an import.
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

    // Assert: Nothing changed.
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

    // Assert: The directory stays, and the notice names the unreadable one.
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

    // Assert: The other tab, with the added file.
    Assert.Equal(EnMapsTab.Export, _model.Tab);
    Assert.Contains(new MapsEntry(EnMapsEntryKind.File, "c.lilmap"), _model.Entries);
  }

  #endregion

  #region Slow directories

  /// <summary>
  /// Opening does not touch the files itself, as a directory on a computer that does not answer would freeze the editor; the
  /// directory appears when the background work is done.
  /// </summary>
  [Fact]
  public void Open_FilesReadInBackground()
  {
    // Arrange
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Import, Sub);

    // Act + Assert: Open at once, nothing listed yet; the box shows what is being opened.
    model.Open();
    model.Update();
    Assert.True(model.IsOpen);
    Assert.True(model.IsBrowsing);
    Assert.Empty(_files.Listed);
    Assert.Empty(model.Entries);
    Assert.Equal(Sub, model.DirectoryText);

    // Act + Assert: The work is done.
    Finish(model, work);
    Assert.False(model.IsBrowsing);
    Assert.Equal(Sub, model.Directory);
    Assert.Equal([new MapsEntry(EnMapsEntryKind.Parent, MapsPanelModel.ParentName)], model.Entries);
  }

  /// <summary>
  /// The rows stay for a short time, so fast directories do not flicker; then one row tells what is being opened. That row
  /// does nothing, and the action cannot be used.
  /// </summary>
  [Fact]
  public void Browsing_Slow_ShowsMessageRow()
  {
    // Arrange: Home is shown, "sub" is being opened.
    (MapsPanelModel model, ManualWork work, FakeTime time) = CreateWaiting(EnMapsTab.Export);
    model.Open();
    Finish(model, work);
    IReadOnlyList<MapsEntry> rows = model.Entries;
    model.ExportName = "new";
    model.CommitDirectory(Sub, byFocusLoss: false);

    // Act + Assert: Just before the limit nothing changed.
    time.Advance(MapsPanelModel.MessageDelay - TimeSpan.FromMilliseconds(1));
    model.Update();
    Assert.Same(rows, model.Entries);
    Assert.True(model.CanAct);

    // Act + Assert: At the limit the message replaces the rows.
    time.Advance(TimeSpan.FromMilliseconds(1));
    int version = model.Version;
    model.Update();
    MapsEntry message = Assert.Single(model.Entries);
    Assert.Equal(EnMapsEntryKind.Message, message.Kind);
    Assert.Contains(Sub, message.Text);
    Assert.NotEqual(version, model.Version);
    Assert.False(model.CanAct);

    // Act + Assert: A click on it starts nothing.
    model.Activate(0);
    Assert.Equal(1, work.Count);

    // Act + Assert: The directory replaces the message.
    Finish(model, work);
    Assert.Equal(Sub, model.Directory);
    Assert.DoesNotContain(model.Entries, entry => entry.Kind == EnMapsEntryKind.Message);
  }

  /// <summary>
  /// The panel can be closed while a directory is being opened; the late result changes nothing, also after reopening.
  /// </summary>
  [Fact]
  public void TryClose_WhileBrowsing_LateResultIgnored()
  {
    // Arrange: Home is shown, "sub" is being opened.
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Import);
    model.Open();
    Finish(model, work);
    model.CommitDirectory(Sub, byFocusLoss: false);

    // Act + Assert: Closed; the directory shown before is kept.
    Assert.True(model.TryClose());
    Assert.False(model.IsBrowsing);
    model.Open();
    Finish(model, work); // the late result of "sub"
    Assert.True(model.IsBrowsing);
    Assert.Equal(Home, model.Directory);

    // Act + Assert: The result of reopening counts.
    Finish(model, work);
    Assert.Equal(Home, model.Directory);
    Assert.False(model.IsBrowsing);
  }

  /// <summary>
  /// A directory entered while another one is being opened wins, whichever ends first.
  /// </summary>
  /// <param name="firstIndex">Which of the two pieces of work ends first.</param>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public void CommitDirectory_WhileBrowsing_LastOneWins(int firstIndex)
  {
    // Arrange: The saved directory does not answer.
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Import, @"C:\");
    model.Open();

    // Act
    model.CommitDirectory(Sub, byFocusLoss: false);
    Assert.Equal(Sub, model.DirectoryText);
    Finish(model, work, firstIndex);
    Finish(model, work);

    // Assert: The directory entered last.
    Assert.Equal(Sub, model.Directory);
    Assert.False(model.IsBrowsing);
  }

  /// <summary>
  /// Leaving the box, which shows the directory being opened, does not start opening it again.
  /// </summary>
  [Fact]
  public void CommitDirectory_SameWhileBrowsing_NotStartedAgain()
  {
    // Arrange
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Import);
    model.Open();
    model.CommitDirectory(Sub, byFocusLoss: false);
    int started = work.Count;

    // Act
    model.CommitDirectory(model.DirectoryText, byFocusLoss: true);

    // Assert: No further work.
    Assert.Equal(started, work.Count);
  }

  /// <summary>
  /// Export clicked while the just typed directory is being opened waits for it: it writes there, or reports the directory
  /// that replaces it.
  /// </summary>
  /// <param name="typed">Typed directory.</param>
  /// <param name="isReported">Whether it does not exist, so nothing may be written.</param>
  [Theory]
  [InlineData(Sub, false)]
  [InlineData(@"C:\maps\typo", true)]
  public void Export_WhileBrowsing_WaitsForDirectory(string typed, bool isReported)
  {
    // Arrange: A directory typed and left by clicking Export.
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Export);
    model.Open();
    Finish(model, work);
    model.ExportName = "new";
    model.CommitDirectory(typed, byFocusLoss: true);

    // Act: The click comes before the directory is open.
    model.Export();
    Assert.False(_dialog.IsOpen);
    while (work.Count > 0) Finish(model, work);

    // Assert: A replaced directory is reported and nothing written; otherwise the file is written to the typed one.
    if (isReported)
    {
      Assert.Contains(typed, _dialog.Message);
      Assert.Empty(_files.Writes);
    }
    else Assert.Equal(Path.Combine(typed, "new.lilmap"), Assert.Single(_files.Writes).Path);
  }

  /// <summary>
  /// An Export click waiting for a directory is forgotten when the user does something else.
  /// </summary>
  /// <param name="action">What the user does.</param>
  [Theory]
  [InlineData("close")]
  [InlineData("tab")]
  [InlineData("directory")]
  public void Export_WhileBrowsing_ForgottenAfterOtherAction(string action)
  {
    // Arrange: Export clicked while "sub" is being opened.
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Export);
    model.Open();
    Finish(model, work);
    model.ExportName = "new";
    model.CommitDirectory(Sub, byFocusLoss: true);
    model.Export();

    // Act
    switch (action)
    {
      case "close":
        model.TryClose();
        model.Open();
        break;
      case "tab":
        model.SelectTab(EnMapsTab.Import);
        model.SelectTab(EnMapsTab.Export);
        break;
      default:
        model.CommitDirectory(@"C:\", byFocusLoss: false);
        break;
    }
    while (work.Count > 0) Finish(model, work);

    // Assert: Nothing written, and the panel can be used.
    Assert.Empty(_files.Writes);
    Assert.True(model.IsOpen);
    Assert.False(model.IsBusy);
  }

  /// <summary>
  /// The tab can be switched while a directory is being opened; both tabs share it.
  /// </summary>
  [Fact]
  public void SelectTab_WhileBrowsing_KeepsOpeningDirectory()
  {
    // Arrange
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Import, Sub);
    model.Open();

    // Act
    model.SelectTab(EnMapsTab.Export);
    Assert.Equal(1, work.Count);
    Finish(model, work);

    // Assert: The other tab, with the directory.
    Assert.Equal(EnMapsTab.Export, model.Tab);
    Assert.Equal(Sub, model.Directory);
  }

  /// <summary>
  /// A slow directory that cannot be read: the rows shown before come back, with one notice.
  /// </summary>
  [Fact]
  public void Browsing_SlowAndUnreadable_RowsComeBack()
  {
    // Arrange: The message is shown.
    (MapsPanelModel model, ManualWork work, FakeTime time) = CreateWaiting(EnMapsTab.Import);
    model.Open();
    Finish(model, work);
    MapsEntry[] rows = model.Entries.ToArray();
    _files.Unreadable.Add(Sub);
    model.CommitDirectory(Sub, byFocusLoss: false);
    time.Advance(MapsPanelModel.MessageDelay);
    model.Update();

    // Act
    Finish(model, work);

    // Assert: The rows and the directory shown before, and a notice that names the unreadable one.
    Assert.Equal(rows, model.Entries);
    Assert.Equal(Home, model.DirectoryText);
    Assert.Contains(Sub, _dialog.Message);
  }

  /// <summary>
  /// A slow directory opened first and canceled leaves no message row behind.
  /// </summary>
  [Fact]
  public void TryClose_WhileMessageShown_MessageGone()
  {
    // Arrange
    (MapsPanelModel model, _, FakeTime time) = CreateWaiting(EnMapsTab.Import, Sub);
    model.Open();
    time.Advance(MapsPanelModel.MessageDelay);
    model.Update();
    Assert.Single(model.Entries);

    // Act
    model.TryClose();

    // Assert: Nothing shown, and the saved directory is still the one to open next time.
    Assert.Empty(model.Entries);
    Assert.Equal(Sub, model.Capture().Directory);
  }

  /// <summary>
  /// An unexpected failure while looking for a directory becomes a notice instead of ending the application.
  /// </summary>
  [Fact]
  public void Browsing_UnexpectedFailure_Notice()
  {
    // Arrange
    _model.Open();
    _files.ResolveFailure = new InvalidOperationException("Unexpected.");

    // Act
    _model.CommitDirectory(Sub, byFocusLoss: false);

    // Assert: The directory stays, and the notice gives the reason.
    Assert.Equal(Home, _model.Directory);
    Assert.True(_dialog.IsOpen);
    Assert.Equal("Unexpected.", _dialog.Detail);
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

    // Assert: The chosen file read once and handed over; the panel closed, without a notice.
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

    // Assert: Nothing read; the notice says why, and the panel stays open.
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

    // Assert: The map was offered, the notice says why it was refused, and the panel stays open.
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
  /// While work runs, commands and closing are ignored; afterward the panel closes normally.
  /// </summary>
  [Fact]
  public void Busy_IgnoresCommandsUntilDone()
  {
    // Arrange: Work that ends only when the test says so; the directory is already shown.
    (MapsPanelModel model, ManualWork work, _) = CreateWaiting(EnMapsTab.Import);
    model.Open();
    Finish(model, work);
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
    Finish(model, work);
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

    // Assert: The world shown is written once and reported; the panel closed.
    (string path, LilWorld world) = Assert.Single(_files.Writes);
    Assert.Equal(@"C:\maps\new.lilmap", path);
    Assert.Same(_world, world);
    Assert.Equal([path], _target.Exports);
    Assert.False(_model.IsOpen);
    Assert.Equal(1, _completed);
  }

  /// <summary>
  /// Export over an existing file asks first; canceling writes nothing, confirming writes.
  /// </summary>
  [Fact]
  public void Export_ExistingFile_AsksBeforeOverwrite()
  {
    // Arrange
    OpenOn(EnMapsTab.Export);
    _model.ExportName = "a";

    // Act + Assert: Asked, nothing written; canceled.
    _model.Export();
    Assert.True(_dialog.IsOpen);
    Assert.True(_dialog.HasCancel);
    Assert.Equal(MapsPanelModel.OverwriteTitle, _dialog.Title);
    _dialog.Cancel();
    _model.Update();
    Assert.Empty(_files.Writes);
    Assert.True(_model.IsOpen);

    // Act + Assert: Asked again and confirmed: written; the update takes the result and closes the panel.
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

    // Assert: The notice names the file, nothing is reported as exported, and the panel stays open.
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
  /// A correct directory entered after a replaced one makes the report outdated, so the export goes on at once. It may be
  /// another directory, or the shown one confirmed with Enter.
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

    // Assert: The notice names the missing directory; nothing written.
    Assert.Contains(@"C:\maps\typo", _dialog.Message);
    Assert.Empty(_files.Writes);
  }

  /// <summary>
  /// An emptied box left by clicking elsewhere leads to the default directory; that is reported before exporting there.
  /// </summary>
  [Fact]
  public void Export_AfterBoxEmptied_Reported()
  {
    // Arrange: Another directory is shown, then the box is emptied.
    OpenOn(EnMapsTab.Export);
    _model.Activate(Row("sub"));
    _model.ExportName = "new";
    _model.CommitDirectory("  ", byFocusLoss: true);

    // Act
    _model.Export();
    _model.Update();

    // Assert: The notice names the default directory; nothing written.
    Assert.Equal(Home, _model.Directory);
    Assert.True(_dialog.IsOpen);
    Assert.Contains(Home, _dialog.Message);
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

    // Assert: Written at once.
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

    // Assert: Saved, and the same after reopening.
    Assert.Equal(new DatMapsSettings { Tab = "Export", Directory = Sub }, settings);
    Assert.Equal(EnMapsTab.Export, _model.Tab);
    Assert.Equal(Sub, _model.Directory);
  }

  /// <summary>
  /// The map imported last in an earlier session is chosen when the panel opens, ready to be imported again.
  /// </summary>
  [Fact]
  public void Open_LastImportedFileListed_Chosen()
  {
    // Arrange: Saved in other letter case, which means the same file.
    _model.Restore(new DatMapsSettings { LastImportedFile = @"C:\MAPS\B.lilmap" });

    // Act
    _model.Open();

    // Assert: Chosen under its listed name; opening alone reads no map.
    Assert.Equal("b.lilmap", _model.SelectedFile);
    Assert.Equal("b.lilmap", _model.MarkedFile);
    Assert.True(_model.CanAct);
    Assert.Empty(_files.Reads);
  }

  /// <summary>
  /// Without a usable last map nothing is chosen, and nothing is reported.
  /// </summary>
  /// <param name="lastImportedFile">Saved path.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(@"C:\maps\deleted.lilmap")]
  [InlineData(@"D:\gone\a.lilmap")] // a file of the same name is listed, but it is another one
  [InlineData("a.lilmap")] // not a full path
  [InlineData("<|>\0")] // not a path at all
  public void Open_LastImportedFileUnusable_DoesNothing(string? lastImportedFile)
  {
    // Arrange
    _model.Restore(new DatMapsSettings { LastImportedFile = lastImportedFile });

    // Act
    _model.Open();

    // Assert: The directory is shown as usual, without a chosen file or a notice.
    Assert.Equal(Home, _model.Directory);
    Assert.Null(_model.SelectedFile);
    Assert.False(_model.CanAct);
    Assert.False(_dialog.IsOpen);
  }

  /// <summary>
  /// Opening the panel again keeps a file chosen meanwhile instead of going back to the map imported last.
  /// </summary>
  [Fact]
  public void Open_OtherFileChosen_KeepsIt()
  {
    // Arrange: The last map is offered, the user picks another one and closes the panel.
    _model.Restore(new DatMapsSettings { LastImportedFile = @"C:\maps\b.lilmap" });
    _model.Open();
    _model.Activate(Row("a.lilmap"));
    Assert.True(_model.TryClose());

    // Act
    _model.Open();

    // Assert: The user's choice.
    Assert.Equal("a.lilmap", _model.SelectedFile);
  }

  /// <summary>
  /// Opened on the Export tab, the map imported last does not touch the export name, but is chosen in the Import tab.
  /// </summary>
  [Fact]
  public void Open_LastImportedFileOnExportTab_ChosenOnlyInImport()
  {
    // Arrange
    _model.Restore(new DatMapsSettings { Tab = "Export", LastImportedFile = @"C:\maps\b.lilmap" });

    // Act
    _model.Open();

    // Assert: Export starts empty as always; Import has the file.
    Assert.Equal(string.Empty, _model.ExportName);
    Assert.Null(_model.MarkedFile);
    _model.SelectTab(EnMapsTab.Import);
    Assert.Equal("b.lilmap", _model.MarkedFile);
  }

  /// <summary>
  /// A successful import is remembered for the next session.
  /// </summary>
  [Fact]
  public void Capture_AfterImport_HasFile()
  {
    // Arrange
    OpenOn(EnMapsTab.Import);
    _model.Activate(Row("a.lilmap"));

    // Act
    _model.Import();
    _model.Update();

    // Assert: Full path.
    Assert.Equal(@"C:\maps\a.lilmap", _model.Capture().LastImportedFile);
  }

  /// <summary>
  /// An import by a tool, which goes past the panel, is remembered as well and offered when the panel opens.
  /// </summary>
  [Fact]
  public void Capture_AfterToolImport_HasFile()
  {
    // Act
    _target.Import(new ImportedMap(@"C:\maps\b.lilmap", new LilWorld(), [], null));
    _model.Open();

    // Assert
    Assert.Equal(@"C:\maps\b.lilmap", _model.Capture().LastImportedFile);
    Assert.Equal("b.lilmap", _model.SelectedFile);
  }

  /// <summary>
  /// An import that fails or is refused leaves the remembered map as it was.
  /// </summary>
  /// <param name="readFails">Whether reading fails; otherwise generation refuses the read map.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Capture_AfterFailedImport_KeepsEarlierFile(bool readFails)
  {
    // Arrange
    _model.Restore(new DatMapsSettings { LastImportedFile = @"C:\maps\b.lilmap" });
    _model.Open();
    _model.Activate(Row("a.lilmap"));
    if (readFails) _files.ReadFailure = new InvalidDataException("Broken.");
    else _target.ImportResult = false;

    // Act
    _model.Import();
    _model.Update();

    // Assert: The import was tried; the earlier map is still the last one.
    Assert.Single(_files.Reads);
    Assert.Equal(@"C:\maps\b.lilmap", _model.Capture().LastImportedFile);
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

    // Assert: The expected tab.
    Assert.Equal(expected, _model.Tab);
  }

  #endregion

  #region Startup

  /// <summary>
  /// Creates a model with a remembered map and no current one, whose reading waits until the test runs it.
  /// </summary>
  /// <param name="lastImportedFile">Remembered path.</param>
  /// <returns>Model that started loading, and its work.</returns>
  private (MapsPanelModel Model, ManualWork Work) CreateLoading(string? lastImportedFile = @"C:\maps\a.lilmap")
  {
    _world = null;
    var work = new ManualWork();
    var model = new MapsPanelModel(_files, () => _world, _target, _dialog, work.Start);
    model.Restore(new DatMapsSettings { LastImportedFile = lastImportedFile });
    model.LoadLastImported();
    return (model, work);
  }

  /// <summary>
  /// The map imported last is read in the background and shown as the map of the last session; the panel stays closed.
  /// </summary>
  [Fact]
  public void LoadLastImported_Readable_Shown()
  {
    // Arrange
    (MapsPanelModel model, ManualWork work) = CreateLoading();
    model.Update();
    Assert.Empty(_target.Restored); // still being read

    // Act
    Finish(model, work);
    model.Update();

    // Assert: Restored once (not imported, which would move the camera), still remembered, nothing reported.
    Assert.Equal(@"C:\maps\a.lilmap", Assert.Single(_target.Restored).FilePath);
    Assert.Empty(_target.Imports);
    Assert.False(model.IsOpen);
    Assert.False(_dialog.IsOpen);
    Assert.Equal(@"C:\maps\a.lilmap", model.Capture().LastImportedFile);
  }

  /// <summary>
  /// Without a remembered map nothing is read or reported.
  /// </summary>
  /// <param name="lastImportedFile">Saved path.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public void LoadLastImported_NoneRemembered_DoesNothing(string? lastImportedFile)
  {
    // Act
    (MapsPanelModel model, ManualWork work) = CreateLoading(lastImportedFile);
    model.Update();

    // Assert: No work, no notice.
    Assert.Equal(0, work.Count);
    Assert.Empty(_target.Restored);
    Assert.False(_dialog.IsOpen);
  }

  /// <summary>Failures of reading a map: missing file, missing directory, malformed file, no access.</summary>
  public static TheoryData<Exception, string> ReadFailures => new()
  {
    { new FileNotFoundException("Gone."), "no longer exists" },
    { new DirectoryNotFoundException("Gone."), "no longer exists" },
    { new InvalidDataException("Broken."), "is not a valid map file" },
    { new UnauthorizedAccessException("Denied."), "could not be imported" },
  };

  /// <summary>
  /// A map that can't be loaded is reported once with its path and reason, and forgotten so the next start doesn't try it.
  /// </summary>
  /// <param name="failure">Failure of reading.</param>
  /// <param name="expected">Part of the notice that tells what is wrong.</param>
  [Theory]
  [MemberData(nameof(ReadFailures))]
  public void LoadLastImported_Unreadable_ReportedAndForgotten(Exception failure, string expected)
  {
    // Arrange: What would be saved is captured when the model asks for it.
    _files.ReadFailure = failure;
    (MapsPanelModel model, ManualWork work) = CreateLoading();
    var saved = new List<DatMapsSettings>();
    model.LastImportedForgotten += (_, _) => saved.Add(model.Capture());

    // Act
    Finish(model, work);

    // Assert: A notice about this file; saved without it.
    Assert.True(_dialog.IsOpen);
    Assert.False(_dialog.HasCancel);
    Assert.Contains("a.lilmap", _dialog.Message);
    Assert.Contains(expected, _dialog.Message);
    Assert.Null(Assert.Single(saved).LastImportedFile);
    Assert.Empty(_target.Restored);

    // Assert: Told only once, and the panel doesn't offer the file.
    _dialog.Confirm();
    model.Update();
    Assert.False(_dialog.IsOpen);
    model.Open();
    Finish(model, work);
    Assert.Null(model.SelectedFile);
  }

  /// <summary>
  /// The notice waits until an open dialog (the one about the settings file) is closed, instead of replacing it.
  /// </summary>
  [Fact]
  public void LoadLastImported_UnreadableWhileDialogOpen_NoticeWaits()
  {
    // Arrange
    _files.ReadFailure = new FileNotFoundException("Gone.");
    (MapsPanelModel model, ManualWork work) = CreateLoading();
    _dialog.OpenNotice("Settings", "Some settings were reset.");

    // Act
    Finish(model, work);

    // Assert: The other notice stays; forgotten already.
    Assert.Equal("Settings", _dialog.Title);
    Assert.Null(model.Capture().LastImportedFile);

    // Assert: Shown once that is closed.
    _dialog.Confirm();
    model.Update();
    Assert.Contains("a.lilmap", _dialog.Message);
  }

  /// <summary>
  /// A map the user got or started while the last one was still being read is not replaced; the last one stays remembered.
  /// </summary>
  /// <param name="hasWorld">Whether there is another map already; otherwise a run refuses the import.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void LoadLastImported_OtherMapMeanwhile_NotReplaced(bool hasWorld)
  {
    // Arrange
    (MapsPanelModel model, ManualWork work) = CreateLoading();
    if (hasWorld) _world = new LilWorld();
    else _target.ImportResult = false;

    // Act
    Finish(model, work);

    // Assert: Not even offered over another map; no notice, because nothing is wrong with the file.
    Assert.Equal(hasWorld ? 0 : 1, _target.Restored.Count);
    Assert.False(_dialog.IsOpen);
    Assert.Equal(@"C:\maps\a.lilmap", model.Capture().LastImportedFile);
  }

  /// <summary>
  /// A map imported while the last one was still being read is the one for the next start; the last one is of no interest
  /// anymore, so its failure isn't reported either.
  /// </summary>
  [Fact]
  public void LoadLastImported_UnreadableAfterOtherImport_Ignored()
  {
    // Arrange: The first work (reading a.lilmap) waits while b.lilmap is imported.
    (MapsPanelModel model, ManualWork work) = CreateLoading();
    model.Open();
    Finish(model, work, 1);
    model.Activate(model.Entries.ToList().FindIndex(entry => entry.Name == "b.lilmap"));
    model.Import();
    Finish(model, work, 1);
    Assert.Single(_target.Imports);
    _files.ReadFailure = new FileNotFoundException("Gone.");

    // Act
    Finish(model, work);

    // Assert: No notice; the newer map stays remembered.
    Assert.False(_dialog.IsOpen);
    Assert.Equal(@"C:\maps\b.lilmap", model.Capture().LastImportedFile);
  }

  #endregion
}
