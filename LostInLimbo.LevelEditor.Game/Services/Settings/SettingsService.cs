using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.Services.Settings.Data;

namespace LostInLimbo.LevelEditor.Services.Settings;

/// <summary>
/// Interface for the editor settings service.
/// </summary>
public interface ISettingsService
{
  /// <summary>
  /// What went wrong in the calls of <see cref="Load"/> so far; null when nothing did. Kept after a later good load.
  /// </summary>
  SettingsLoadIssues? LoadIssues { get; }

  /// <summary>
  /// Loads the saved settings. Problems are logged and added to <see cref="LoadIssues"/>.
  /// </summary>
  /// <returns>
  /// Saved settings, with defaults for sections that cannot be used; <see cref="DatEditorSettings.Default"/> if there is
  /// no file or nothing in it can be read.
  /// </returns>
  DatEditorSettings Load();

  /// <summary>
  /// Saves the settings, replacing the saved ones.
  /// </summary>
  /// <param name="settings">Settings to save.</param>
  /// <returns>True if saved, otherwise false (the failure is logged).</returns>
  bool Save(DatEditorSettings settings);
}

/// <summary>
/// Keeps the editor settings in one JSON file.
/// </summary>
/// <remarks>
/// The file location is given by the caller, so this class holds no machine-specific paths.
/// Saving writes a temporary file next to the target and then replaces the target, so an
/// interrupted save never leaves a half-written file. A file that could not be read completely is
/// copied before the first save replaces it, so no value in it is lost.
/// </remarks>
public sealed class SettingsService : GameServiceBase, ISettingsService
{
  /// <summary>Suffix of the temporary file written during a save.</summary>
  private const string TempSuffix = ".tmp";

  /// <summary>Extension of the copy kept of a file that could not be read completely.</summary>
  private const string BackupExtension = ".bad.json";

  /// <summary>Whether the file holds something that was not loaded, so the next save must copy it first.</summary>
  private bool _backUpBeforeSave;

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="filePath">Full path of the settings file.</param>
  /// <exception cref="ArgumentException"><paramref name="filePath"/> is null, empty or whitespace.</exception>
  public SettingsService(string filePath)
  {
    if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Settings file path must not be empty.", nameof(filePath));
    FilePath = Path.GetFullPath(filePath);
    BackupPath = Path.ChangeExtension(FilePath, BackupExtension);
  }

  /// <summary>Full path of the settings file.</summary>
  public string FilePath { get; }

  /// <summary>Full path of the copy kept of a file that could not be read completely.</summary>
  public string BackupPath { get; }

  /// <inheritdoc />
  public SettingsLoadIssues? LoadIssues { get; private set; }

  /// <inheritdoc />
  public DatEditorSettings Load()
  {
    if (!File.Exists(FilePath)) return DatEditorSettings.Default; // first start

    try
    {
      DatEditorSettings settings = EditorSettingsSerializer.Deserialize(File.ReadAllText(FilePath), out IReadOnlyList<string> problems);
      ReportProblems(problems, allReset: false);
      return settings;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
    {
      ReportProblems([exception.Message], allReset: true);
      return DatEditorSettings.Default;
    }
  }

  /// <summary>
  /// Logs the problems of one load, adds them to <see cref="LoadIssues"/> and makes the next save keep a copy of the file.
  /// </summary>
  /// <remarks>
  /// The file is loaded several times at startup, by different users of the settings. So a problem already known is not
  /// repeated, and a good load does not remove earlier problems: someone already got defaults because of them.
  /// </remarks>
  /// <param name="problems">Problems of this load; may be empty.</param>
  /// <param name="allReset">Whether this load gave only defaults.</param>
  private void ReportProblems(IReadOnlyList<string> problems, bool allReset)
  {
    IReadOnlyList<string> known = LoadIssues?.Problems ?? [];
    string[] added = [.. problems.Except(known)];
    foreach (string problem in added) Log.Warning($"Settings: Problem in \"{FilePath}\", using defaults for it - {problem}");

    if (problems.Count > 0) _backUpBeforeSave = true;
    if (known.Count + added.Length > 0) LoadIssues = new SettingsLoadIssues(FilePath, BackupPath, allReset, [.. known, .. added]);
  }

  /// <inheritdoc />
  public bool Save(DatEditorSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);

    string tempPath = FilePath + TempSuffix;
    try
    {
      string json = EditorSettingsSerializer.Serialize(settings);
      string? directory = Path.GetDirectoryName(FilePath);
      if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
      File.WriteAllText(tempPath, json);
      // If the copy fails, so does the save: the file stays, and the next save tries again.
      bool backUp = _backUpBeforeSave && File.Exists(FilePath);
      if (backUp) File.Copy(FilePath, BackupPath, overwrite: true);
      File.Move(tempPath, FilePath, overwrite: true);
      _backUpBeforeSave = false;
      if (backUp) Log.Info($"Settings: The file that could not be read completely was kept as \"{BackupPath}\"");
      return true;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
    {
      // Saving runs on shutdown: report it, but never crash because of it.
      Log.Error($"Settings: Could not save \"{FilePath}\" - {exception.Message}");
      TryDelete(tempPath);
      return false;
    }
  }

  /// <summary>
  /// Deletes a leftover temporary file, if any; failures are ignored (best-effort cleanup).
  /// </summary>
  /// <param name="path">File to delete.</param>
  private static void TryDelete(string path)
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
