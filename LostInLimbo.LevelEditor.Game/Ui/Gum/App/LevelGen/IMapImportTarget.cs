using LostInLimbo.LevelEditor.Services.Maps.Data;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;

/// <summary>
/// What the Maps panel needs from level generation: putting an imported map in place of the current one, and the status
/// log. Implemented by <see cref="LevelGenTransport"/>, which knows whether a run or loop is in progress;
/// <see cref="GumLevelGenPanel"/> passes the calls on to it.
/// </summary>
public interface IMapImportTarget
{
  /// <summary>Gets whether a map can be imported now: no run, pending request or loop. A paused run does not block.</summary>
  bool CanImport { get; }

  /// <summary>
  /// Shows an imported map instead of the current one, frames it and logs it.
  /// </summary>
  /// <param name="map">Map to show.</param>
  /// <returns>True when shown; false when refused (see <see cref="CanImport"/>), and the current map stays.</returns>
  bool Import(ImportedMap map);

  /// <summary>
  /// Logs a successful export.
  /// </summary>
  /// <param name="filePath">Path of the written file.</param>
  void ReportExport(string filePath);
}
