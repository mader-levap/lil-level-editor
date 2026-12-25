namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Something a check found.
/// </summary>
/// <param name="IsError">Whether it has to be corrected; false for a warning.</param>
/// <param name="Subject">File or entry of the catalog it is about.</param>
/// <param name="Message">What is wrong.</param>
public sealed record Finding(bool IsError, string Subject, string Message)
{
  /// <summary>
  /// Makes an error.
  /// </summary>
  /// <param name="subject">File or entry of the catalog.</param>
  /// <param name="message">What is wrong.</param>
  /// <returns>Finding.</returns>
  public static Finding Error(string subject, string message) => new(true, subject, message);

  /// <summary>
  /// Makes a warning.
  /// </summary>
  /// <param name="subject">File or entry of the catalog.</param>
  /// <param name="message">What is odd.</param>
  /// <returns>Finding.</returns>
  public static Finding Warning(string subject, string message) => new(false, subject, message);

  /// <inheritdoc/>
  public override string ToString() => $"{(IsError ? "error" : "warning")}: {Subject}: {Message}";
}
