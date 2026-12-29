using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelGen.Data.Result;
using Stride.Core.Diagnostics;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Maps;

/// <summary>Kind of a row of the directory view.</summary>
public enum EnMapsEntryKind
{
  /// <summary>The directory above (<c>..</c>).</summary>
  Parent,

  /// <summary>A subdirectory.</summary>
  Directory,

  /// <summary>A map file.</summary>
  File,

  /// <summary>Not an entry: tells that a slow directory is being opened. Shown alone; clicking it does nothing.</summary>
  Message,
}

/// <summary>
/// One row of the directory view.
/// </summary>
/// <param name="Kind">What the row stands for.</param>
/// <param name="Name">Directory or file name; <c>..</c> for the parent; the text of a message.</param>
public sealed record MapsEntry(EnMapsEntryKind Kind, string Name)
{
  /// <summary>Text of the row: directories end with a separator, so they stand out from files.</summary>
  public string Text => Kind == EnMapsEntryKind.Directory ? Name + Path.DirectorySeparatorChar : Name;
}

/// <summary>
/// State and rules of the Maps panel: tab, directory, its listing, the chosen file and the import and export commands.
/// Gum-free, so it is unit-testable; <see cref="GumMapsPanel"/> only shows it and forwards input.
/// </summary>
/// <remarks>
/// <para>
/// The directory is shared by both tabs. Problems are shown as notices in the confirmation dialog, never thrown; the
/// panel then stays open and the current map is kept.
/// </para>
/// <para>
/// All file access runs on a worker, because a path on a computer that does not answer blocks for almost half a minute;
/// <see cref="Update"/> takes the results on the game thread. While an import or export runs (<see cref="IsBusy"/>), every
/// command is ignored. While a directory is being opened (<see cref="IsBrowsing"/>), the panel can be closed, another
/// directory can be entered (only the last one counts) and the tab can be switched; an import or export waits for it.
/// </para>
/// <para>
/// The map imported last is loaded once at startup (<see cref="LoadLastImported"/>), without the panel and without blocking
/// it.
/// </para>
/// <para>
/// Views poll <see cref="Version"/>, which rises whenever something other than the typed export name changed.
/// </para>
/// </remarks>
public sealed class MapsPanelModel
{
  /// <summary>Text of the parent row.</summary>
  public const string ParentName = "..";

  /// <summary>Title of notices about problems.</summary>
  public const string ProblemTitle = "Maps";

  /// <summary>Title of the notice about a file that is not a valid map file.</summary>
  public const string InvalidFileTitle = "Invalid map file";

  /// <summary>Title of the overwrite question.</summary>
  public const string OverwriteTitle = "Overwrite map";

  /// <summary>Text of the button confirming an overwrite.</summary>
  public const string OverwriteConfirmText = "Overwrite";

  /// <summary>Notice when there is no map to export.</summary>
  public const string NoMapToExport = "There is no map to export. Generate or import one first.";

  /// <summary>Title of the notice when there is no map to export.</summary>
  public const string NoMapTitle = "Missing map";

  /// <summary>Notice when generation blocks an import.</summary>
  public const string ImportBlocked = "A map cannot be imported while generation is running. Stop it or wait until it ends.";

  /// <summary>How long a directory may take to open before a message replaces the rows; short enough to notice, long enough
  /// that ordinary directories never show it.</summary>
  public static readonly TimeSpan MessageDelay = TimeSpan.FromMilliseconds(300);

  /// <summary>
  /// A notice to show.
  /// </summary>
  /// <param name="Title">Dialog title.</param>
  /// <param name="Message">Message; may hold bold tags.</param>
  /// <param name="Detail">Reason given by the system or the library; null for none.</param>
  /// <param name="Icon">Icon before the title: a warning for problems, information for plain facts.</param>
  private sealed record MapsNotice(string Title, string Message, string? Detail = null, EnDialogIcon Icon = EnDialogIcon.Warning);

