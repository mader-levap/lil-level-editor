namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// What became of a command given through <see cref="ILevelGenControl"/>.
/// </summary>
/// <param name="Outcome">Outcome.</param>
/// <param name="Reason">Why the command was not accepted, as a sentence; null when it was.</param>
public sealed record LevelGenCommandResult(EnLevelGenCommandOutcome Outcome, string? Reason)
{
  /// <summary>Gets the result of an accepted command.</summary>
  public static LevelGenCommandResult Accepted { get; } = new(EnLevelGenCommandOutcome.Accepted, null);

  /// <summary>
  /// Creates the result of a command that is not possible now.
  /// </summary>
  /// <param name="reason">Reason, as a sentence.</param>
  /// <returns>Result.</returns>
  public static LevelGenCommandResult Refused(string reason) => new(EnLevelGenCommandOutcome.Refused, reason);

  /// <summary>
  /// Creates the result of a command with unusable inputs.
  /// </summary>
  /// <param name="reason">Reason, as a sentence.</param>
  /// <returns>Result.</returns>
  public static LevelGenCommandResult InvalidInputs(string reason) => new(EnLevelGenCommandOutcome.InvalidInputs, reason);
}

/// <summary>Outcome of a command given through <see cref="ILevelGenControl"/>.</summary>
public enum EnLevelGenCommandOutcome
{
  /// <summary>The command is being (or was) carried out.</summary>
  Accepted,
  /// <summary>The command is not possible in the current state, or it failed.</summary>
  Refused,
  /// <summary>The inputs are wrong in every state.</summary>
  InvalidInputs,
}
