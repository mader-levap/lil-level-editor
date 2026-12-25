namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// The program was called in a wrong way.
/// </summary>
/// <param name="message">What is wrong.</param>
public sealed class UsageException(string message) : AssetGenException(message);