  /// <summary>
  /// A directory being opened. The worker fills in the results; they are read only after <see cref="Work"/> ended.
  /// </summary>
  /// <param name="asked">Directory asked for; blank for the default one.</param>
  /// <param name="text">The same for the directory box: the default directory instead of a blank.</param>
  /// <param name="startedAt">Timestamp of the start.</param>
  private sealed class Browsing(string asked, string text, long startedAt)
  {
    /// <summary>Directory asked for; blank for the default one.</summary>
    public string Asked { get; } = asked;

    /// <summary>Directory asked for, as shown in the directory box.</summary>
    public string Text { get; } = text;

    /// <summary>Timestamp of the start.</summary>
    public long StartedAt { get; } = startedAt;

    /// <summary>Whether a replaced directory is reported before the next import or export.</summary>
    public bool ReportsCorrection { get; set; }

    /// <summary>Whether a failure is shown as a notice.</summary>
    public bool ReportsFailure { get; init; }

    /// <summary>Whether the map imported last is chosen if it is there.</summary>
    public bool ChoosesLastImported { get; init; }

    /// <summary>Whether the message row is shown.</summary>
    public bool IsMessageShown { get; set; }

    /// <summary>The background work.</summary>
    public Task Work { get; set; } = Task.CompletedTask;

    /// <summary>Result: whether another directory was found than the one asked for.</summary>
    public bool IsCorrected { get; set; }

    /// <summary>Result: listing to show; null when nothing could be listed.</summary>
    public MapDirectoryListing? Listing { get; set; }

    /// <summary>Result: the directory that could not be listed and why; null when it could.</summary>
    public (string Directory, Exception Reason)? Failure { get; set; }
  }

  /// <summary>
  /// The map imported last being read at startup. The worker fills in the map; it is read only after <see cref="Work"/> ended.
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  private sealed class StartupLoad(string path)
  {
    /// <summary>Full path of the file.</summary>
    public string Path { get; } = path;

    /// <summary>The background work.</summary>
    public Task Work { get; set; } = Task.CompletedTask;

    /// <summary>Result: the map; null when it could not be read.</summary>
    public ImportedMap? Map { get; set; }
  }

  /// <summary>Notice when there is no map to export: not a failure, so it informs.</summary>
  private static readonly MapsNotice NoMapNotice = new(NoMapTitle, NoMapToExport, Icon: EnDialogIcon.Information);

  /// <summary>Logger for this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(MapsPanelModel));

  /// <summary>Map files.</summary>
  private readonly IMapFileService _files;

  /// <summary>Gets the current world (to export); null when there is none.</summary>
  private readonly Func<LilWorld?> _currentWorld;

  /// <summary>Takes imported maps and logs.</summary>
  private readonly IMapImportTarget _target;

  /// <summary>Dialog for questions and notices.</summary>
  private readonly ConfirmDialogState _dialog;

  /// <summary>Starts work off the game thread.</summary>
  private readonly Func<Action, Task> _runWork;

  /// <summary>Clock for <see cref="MessageDelay"/>.</summary>
  private readonly TimeProvider _time;

  /// <summary>Directory to show on open, as saved; null for the default.</summary>
  private string? _wantedDirectory;

  /// <summary>Map being read at startup; null when none.</summary>
  private StartupLoad? _startupLoad;

  /// <summary>Notice about the map that could not be loaded at startup, waiting for an open dialog to close; null for none.</summary>
  private MapsNotice? _startupNotice;

  /// <summary>Typed directory that did not exist and was replaced on losing focus; reported before the next action.</summary>
  private string? _correctedFrom;

  /// <summary>Directory being opened; null when none. Replaced by a newer one, whose result is then the only one used.</summary>
  private Browsing? _browsing;

  /// <summary>Import or export asked for while a directory is being opened; runs when it is open. Null for none.</summary>
  private Action? _waitingAction;

  /// <summary>Running import or export; null when idle.</summary>
  private Task? _work;

  /// <summary>Runs on the game thread when <see cref="_work"/> succeeded.</summary>
  private Action? _onWorkDone;

  /// <summary>Describes a failure of <see cref="_work"/>.</summary>
  private Func<Exception, MapsNotice>? _describeFailure;

