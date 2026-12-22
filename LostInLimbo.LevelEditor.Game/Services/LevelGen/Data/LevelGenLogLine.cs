namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// One line of the level generation status log.
/// </summary>
/// <param name="Severity">Severity name (Debug, Info, Success, Warning, Error), or Tool for the line that names a command of a tool.</param>
/// <param name="Text">Text.</param>
public sealed record LevelGenLogLine(string Severity, string Text);
