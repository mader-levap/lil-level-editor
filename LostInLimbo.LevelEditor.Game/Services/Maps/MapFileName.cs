using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace LostInLimbo.LevelEditor.Services.Maps;

/// <summary>
/// Rules for map file names. Users type names without the extension; it is added here.
/// </summary>
public static class MapFileName
{
  /// <summary>Extension of map files.</summary>
  public const string Extension = ".lilmap";

  /// <summary>Names Windows reserves for devices, whatever the extension.</summary>
  private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
  {
    "CON", "PRN", "AUX", "NUL",
    "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
    "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
  };

  /// <summary>
  /// Turns a typed name into a file name.
  /// </summary>
  /// <param name="text">Typed name; surrounding spaces and a typed <see cref="Extension"/> are dropped.</param>
  /// <param name="fileName">File name with exactly one <see cref="Extension"/>; null when the name cannot be used.</param>
  /// <param name="problem">Why the name cannot be used; null when it can.</param>
  /// <returns>True when the name can be used.</returns>
  public static bool TryCreate(string? text, [NotNullWhen(true)] out string? fileName, [NotNullWhen(false)] out string? problem)
  {
    fileName = null;
    string name = WithoutExtension((text ?? string.Empty).Trim()).Trim();
    if (name.Length == 0)
    {
      problem = "Enter a file name.";
      return false;
    }
    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
    {
      problem = $"\"{name}\" contains characters that are not allowed in a file name.";
      return false;
    }
    if (ReservedNames.Contains(name.Split('.')[0].Trim()))
    {
      problem = $"\"{name}\" is a name reserved by Windows.";
      return false;
    }

    fileName = name + Extension;
    problem = null;
    return true;
  }

  /// <summary>
  /// Whether a file name has the map extension (case ignored).
  /// </summary>
  /// <param name="fileName">File name.</param>
  /// <returns>True for a map file name.</returns>
  public static bool IsMapFile(string fileName) => fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Drops the map extension, if there is one.
  /// </summary>
  /// <param name="fileName">File name.</param>
  /// <returns>Name as the user types it.</returns>
  public static string WithoutExtension(string fileName) => IsMapFile(fileName) ? fileName[..^Extension.Length] : fileName;
}
