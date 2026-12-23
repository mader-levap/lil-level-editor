using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Lists, selects, plays and deletes machinima animations, as the user does with the Machinima panel and F12. The panel
/// follows.
/// </summary>
public sealed class InspectMachinima : IInspectArea
{
  #region Routes

  /// <summary>Route that lists the animations.</summary>
  public const string ListRoute = "machinima";

  /// <summary>Route that reads the folder again.</summary>
  public const string RefreshRoute = "machinima/refresh";

  /// <summary>Route that selects an animation.</summary>
  public const string SelectRoute = "machinima/select";

  /// <summary>Route that plays the selected animation.</summary>
  public const string PlayRoute = "machinima/play";

  /// <summary>Route that stops playback.</summary>
  public const string StopRoute = "machinima/stop";

  /// <summary>Route that deletes an animation file.</summary>
  public const string DeleteRoute = "machinima/delete";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(ListRoute, "Machinima animations of the last scan (unusable files with the reason), their folder, the selected " +
                                 "one, and whether one plays."),
    InspectRoute.Change(RefreshRoute, $"Reads the machinima folder again. Answers like '{ListRoute}', as the routes below do.", EnInspectBlock.Busy),
    InspectRoute.Change(SelectRoute, "Selects an animation by its 'file' name, or none with 'deselect'.", EnInspectBlock.Busy, "file", "deselect"),
    InspectRoute.Change(PlayRoute, "Plays the selected animation. The UI is hidden meanwhile; a looping one plays until it is stopped.",
                        EnInspectBlock.Busy),
    // The way out of playback, so nothing blocks it.
    InspectRoute.Change(StopRoute, "Stops the machinima; what it moved, usually the camera, goes back to where it was.", EnInspectBlock.None),
    InspectRoute.Change(DeleteRoute, "Deletes an animation file by its 'file' name, for good (not into the recycle bin).", EnInspectBlock.Busy, "file"),
  ];

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  #endregion

  /// <summary>Longest wait for the player to begin or end; it looks every frame.</summary>
  private static readonly TimeSpan DefaultPlayerTimeout = TimeSpan.FromSeconds(5);

  /// <summary>Pause between two looks at the player.</summary>
  private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(10);

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>Longest wait for the player.</summary>
  private readonly TimeSpan _playerTimeout;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="host">Editor parts.</param>
  /// <param name="playerTimeout">Longest wait for the player to begin or end; null for the usual one.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public InspectMachinima(InspectGate gate, InspectHost host, TimeSpan? playerTimeout = null)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _host = host ?? throw new ArgumentNullException(nameof(host));
    _playerTimeout = playerTimeout ?? DefaultPlayerTimeout;
  }

  /// <summary>Animation files and selection.</summary>
  private MchLibrary Library => _host.MachinimaLibrary;

  /// <summary>Playback.</summary>
  private MchPlaybackState Playback => _host.MachinimaPlayback;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    Action action = Parse(request);
    await _gate.RunAsync(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindUi()); // the folder is scanned, and the saved selection restored, while the UI is built
      action();
      return true;
    }).ConfigureAwait(false);

    // The player picks up both on its next update.
    if (request.Route == PlayRoute) await WaitForPlayerAsync(() => !Playback.IsPlayRequested, stopping).ConfigureAwait(false);
    if (request.Route == StopRoute) await WaitForPlayerAsync(() => !Playback.IsPlaying, stopping).ConfigureAwait(false);
    return await _gate.RunAsync(EnInspectBlock.None, Describe).ConfigureAwait(false);
  }

  /// <summary>
  /// Reads what to do.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Action on the game thread; throws <see cref="InspectException"/> when it is not possible.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private Action Parse(InspectRequest request)
  {
    request.RefuseEmptyValues();
    switch (request.Route)
    {
      case RefreshRoute:
        return Library.Rescan;
      case SelectRoute:
        bool deselect = request.Bool("deselect", false);
        if (deselect == request.Query.ContainsKey("file")) throw new InspectException("Give either 'file' or 'deselect'.");
        if (deselect) return () => Library.Select(null);
        string selected = ReadFile(request);
        return () => Library.Select(Find(selected).FileName);
      case PlayRoute:
        return Play;
      case StopRoute:
        return Stop;
      case DeleteRoute:
        string deleted = ReadFile(request);
        return () => Delete(deleted);
      default:
        return () => { };
    }
  }

  /// <summary>
  /// Reads the name of an animation file.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>File name without folders.</returns>
  /// <exception cref="InspectException">Missing, or not a plain name of an animation file.</exception>
  private static string ReadFile(InspectRequest request)
  {
    // Not trimmed like other texts: it must be the very name.
    string file = request.Query.GetValueOrDefault("file") ?? throw new InspectException("Parameter 'file' is required.");
    return MchLibrary.IsValidFileName(file)
      ? file
      : throw new InspectException($"Parameter 'file' must be a file name from '{ListRoute}' without folders, ending in {MchLibrary.FileExtension}, got '{file}'.");
  }

  #region Carrying out

  /// <summary>
  /// Finds an animation of the last scan. Game thread.
  /// </summary>
  /// <param name="file">File name.</param>
  /// <returns>Entry.</returns>
  /// <exception cref="InspectException">There is none.</exception>
  private MchLibraryEntry Find(string file) =>
    Library.Entries.FirstOrDefault(entry => entry.FileName.Equals(file, StringComparison.OrdinalIgnoreCase)) // as Windows does
    ?? throw new InspectException(
      $"There is no animation '{file}'. '{ListRoute}' lists them; '{RefreshRoute}' finds files added since.", InspectResponse.NotFound);

  /// <summary>
  /// Asks the player to play the selected animation. Game thread.
  /// </summary>
  /// <exception cref="InspectException">None is selected, or its file is unusable.</exception>
  private void Play()
  {
    if (Library.SelectedEntry is not { } selected)
      throw new InspectException($"No animation is selected. '{SelectRoute}' selects one.", InspectResponse.Conflict);
    if (selected.Animation is not { } animation)
      throw new InspectException($"'{selected.FileName}' is not a usable animation: {selected.Error}", InspectResponse.Conflict);
    Playback.RequestPlay(animation);
  }

  /// <summary>
  /// Asks the player to stop. Game thread.
  /// </summary>
  /// <exception cref="InspectException">Nothing plays.</exception>
  private void Stop()
  {
    if (!Playback.IsPlaying) throw new InspectException("No machinima plays.", InspectResponse.Conflict);
    Playback.RequestStop();
  }

  /// <summary>
  /// Deletes an animation file and tells the user. Game thread.
  /// </summary>
  /// <param name="file">File name.</param>
  /// <exception cref="InspectException">There is no such animation, or the file could not be deleted.</exception>
  private void Delete(string file)
  {
    string fileName = Find(file).FileName;
    if (!Library.Delete(fileName))
    {
      throw new InspectException(
        $"'{fileName}' could not be deleted. It may be read-only or in use by another program.", InspectResponse.Conflict);
    }
    InspectGate.Require(_host.FindLevelGen()).ReportToolDeletion(Path.Combine(Library.FolderPath, fileName));
  }

  /// <summary>
  /// Waits until the player did what it was asked for.
  /// </summary>
  /// <param name="isDone">Whether it did (game thread).</param>
  /// <param name="stopping">Cancelled on shutdown.</param>
  /// <returns>Task that ends with the wait.</returns>
  /// <exception cref="InspectException">The player does not react.</exception>
  private async Task WaitForPlayerAsync(Func<bool> isDone, CancellationToken stopping)
  {
    var clock = Stopwatch.StartNew();
    while (!await _gate.RunAsync(EnInspectBlock.None, isDone).ConfigureAwait(false))
    {
      if (clock.Elapsed >= _playerTimeout)
      {
        // Taken back, so that nothing starts playing long after this answer.
        await _gate.RunAsync(EnInspectBlock.None, () => Playback.TryTakePlayRequest(out _)).ConfigureAwait(false);
        throw new InspectException("The machinima player does not react.", InspectResponse.Unavailable);
      }
      await Task.Delay(Poll, stopping).ConfigureAwait(false);
    }
  }

  #endregion

  #region Describing

  /// <summary>
  /// Describes animations and playback. Game thread.
  /// </summary>
  /// <returns>Answer.</returns>
  private DatInspectMachinima Describe() =>
    new(Library.FolderPath, Playback.IsPlaying, Library.SelectedFileName, Library.Entries.Select(Describe).ToArray());

  /// <summary>
  /// Describes an animation.
  /// </summary>
  /// <param name="entry">Entry of the library.</param>
  /// <returns>Description.</returns>
  private static DatInspectAnimation Describe(MchLibraryEntry entry)
  {
    if (entry.Animation is not { } animation) return new DatInspectAnimation(entry.FileName, entry.Error);
    return new DatInspectAnimation(
      entry.FileName, null, animation.Name, animation.Description.Length > 0 ? animation.Description : null, animation.Loop,
      animation.MotionSeconds, animation.PreRollSeconds, animation.PostRollSeconds, animation.Tracks.Count,
      animation.Tracks.Sum(track => track.Waypoints.Count));
  }

  #endregion
}
