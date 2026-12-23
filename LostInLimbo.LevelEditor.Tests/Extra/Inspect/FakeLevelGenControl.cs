using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Maps.Data;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Scriptable <see cref="ILevelGenControl"/>: records the commands and answers what the test set.
/// </summary>
internal sealed class FakeLevelGenControl : ILevelGenControl
{
  /// <inheritdoc />
  public event EventHandler<LevelGenLogLine>? LogLineAdded;

  /// <inheritdoc />
  public bool IsSettled { get; set; } = true;

  /// <summary>Commands given, in order.</summary>
  public List<EnLevelGenCommand> Commands { get; } = [];

  /// <summary>Inputs of the last command.</summary>
  public LevelGenCommandInputs? LastInputs { get; private set; }

  /// <summary>Imported maps, in order.</summary>
  public List<ImportedMap> Imports { get; } = [];

  /// <summary>What happens on a command; its result is returned. Accepts everything by default.</summary>
  public Func<EnLevelGenCommand, LevelGenCommandResult> OnCommand { get; set; } = _ => LevelGenCommandResult.Accepted;

  /// <summary>Gets whether somebody listens to the log.</summary>
  public bool HasListeners => LogLineAdded != null;

  /// <summary>
  /// Adds a log line.
  /// </summary>
  /// <param name="text">Text.</param>
  public void Log(string text) => LogLineAdded?.Invoke(this, new LevelGenLogLine("Info", text));

  /// <inheritdoc />
  public LevelGenCommandResult Execute(EnLevelGenCommand command, LevelGenCommandInputs? inputs = null)
  {
    Commands.Add(command);
    if (inputs != null) LastInputs = inputs;
    Log(command.ToString());
    return OnCommand(command);
  }

  /// <inheritdoc />
  public LevelGenCommandResult ImportMap(ImportedMap map)
  {
    Imports.Add(map);
    return LevelGenCommandResult.Accepted;
  }

  /// <summary>Files reported as exported, in order.</summary>
  public List<string> Exports { get; } = [];

  /// <inheritdoc />
  public void ReportToolExport(string filePath) => Exports.Add(filePath);

  /// <summary>Changes of options reported, in order.</summary>
  public List<string> OptionChanges { get; } = [];

  /// <inheritdoc />
  public void ReportToolOptions(string changes) => OptionChanges.Add(changes);
}
