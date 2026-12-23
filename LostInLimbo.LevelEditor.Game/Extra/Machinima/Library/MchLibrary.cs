using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Storage;
using Stride.Core.Diagnostics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Library;

/// <summary>
/// The machinima animations kept as JSON files in one folder, and which one is selected (F12 plays it).
/// Registered as a service in <c>LostInLimboEditor.PrepareContext</c>.
/// </summary>
/// <remarks>
/// <para>
/// The folder is given by the caller, so this class holds no machine-specific paths. It reads files only when asked
/// (<see cref="Rescan"/>, <see cref="Save"/>, <see cref="Delete"/>), never per frame; callers trigger that at startup,
/// from UI actions and from world inspection. Files are parsed when scanned, so playing the selection needs no file
/// access.
/// </para>
/// <para>
/// Invalid files are listed too, with the reason (<see cref="MchLibraryEntry.Error"/>), so the user sees why an
/// animation is missing; problems are logged, never thrown. Game thread only.
/// </para>
/// </remarks>
public sealed class MchLibrary
{
  /// <summary>Extension of animation files.</summary>
  public const string FileExtension = ".json";

  /// <summary>Suffix of the temporary file written during a save.</summary>
  private const string TempSuffix = ".tmp";

  /// <summary>Logger for this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(MchLibrary));

  /// <summary>Entries from the last scan, invalid first, then sorted by shown name.</summary>
  private MchLibraryEntry[] _entries = [];

  /// <summary>
  /// Creates the library. Nothing is read until <see cref="Rescan"/>.
  /// </summary>
  /// <param name="folderPath">Folder holding the animation files; created on the first save.</param>
  /// <exception cref="ArgumentException"><paramref name="folderPath"/> is null, empty or whitespace.</exception>
  public MchLibrary(string folderPath)
  {
    if (string.IsNullOrWhiteSpace(folderPath)) throw new ArgumentException("Machinima folder path must not be empty.", nameof(folderPath));
    FolderPath = Path.GetFullPath(folderPath);
  }

  /// <summary>Raised after every scan, and after the selection changed.</summary>
  public event EventHandler? Changed;

  /// <summary>Gets the full path of the folder holding the animation files.</summary>
  public string FolderPath { get; }

  /// <summary>
  /// Gets the entries found by the last scan: invalid files first, then valid ones, each group sorted alphabetically
  /// (case-insensitive) by <see cref="MchLibraryEntry.DisplayName"/>, then by file name.
  /// </summary>
  public IReadOnlyList<MchLibraryEntry> Entries => _entries;

  /// <summary>Gets the file name of the selected entry, or null when nothing is selected.</summary>
  public string? SelectedFileName { get; private set; }

  /// <summary>Gets the selected entry, or null when nothing is selected.</summary>
  public MchLibraryEntry? SelectedEntry => SelectedFileName == null ? null : Find(SelectedFileName);

