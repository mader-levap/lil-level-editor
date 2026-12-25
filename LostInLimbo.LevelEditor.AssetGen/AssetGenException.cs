using System;

namespace LostInLimbo.LevelEditor.AssetGen;

/// <summary>
/// Something the user has to correct, such as a wrong id or a missing file. The message is shown as it is, without a stack trace.
/// </summary>
/// <param name="message">What is wrong.</param>
/// <param name="inner">Cause; null when there is none.</param>
public class AssetGenException(string message, Exception? inner = null) : Exception(message, inner);
