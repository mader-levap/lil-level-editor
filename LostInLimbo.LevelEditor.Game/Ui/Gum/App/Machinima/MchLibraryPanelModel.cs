using System;
using System.Globalization;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Machinima;

/// <summary>
/// Texts and enabled states of one library entry as the Machinima panel shows them.
/// </summary>
/// <param name="File">File name.</param>
/// <param name="Length">Length line (motion, loop, holds); null for invalid files.</param>
/// <param name="Tracks">Tracks and waypoints line; null for invalid files.</param>
/// <param name="Problem">Why the file is unusable; null for valid files.</param>
public sealed record MchEntryDetails(string File, string? Length, string? Tracks, string? Problem);

/// <summary>
/// Which Machinima panel actions are available.
/// </summary>
/// <param name="CanPlay">Play: a valid animation is selected.</param>
/// <param name="CanDeselect">Deselect: something is selected.</param>
/// <param name="CanDelete">Delete: something is selected (invalid files can be deleted too).</param>
public sealed record MchPanelActions(bool CanPlay, bool CanDeselect, bool CanDelete);

/// <summary>
/// Plain logic of the Machinima panel (<see cref="GumMachinimaPanel"/>): row texts, details, enabled actions and
/// messages. Engine-free and unit-tested; the Gum panel only shows what this computes.
/// </summary>
public static class MchLibraryPanelModel
{
  /// <summary>Separator between parts of a list row.</summary>
  private const string RowSeparator = "  ·  ";

  /// <summary>Format of seconds: at most two decimals.</summary>
  private const string SecondsFormat = "0.##";

  /// <summary>Text shown in place of the list when the folder holds no animation files.</summary>
  public const string EmptyLibraryText = "No animations yet. Put .json animation files into the folder, then press Refresh.";

  /// <summary>Hint shown at the bottom of the panel.</summary>
  public const string PlayHintText = "F12 plays the selected animation; F12 or Esc stops it.";

  /// <summary>Title of the delete confirmation.</summary>
  public const string DeleteTitle = "Delete animation";

  /// <summary>Confirming button text of the delete confirmation.</summary>
  public const string DeleteConfirmText = "Delete";

  /// <summary>
  /// Builds the list row of an entry: name, length and loop flag; invalid files show the file name and a mark.
  /// </summary>
  /// <param name="entry">Entry.</param>
  /// <returns>Row text.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="entry"/> is null.</exception>
  public static string RowText(MchLibraryEntry entry)
  {
    ArgumentNullException.ThrowIfNull(entry);
    if (entry.Animation is not { } animation) return entry.FileName + RowSeparator + "invalid file";

    string row = animation.Name + RowSeparator + FormatSeconds(animation.MotionSeconds);
    return animation.Loop ? row + RowSeparator + "loop" : row;
  }

  /// <summary>
  /// Builds the details of the selected entry.
  /// </summary>
  /// <param name="entry">Selected entry, or null.</param>
  /// <returns>Details; null when nothing is selected.</returns>
  public static MchEntryDetails? Details(MchLibraryEntry? entry)
  {
    if (entry == null) return null;
    if (entry.Animation is not { } animation) return new MchEntryDetails(entry.FileName, null, null, entry.Error ?? "Unknown problem.");
    return new MchEntryDetails(entry.FileName, LengthText(animation), TracksText(animation), null);
  }

  /// <summary>
  /// Decides which actions are available.
  /// </summary>
  /// <param name="selected">Selected entry, or null.</param>
  /// <returns>Available actions.</returns>
  public static MchPanelActions Actions(MchLibraryEntry? selected) =>
    new(selected?.IsValid == true, selected != null, selected != null);

  /// <summary>
  /// Builds the delete confirmation question.
  /// </summary>
  /// <param name="entry">Entry to delete.</param>
  /// <returns>Question.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="entry"/> is null.</exception>
  public static string DeleteMessage(MchLibraryEntry entry)
  {
    ArgumentNullException.ThrowIfNull(entry);
    return entry.IsValid
      ? $"Delete \"{entry.DisplayName}\" ({entry.FileName})? The file is removed from disk."
      : $"Delete \"{entry.FileName}\"? The file is removed from disk.";
  }

  /// <summary>
  /// Formats seconds for the panel.
  /// </summary>
  /// <param name="seconds">Seconds.</param>
  /// <returns>For example <c>20 s</c> or <c>8.5 s</c>.</returns>
  public static string FormatSeconds(float seconds) =>
    seconds.ToString(SecondsFormat, CultureInfo.InvariantCulture) + " s";

  /// <summary>
  /// Shortens a path to its last folders, so it fits a panel row.
  /// </summary>
  /// <param name="path">Full path.</param>
  /// <param name="keptSegments">Number of trailing path segments kept; at least 1.</param>
  /// <returns>The path, or "…\" followed by its last segments when it has more.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="keptSegments"/> is less than 1.</exception>
  public static string ShortenPath(string path, int keptSegments)
  {
    ArgumentNullException.ThrowIfNull(path);
    ArgumentOutOfRangeException.ThrowIfLessThan(keptSegments, 1);

    string[] segments = path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
    if (segments.Length <= keptSegments) return path;
    return "…" + Path.DirectorySeparatorChar + string.Join(Path.DirectorySeparatorChar, segments[^keptSegments..]);
  }

  /// <summary>
  /// Builds the length line: motion length, loop flag, and the holds before and after.
  /// </summary>
  /// <param name="animation">Animation.</param>
  /// <returns>For example <c>20 s, loops (+1.5 s pre-roll)</c>.</returns>
  private static string LengthText(MchAnimation animation)
  {
    string text = FormatSeconds(animation.MotionSeconds);
    if (animation.Loop) text += ", loops";

    string[] holds =
    [
      animation.PreRollSeconds > 0f ? $"+{FormatSeconds(animation.PreRollSeconds)} pre-roll" : string.Empty,
      !animation.Loop && animation.PostRollSeconds > 0f ? $"+{FormatSeconds(animation.PostRollSeconds)} post-roll" : string.Empty,
    ];
    string holdText = string.Join(", ", holds.Where(hold => hold.Length > 0));
    return holdText.Length > 0 ? $"{text} ({holdText})" : text;
  }

  /// <summary>
  /// Builds the tracks line: track and waypoint counts.
  /// </summary>
  /// <param name="animation">Animation.</param>
  /// <returns>For example <c>1 track, 121 waypoints</c>.</returns>
  private static string TracksText(MchAnimation animation)
  {
    int tracks = animation.Tracks.Count;
    int waypoints = animation.Tracks.Sum(track => track.Waypoints.Count);
    return $"{tracks} {(tracks == 1 ? "track" : "tracks")}, {waypoints} {(waypoints == 1 ? "waypoint" : "waypoints")}";
  }
}
