using System;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Maps.Data;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// Operates level generation the way the user does with the level generation panel, for callers that are not the UI
/// (world inspection). Buttons, forms, camera framing and status log follow. Game thread only.
/// </summary>
/// <remarks>
/// Registered as a service while the UI exists. Use this and not <see cref="ILevelGenService"/> to give commands: the
/// panel does not notice runs it did not start itself.
/// </remarks>
public interface ILevelGenControl
{
  /// <summary>Raised after a line was added to the status log.</summary>
  event EventHandler<LevelGenLogLine>? LogLineAdded;

  /// <summary>
  /// Gets whether nothing is going on: no loop, no run whose outcome is not reported yet, and the level on screen
  /// follows the current generation state.
  /// </summary>
  bool IsSettled { get; }

  /// <summary>
  /// Gives a command. It is accepted exactly when its button is enabled.
  /// </summary>
  /// <param name="command">Command.</param>
  /// <param name="inputs">
  /// Form values to change first; only for commands that start a new run. Null or empty leaves the forms as they are.
  /// </param>
  /// <returns>What became of it. Accepted means begun: the run goes on in the background.</returns>
  LevelGenCommandResult Execute(EnLevelGenCommand command, LevelGenCommandInputs? inputs = null);

  /// <summary>
  /// Shows a map read from a file instead of the current one.
  /// </summary>
  /// <param name="map">Map; its world must not be changed afterwards.</param>
  /// <returns>What became of it.</returns>
  LevelGenCommandResult ImportMap(ImportedMap map);

  /// <summary>
  /// Tells the user, in the status log, that a tool wrote the current map to a file.
  /// </summary>
  /// <param name="filePath">Path of the written file.</param>
  void ReportToolExport(string filePath);

  /// <summary>
  /// Tells the user, in the status log, that a tool changes options.
  /// </summary>
  /// <param name="changes">Options and their new values, for example <c>vSync = false</c>.</param>
  void ReportToolOptions(string changes);
}