  /// <summary>
  /// Creates the model.
  /// </summary>
  /// <param name="files">Map files.</param>
  /// <param name="currentWorld">Gets the current world; null when there is none. Called on the game thread.</param>
  /// <param name="target">Takes imported maps and logs.</param>
  /// <param name="dialog">Dialog for questions and notices.</param>
  /// <param name="runWork">Starts work off the game thread; null for <see cref="Task.Run(Action)"/>.</param>
  /// <param name="time">Clock; null for the system's.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public MapsPanelModel(IMapFileService files, Func<LilWorld?> currentWorld, IMapImportTarget target, ConfirmDialogState dialog,
                        Func<Action, Task>? runWork = null, TimeProvider? time = null)
  {
    _files = files ?? throw new ArgumentNullException(nameof(files));
    _currentWorld = currentWorld ?? throw new ArgumentNullException(nameof(currentWorld));
    _target = target ?? throw new ArgumentNullException(nameof(target));
    _dialog = dialog ?? throw new ArgumentNullException(nameof(dialog));
    _runWork = runWork ?? Task.Run;
    _time = time ?? TimeProvider.System;
    _target.Imported += OnImported;
  }

  /// <summary>Raised on the game thread after an import or export succeeded and the panel closed.</summary>
  public event EventHandler? Completed;

  /// <summary>
  /// Raised on the game thread when the map imported last could not be loaded at startup and is no longer remembered. Save
  /// the settings then, so it isn't tried again even if the editor crashes.
  /// </summary>
  public event EventHandler? LastImportedForgotten;

  /// <summary>
  /// Gets the full path of the map imported last, in the panel or by a tool, also in earlier sessions; null when none. It is
  /// loaded at the next start. It may no longer exist.
  /// </summary>
  public string? LastImportedFile { get; private set; }

  /// <summary>Gets whether the panel is open.</summary>
  public bool IsOpen { get; private set; }

  /// <summary>Gets whether an import or export is running.</summary>
  public bool IsBusy => _work != null;

  /// <summary>Gets whether a directory is being opened.</summary>
  public bool IsBrowsing => _browsing != null;

  /// <summary>Gets the selected tab.</summary>
  public EnMapsTab Tab { get; private set; } = EnMapsTab.Import;

  /// <summary>
  /// Gets the shown directory (full path). Before the panel was first opened, it is the saved one; null when none is saved.
  /// </summary>
  public string? Directory => Listing?.Directory ?? _wantedDirectory;

  /// <summary>Gets the text for the directory box: the directory being opened, otherwise the shown one.</summary>
  public string DirectoryText => _browsing?.Text ?? Directory ?? string.Empty;

  /// <summary>Gets the listing of the shown directory; null before the panel was first opened.</summary>
  public MapDirectoryListing? Listing { get; private set; }

  /// <summary>
  /// Gets the rows of the directory view: parent (except at a drive root), directories, files; or a single message while a
  /// slow directory is being opened.
  /// </summary>
  public IReadOnlyList<MapsEntry> Entries { get; private set; } = [];

  /// <summary>Gets the file chosen in the Import tab; null when none.</summary>
  public string? SelectedFile { get; private set; }

  /// <summary>Gets or sets the name typed in the Export tab (without extension).</summary>
  public string ExportName { get; set; } = string.Empty;

  /// <summary>Gets a number that rises whenever the shown state changed (except <see cref="ExportName"/>).</summary>
  public int Version { get; private set; }

  /// <summary>
  /// Gets whether the action button of the selected tab can be used. It stays usable for the short time an ordinary
  /// directory takes to open, so a click right after typing a directory is not lost.
  /// </summary>
  public bool CanAct => !IsBusy && _browsing is not { IsMessageShown: true } && (Tab == EnMapsTab.Import
    ? SelectedFile != null
    : !string.IsNullOrWhiteSpace(MapFileName.WithoutExtension(ExportName.Trim())));

  /// <summary>
  /// Gets the file whose row is marked: the chosen file in Import, the file the typed name would write in Export.
  /// </summary>
  public string? MarkedFile => Tab == EnMapsTab.Import
    ? SelectedFile
    : MapFileName.TryCreate(ExportName, out string? fileName, out _) ? fileName : null;

  #region Settings

  /// <summary>
  /// Restores the saved tab, directory and map imported last. The directory and the map are looked for when the panel
  /// opens.
  /// </summary>
  /// <param name="settings">Saved section.</param>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public void Restore(DatMapsSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    Tab = Enum.GetValues<EnMapsTab>()
      .FirstOrDefault(tab => string.Equals(tab.ToString(), settings.Tab?.Trim(), StringComparison.OrdinalIgnoreCase));
    _wantedDirectory = settings.Directory;
    LastImportedFile = settings.LastImportedFile;
    Changed();
  }

  /// <summary>
  /// Captures the tab, directory and map imported last for saving.
  /// </summary>
  /// <returns>Settings section.</returns>
  public DatMapsSettings Capture() => new()
  {
    Tab = Tab.ToString(),
    Directory = Directory,
    LastImportedFile = LastImportedFile,
  };

  #endregion

  #region Startup

  /// <summary>
  /// Starts loading the map imported last (see <see cref="Restore(DatMapsSettings)"/>); <see cref="Update"/> shows it. Does
  /// nothing when none is remembered. Call once, after the settings were restored.
  /// </summary>
  public void LoadLastImported()
  {
    if (_startupLoad != null || string.IsNullOrWhiteSpace(LastImportedFile)) return;
    var load = new StartupLoad(LastImportedFile);
    load.Work = _runWork(() => load.Map = _files.Read(load.Path));
    _startupLoad = load;
  }

  /// <summary>
  /// Takes the map read at startup once its worker is done, and shows a notice about a failure as soon as no other dialog is
  /// open (it would replace the one about the settings file).
  /// </summary>
  private void UpdateStartup()
  {
    if (_startupLoad is { Work.IsCompleted: true } load)
    {
      _startupLoad = null;
      if (load.Map is { } map) ShowStartupMap(map);
      else ForgetLastImported(load.Path, load.Work.Exception?.GetBaseException()
                                         ?? new InvalidOperationException("Reading ended without a map."));
    }

    if (_startupNotice is not { } notice || _dialog.IsOpen) return;
    _startupNotice = null;
    Notice(notice);
  }

  /// <summary>
  /// Remembers an imported map for the next start. One still being read from the last session is no longer of interest.
  /// </summary>
  /// <param name="sender">Import target.</param>
  /// <param name="map">Imported map.</param>
  private void OnImported(object? sender, ImportedMap map)
  {
    LastImportedFile = map.FilePath;
    _startupLoad = null; // the work cannot be stopped; its result is ignored
  }

  /// <summary>
  /// Shows the map read at startup, unless the user got or started another one meanwhile (reading may take long).
  /// </summary>
  /// <param name="map">Read map.</param>
  private void ShowStartupMap(ImportedMap map)
  {
    if (_currentWorld() != null || !_target.Restore(map))
      Log.Info($"Maps: \"{map.FilePath}\" of the last session is not shown, because another map was started or loaded meanwhile.");
  }

  /// <summary>
  /// Forgets the map that could not be loaded at startup, so the next start doesn't try it again, and tells the user.
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  /// <param name="exception">Failure.</param>
  private void ForgetLastImported(string path, Exception exception)
  {
    Log.Warning($"Maps: Could not load \"{path}\" of the last session - {exception}");
    MapsNotice failure = ImportFailure(path, exception);
    _startupNotice = failure with
    {
      Message = $"The map of the last session cannot be loaded.\n\n{failure.Message}\n\nThe editor will not try to load it again at the next start.",
    };
    LastImportedFile = null;
    LastImportedForgotten?.Invoke(this, EventArgs.Empty);
  }

  #endregion

  #region Opening

  /// <summary>
  /// Opens the panel on the remembered tab and starts opening the remembered directory (or the closest existing one). If no
  /// file is chosen yet, the map imported last is, provided it is in that directory. Does nothing when open.
  /// </summary>
  public void Open()
  {
    if (IsOpen) return;
    IsOpen = true;
    _correctedFrom = null;
    StartBrowsing(Directory, chooseLastImported: true);
  }

  /// <summary>
  /// Closes the panel, keeping the tab and the shown directory; one still being opened is forgotten. Refused while busy.
  /// </summary>
  /// <returns>True when closed (or already closed).</returns>
  public bool TryClose()
  {
    if (IsBusy) return false;
    IsOpen = false;
    _waitingAction = null;
    if (_browsing is { } browsing)
    {
      _browsing = null; // the work cannot be stopped; its result is ignored
      if (browsing.IsMessageShown) ShowRows();
    }
    Changed();
    return true;
  }

  /// <summary>
  /// Selects a tab and reads the directory again (files may have changed meanwhile). A directory being opened already is
  /// shown in the new tab.
  /// </summary>
  /// <param name="tab">Tab.</param>
  public void SelectTab(EnMapsTab tab)
  {
    if (!IsOpen || IsBusy || tab == Tab) return;
    Tab = tab;
    _correctedFrom = null;
    _waitingAction = null;
    if (_browsing == null)
    {
      Refresh();
      return;
    }
    _browsing.ReportsCorrection = false;
    Changed();
  }

  #endregion

  #region Browsing

  /// <summary>
  /// Goes to a typed directory, or the closest existing one. Text equal to the shown directory (or the one being opened)
  /// changes nothing.
  /// </summary>
  /// <param name="text">Typed directory.</param>
  /// <param name="byFocusLoss">
  /// Whether it was committed by leaving the box (not by Enter). The box is left by clicking elsewhere, often on the
  /// action button: a replaced directory is then reported before that action, so nothing goes where it was not seen.
  /// </param>
  public void CommitDirectory(string? text, bool byFocusLoss)
  {
    if (!IsOpen || IsBusy) return;
    if (string.Equals(text?.Trim(), DirectoryText, StringComparison.OrdinalIgnoreCase))
    {
      // Enter confirms the shown directory. Leaving the box does not: the view does that by itself after a replacement.
      if (!byFocusLoss)
      {
        if (_browsing == null) _correctedFrom = null;
        else _browsing.ReportsCorrection = false;
      }
      Changed(); // the view shows the directory again (a failed commit left other text behind)
      return;
    }

    StartBrowsing(text, reportCorrection: byFocusLoss);
  }

  /// <summary>
  /// Acts on a row: enters a directory, goes up, or chooses a file (in Export, its name goes to the name box).
  /// </summary>
  /// <param name="index">Row index in <see cref="Entries"/>.</param>
  public void Activate(int index)
  {
    if (!IsOpen || IsBusy || Listing == null || index < 0 || index >= Entries.Count) return;
    if (IsBrowsing)
    {
      Changed(); // the rows are outdated or a message: the view only takes its mark off the clicked one
      return;
    }
    _correctedFrom = null;
    MapsEntry entry = Entries[index];
    switch (entry.Kind)
    {
      case EnMapsEntryKind.Parent:
        if (Listing.Parent != null) StartBrowsing(Listing.Parent);
        break;
      case EnMapsEntryKind.Directory:
        StartBrowsing(Path.Combine(Listing.Directory, entry.Name));
        break;
      case EnMapsEntryKind.File:
        if (Tab == EnMapsTab.Import) SelectedFile = entry.Name;
        else ExportName = MapFileName.WithoutExtension(entry.Name);
        break;
    }
    Changed();
  }

  /// <summary>
  /// Reads the shown directory again; a deleted one leads to its closest existing parent.
  /// </summary>
  /// <param name="reportFailure">Whether to show a notice when it cannot be read.</param>
  private void Refresh(bool reportFailure = true) => StartBrowsing(Directory, reportFailure: reportFailure);

  /// <summary>
  /// Starts opening a directory, or the closest existing one, on a worker. Replaces one still being opened.
  /// </summary>
  /// <param name="directory">Directory, as typed or as a full path; null or blank for the default one.</param>
  /// <param name="reportCorrection">Whether a replaced directory is reported before the next import or export.</param>
  /// <param name="reportFailure">Whether to show a notice when it cannot be read.</param>
  /// <param name="chooseLastImported">Whether to choose the map imported last if it is there and no file is chosen.</param>
  private void StartBrowsing(string? directory, bool reportCorrection = false, bool reportFailure = true,
                             bool chooseLastImported = false)
  {
    string asked = directory?.Trim() ?? string.Empty;
    string text = asked.Length == 0 ? _files.DefaultDirectory : asked;
    bool hadMessage = _browsing is { IsMessageShown: true };
    bool needsListing = Listing == null;
    var browsing = new Browsing(asked, text, _time.GetTimestamp())
    {
      ReportsCorrection = reportCorrection,
      ReportsFailure = reportFailure,
      ChoosesLastImported = chooseLastImported,
    };
    _waitingAction = null;
    if (hadMessage) ShowRows(); // the message named the replaced directory
    browsing.Work = _runWork(() => Browse(browsing, needsListing));
    _browsing = browsing;
    Changed();
    if (browsing.Work.IsCompleted) FinishBrowsing(browsing);
  }

  /// <summary>
  /// Finds and lists a directory. Runs on a worker, so it touches only the files and the results in <paramref name="browsing"/>.
  /// </summary>
  /// <param name="browsing">Directory to open; takes the results.</param>
  /// <param name="needsListing">Whether nothing is shown yet, so the default directory is listed when this one fails.</param>
  private void Browse(Browsing browsing, bool needsListing)
  {
    MapDirectoryResolution resolution = _files.Resolve(browsing.Asked);
    browsing.IsCorrected = resolution.IsCorrected;
    try
    {
      browsing.Listing = _files.List(resolution.Directory);
      return;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      browsing.Failure = (resolution.Directory, exception);
    }

    if (!needsListing) return;
    try
    {
      browsing.Listing = _files.List(_files.DefaultDirectory);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Log.Warning($"Maps: Could not list the default directory \"{_files.DefaultDirectory}\" - {exception.Message}");
    }
  }

  /// <summary>
  /// Takes the result of a directory being opened, or shows a message when it takes long.
  /// </summary>
  private void UpdateBrowsing()
  {
    if (_browsing is not { } browsing) return;
    if (browsing.Work.IsCompleted)
    {
      FinishBrowsing(browsing);
      return;
    }

    if (browsing.IsMessageShown || _time.GetElapsedTime(browsing.StartedAt) < MessageDelay) return;
    browsing.IsMessageShown = true;
    Entries = [new MapsEntry(EnMapsEntryKind.Message, $"Opening {browsing.Text} …")];
    Changed();
  }

  /// <summary>
  /// Shows an opened directory, then runs an import or export that waited for it. A failure is reported and the directory
  /// shown before stays.
  /// </summary>
  /// <param name="browsing">Directory whose work ended.</param>
  private void FinishBrowsing(Browsing browsing)
  {
    Action? waitingAction = _waitingAction;
    _waitingAction = null;
    _browsing = null;

    // An unexpected failure is an exception of the work itself.
    (string Directory, Exception Reason)? failure = browsing.Work.Exception?.GetBaseException() is { } unexpected
      ? (browsing.Text, unexpected)
      : browsing.Failure;

    if (browsing.Listing != null) Show(browsing.Listing);
    else if (Listing == null) Show(new MapDirectoryListing(_files.DefaultDirectory, null, [], [])); // nothing readable: an empty view
    else ShowRows();
    if (browsing.ChoosesLastImported) ChooseLastImported();
    Changed();

    if (failure is { } failed)
    {
      Log.Warning($"Maps: Could not list \"{failed.Directory}\" - {failed.Reason.Message}");
      if (browsing.ReportsFailure)
        Notice(new MapsNotice(ProblemTitle, $"The directory\n{Bold(failed.Directory)}\ncannot be opened.", failed.Reason.Message));
      return;
    }

    // The newly shown directory makes an earlier replacement outdated; only its own is still to be reported.
    _correctedFrom = browsing.IsCorrected && browsing.ReportsCorrection ? browsing.Asked : null;
    waitingAction?.Invoke();
  }

  /// <summary>
  /// Shows a listing; the chosen file is dropped when it is no longer listed.
  /// </summary>
  /// <param name="listing">Listing.</param>
  private void Show(MapDirectoryListing listing)
  {
    bool sameDirectory = string.Equals(listing.Directory, Listing?.Directory, StringComparison.OrdinalIgnoreCase);
    Listing = listing;
    if (!sameDirectory || (SelectedFile != null && !listing.Files.Contains(SelectedFile, StringComparer.OrdinalIgnoreCase)))
      SelectedFile = null;
    ShowRows();
  }

  /// <summary>
  /// Chooses the map imported last if it is in the shown directory. Does nothing when it isn't (none remembered, deleted,
  /// or somewhere else) or when a file is chosen already.
  /// </summary>
  private void ChooseLastImported()
  {
    if (SelectedFile != null || Listing is not { } listing) return;
    // The listing tells whether the file exists, so the game thread needs no file access.
    SelectedFile = listing.Files.FirstOrDefault(
      name => string.Equals(Path.Combine(listing.Directory, name), LastImportedFile, StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>
  /// Makes the rows of the shown listing; none without a listing.
  /// </summary>
  private void ShowRows()
  {
    if (Listing is not { } listing)
    {
      Entries = [];
      return;
    }

    var entries = new List<MapsEntry>();
    if (listing.Parent != null) entries.Add(new MapsEntry(EnMapsEntryKind.Parent, ParentName));
    entries.AddRange(listing.Directories.Select(name => new MapsEntry(EnMapsEntryKind.Directory, name)));
    entries.AddRange(listing.Files.Select(name => new MapsEntry(EnMapsEntryKind.File, name)));
    Entries = entries;
  }

  #endregion

  #region Import and export

  /// <summary>
  /// Imports the chosen file: reads it on a worker, then replaces the current map (see <see cref="Update"/>). Waits for a
  /// directory being opened.
  /// </summary>
  public void Import()
  {
    if (!IsOpen || Tab != EnMapsTab.Import || !CanAct || Listing == null || SelectedFile == null) return;
    if (IsBrowsing)
    {
      _waitingAction = Import;
      return;
    }
    if (ReportCorrection()) return;
    if (!_target.CanImport)
    {
      Notice(new MapsNotice(ProblemTitle, ImportBlocked));
      return;
    }

    string path = Path.Combine(Listing.Directory, SelectedFile);
    ImportedMap? map = null;
    Start(() => map = _files.Read(path),
          () => FinishImport(map ?? throw new InvalidOperationException("The import ended without a map.")),
          exception => ImportFailure(path, exception));
  }

  /// <summary>
  /// Exports the current map under the typed name; asks first when the file exists. Waits for a directory being opened.
  /// </summary>
  public void Export()
  {
    if (!IsOpen || Tab != EnMapsTab.Export || !CanAct) return;
    if (IsBrowsing)
    {
      _waitingAction = Export;
      return;
    }
    if (Listing == null) return;
    if (ReportCorrection()) return;
    if (!MapFileName.TryCreate(ExportName, out string? fileName, out string? problem))
    {
      Notice(new MapsNotice(ProblemTitle, problem));
      return;
    }
    if (_currentWorld() == null)
    {
      Notice(NoMapNotice);
      return;
    }

    string path = Path.Combine(Listing.Directory, fileName);
    bool exists = false;
    Start(() => exists = _files.Exists(path),
          () =>
          {
            if (exists)
              _dialog.Open(OverwriteTitle, $"The file\n{Bold(path)}\nalready exists. Replace it?", OverwriteConfirmText,
                           () => StartExport(path), EnDialogWidth.Wide, EnDialogIcon.Warning);
            else StartExport(path);
          },
          exception => ExportFailure(path, exception));
    FinishWork(); // at once when the work is already done
  }

  /// <summary>
  /// Takes the results of finished background work: the map loaded at startup, a directory being opened, a running import or
  /// export. Call every frame on the game thread; cheap when idle.
  /// </summary>
  public void Update()
  {
    UpdateStartup();
    UpdateBrowsing();
    FinishWork();
  }

  /// <summary>
  /// Finishes a running import or export once its worker is done; does nothing before that.
  /// </summary>
  private void FinishWork()
  {
    if (_work is not { IsCompleted: true } work) return;

    Action? onDone = _onWorkDone;
    Func<Exception, MapsNotice>? describe = _describeFailure;
    _work = null;
    _onWorkDone = null;
    _describeFailure = null;

    if (work.Exception?.GetBaseException() is { } exception)
    {
      Log.Warning($"Maps: {exception}");
      Refresh(reportFailure: false); // the file or directory may be gone; the notice below is about that already
      Notice(describe?.Invoke(exception) ?? new MapsNotice(ProblemTitle, "The operation failed.", exception.Message));
      return;
    }
    onDone?.Invoke();
  }

  /// <summary>
  /// Starts the export, if there is still a map (the question may have been open for a while).
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  private void StartExport(string path)
  {
    if (!IsOpen || IsBusy) return;
    LilWorld? world = _currentWorld();
    if (world == null)
    {
      Notice(NoMapNotice);
      return;
    }

    Start(() => _files.Write(path, world),
          () =>
          {
            _target.ReportExport(path);
            Complete();
          },
          exception => ExportFailure(path, exception));
  }

  /// <summary>
  /// Explains why a map could not be exported.
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  /// <param name="exception">Failure.</param>
  /// <returns>Notice.</returns>
  private static MapsNotice ExportFailure(string path, Exception exception) =>
    new(ProblemTitle, $"The map could not be written to\n{Bold(path)}", exception.Message);

  /// <summary>
  /// Puts a read map in place, unless generation started meanwhile.
  /// </summary>
  /// <param name="map">Read map.</param>
  private void FinishImport(ImportedMap map)
  {
    if (!_target.Import(map))
    {
      Notice(new MapsNotice(ProblemTitle, ImportBlocked));
      Changed();
      return;
    }
    Complete();
  }

  /// <summary>
  /// Explains why a file could not be imported.
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  /// <param name="exception">Failure.</param>
  /// <returns>Notice.</returns>
  private static MapsNotice ImportFailure(string path, Exception exception) => exception switch
  {
    FileNotFoundException or DirectoryNotFoundException => new(ProblemTitle, $"The file\n{Bold(path)}\nno longer exists."),
    InvalidDataException => new(InvalidFileTitle, $"The file\n{Bold(path)}\nis not a valid map file.", exception.Message),
    _ => new(ProblemTitle, $"The file\n{Bold(path)}\ncould not be imported.", exception.Message),
  };

  /// <summary>
  /// Starts work on a worker.
  /// </summary>
  /// <param name="work">Work (file access).</param>
  /// <param name="onDone">Runs on the game thread after it succeeded.</param>
  /// <param name="describeFailure">Describes a failure for the notice.</param>
  private void Start(Action work, Action onDone, Func<Exception, MapsNotice> describeFailure)
  {
    _onWorkDone = onDone;
    _describeFailure = describeFailure;
    _work = _runWork(work);
    Changed();
  }

  /// <summary>
  /// Closes the panel after a success and tells the listeners.
  /// </summary>
  private void Complete()
  {
    IsOpen = false;
    Changed();
    Completed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// Reports a directory replaced when the box was left, once.
  /// </summary>
  /// <returns>True when reported (the action must not go on).</returns>
  private bool ReportCorrection()
  {
    if (_correctedFrom == null) return false;
    Notice(new MapsNotice(ProblemTitle,
      $"The directory\n{Bold(_correctedFrom)}\ndoes not exist, so this one is shown instead:\n{Bold(Directory ?? string.Empty)}\nCheck it and try again."));
    _correctedFrom = null;
    return true;
  }

  #endregion

  /// <summary>
  /// Shows a notice; wide, because Maps notices often hold full paths.
  /// </summary>
  /// <param name="notice">Notice.</param>
  private void Notice(MapsNotice notice) =>
    _dialog.OpenNotice(notice.Title, notice.Message, EnDialogWidth.Wide, notice.Icon, notice.Detail);

  /// <summary>
  /// Marks a path (or name) as bold in a notice.
  /// </summary>
  /// <param name="text">Path.</param>
  /// <returns>Marked text.</returns>
  private static string Bold(string text) => DialogMarkup.Bold(text);

  /// <summary>Marks the shown state as changed.</summary>
  private void Changed() => Version++;
}