  /// <summary>
  /// Reads every animation file of the folder again. A missing folder gives an empty library; a file without a usable
  /// name (<see cref="IsValidFileName"/>) is skipped. The selection is kept when its file still exists, otherwise cleared.
  /// </summary>
  public void Rescan()
  {
    var entries = new List<MchLibraryEntry>();
    try
    {
      if (Directory.Exists(FolderPath))
      {
        foreach (string path in Directory.EnumerateFiles(FolderPath, "*" + FileExtension))
        {
          // Only names that Save and Delete accept, so everything listed can be used (a file named ".json" cannot).
          if (IsValidFileName(Path.GetFileName(path))) entries.Add(ReadEntry(path));
          else Log.Warning($"Machinima: Skipped \"{path}\" - not a usable file name.");
        }
      }
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Log.Error($"Machinima: Could not list \"{FolderPath}\" - {exception.Message}");
    }

    // Invalid files first (they need attention), then alphabetical by the shown name; the file name breaks ties so
    // the order is stable.
    _entries = entries
      .OrderBy(entry => entry.IsValid)
      .ThenBy(entry => entry.DisplayName, StringComparer.InvariantCultureIgnoreCase)
      .ThenBy(entry => entry.FileName, StringComparer.OrdinalIgnoreCase)
      .ToArray();
    if (SelectedFileName != null && Find(SelectedFileName) == null) SelectedFileName = null;
    Changed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// Selects an entry by file name, or clears the selection with null.
  /// </summary>
  /// <param name="fileName">File name of an entry of the last scan, or null.</param>
  /// <returns>False when the file name is not in the library (the selection is then cleared); otherwise true.</returns>
  public bool Select(string? fileName)
  {
    MchLibraryEntry? entry = fileName == null ? null : Find(fileName);
    string? selected = entry?.FileName;
    if (!string.Equals(selected, SelectedFileName, StringComparison.Ordinal))
    {
      SelectedFileName = selected;
      Changed?.Invoke(this, EventArgs.Empty);
    }
    return fileName == null || entry != null;
  }

  /// <summary>
  /// Gets the selected animation, parsed at the last scan.
  /// </summary>
  /// <param name="animation">The animation, when one is selected and valid.</param>
  /// <returns>True when a valid animation is selected.</returns>
  public bool TryGetSelected([NotNullWhen(true)] out MchAnimation? animation)
  {
    animation = SelectedEntry?.Animation;
    return animation != null;
  }

  /// <summary>
  /// Writes an animation to a file of the folder (replacing it), then rescans. The write goes to a temporary file
  /// first, so an interrupted save never leaves a half-written file.
  /// </summary>
  /// <param name="fileName">File name, with the <see cref="FileExtension"/> extension and no folders.</param>
  /// <param name="animation">Animation to write.</param>
  /// <returns>True when saved; otherwise false (the failure is logged).</returns>
  /// <exception cref="ArgumentException">The file name is not a plain <see cref="FileExtension"/> file name.</exception>
  /// <exception cref="ArgumentNullException"><paramref name="animation"/> is null.</exception>
  public bool Save(string fileName, MchAnimation animation)
  {
    ValidateFileName(fileName);
    ArgumentNullException.ThrowIfNull(animation);

    string path = Path.Combine(FolderPath, fileName);
    string tempPath = path + TempSuffix;
    try
    {
      string json = MchAnimationSerializer.Serialize(animation);
      Directory.CreateDirectory(FolderPath);
      File.WriteAllText(tempPath, json);
      File.Move(tempPath, path, overwrite: true);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Log.Error($"Machinima: Could not save \"{path}\" - {exception.Message}");
      TryDeleteTemp(tempPath);
      return false;
    }

    Rescan();
    return true;
  }

  /// <summary>
  /// Deletes an animation file, then rescans (which clears the selection if it was that file).
  /// </summary>
  /// <param name="fileName">File name of an entry.</param>
  /// <returns>True when deleted; otherwise false (the failure is logged).</returns>
  /// <exception cref="ArgumentException">The file name is not a plain <see cref="FileExtension"/> file name.</exception>
  public bool Delete(string fileName)
  {
    ValidateFileName(fileName);

    string path = Path.Combine(FolderPath, fileName);
    bool deleted;
    try
    {
      File.Delete(path);
      deleted = true;
      Log.Debug($"Machinima: Deleted \"{path}\".");
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Log.Error($"Machinima: Could not delete \"{path}\" - {exception.Message}");
      deleted = false;
    }

    Rescan();
    return deleted;
  }

  /// <summary>
  /// Tells whether a file name is a plain animation file name: no folders, the <see cref="FileExtension"/> extension
  /// and something before it.
  /// </summary>
  /// <param name="fileName">File name.</param>
  /// <returns>True when it is.</returns>
  public static bool IsValidFileName(string? fileName) =>
    !string.IsNullOrWhiteSpace(fileName)
    && string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal)
    && fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
    && fileName.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase)
    && fileName.Length > FileExtension.Length;

  /// <summary>
  /// Checks that a file name is a plain animation file name (<see cref="IsValidFileName"/>).
  /// </summary>
  /// <param name="fileName">File name.</param>
  /// <exception cref="ArgumentException">It is not.</exception>
  public static void ValidateFileName(string fileName)
  {
    if (!IsValidFileName(fileName))
      throw new ArgumentException($"\"{fileName}\" is not a plain {FileExtension} file name.", nameof(fileName));
  }

  /// <summary>
  /// Reads and parses one file into an entry; problems become an invalid entry.
  /// </summary>
  /// <param name="path">Full file path.</param>
  /// <returns>Entry.</returns>
  private static MchLibraryEntry ReadEntry(string path)
  {
    string fileName = Path.GetFileName(path);
    try
    {
      MchAnimation animation = MchAnimationSerializer.Deserialize(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));
      return new MchLibraryEntry(fileName, animation, null);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
    {
      Log.Warning($"Machinima: \"{fileName}\" is not a usable animation - {exception.Message}");
      return new MchLibraryEntry(fileName, null, exception.Message);
    }
  }

  /// <summary>
  /// Finds an entry by file name (case-insensitive, as Windows file names).
  /// </summary>
  /// <param name="fileName">File name.</param>
  /// <returns>The entry, or null.</returns>
  private MchLibraryEntry? Find(string fileName) =>
    _entries.FirstOrDefault(entry => string.Equals(entry.FileName, fileName, StringComparison.OrdinalIgnoreCase));

  /// <summary>
  /// Deletes a leftover temporary file; failures are ignored (best-effort cleanup after a failed save).
  /// </summary>
  /// <param name="path">File to delete.</param>
  private static void TryDeleteTemp(string path)
  {
    try
    {
      if (File.Exists(path)) File.Delete(path);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // Nothing more to do: the save itself was already reported as failed.
    }
  }
}
