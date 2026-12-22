namespace LostInLimbo.LevelEditor.Ui.Gum.Components.Log;

/// <summary>
/// Severity (or kind) of a status log entry; decides its color.
/// </summary>
public enum EnStatusSeverity
{
  /// <summary>Debug information.</summary>
  Debug,
  /// <summary>Neutral information.</summary>
  Info,
  /// <summary>Successful outcome.</summary>
  Success,
  /// <summary>Something went partly wrong.</summary>
  Warning,
  /// <summary>Failure.</summary>
  Error,
  /// <summary>Not a severity: a command that came from a tool, not from the user. Its color is used for nothing else.</summary>
  Tool,
}
