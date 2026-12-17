using System;
using System.IO;

namespace LostInLimbo.LevelEditor.Services.Maps;

/// <summary>
/// Result of looking for a typed directory.
/// </summary>
/// <param name="Directory">Full path of the directory to use.</param>
/// <param name="IsCorrected">Whether it is not the directory that was asked for.</param>
public sealed record MapDirectoryResolution(string Directory, bool IsCorrected);

/// <summary>
/// Finds the existing directory closest to a typed one. Pure logic: the file system is asked through a function.
/// </summary>
public static class MapDirectoryResolver
{
  /// <summary>Length of a bare drive, for example <c>D:</c>.</summary>
  private const int BareDriveLength = 2;

  /// <summary>
  /// Resolves a typed directory: itself when it exists, otherwise its closest existing parent, otherwise the default
  /// directory (also for blank text, a relative path or text that is not a path).
  /// </summary>
  /// <param name="text">Typed path; surrounding quotes and <c>%VARIABLES%</c> are understood.</param>
  /// <param name="defaultDirectory">Full path of the default directory.</param>
  /// <param name="directoryExists">Tells whether a directory exists.</param>
  /// <returns>The directory to use.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="defaultDirectory"/> or <paramref name="directoryExists"/> is null.</exception>
  public static MapDirectoryResolution Resolve(string? text, string defaultDirectory, Func<string, bool> directoryExists)
  {
    ArgumentNullException.ThrowIfNull(defaultDirectory);
    ArgumentNullException.ThrowIfNull(directoryExists);

    string? wanted = Normalize(text);
    for (string? candidate = wanted; candidate != null; candidate = Path.GetDirectoryName(candidate))
    {
      if (directoryExists(candidate)) return new MapDirectoryResolution(candidate, candidate != wanted);
    }
    return new MapDirectoryResolution(defaultDirectory, true);
  }

  /// <summary>
  /// Cleans up a typed path.
  /// </summary>
  /// <param name="text">Typed path.</param>
  /// <returns>Full path without a trailing separator (except a drive root); null when the text is not an absolute path.</returns>
  private static string? Normalize(string? text)
  {
    string path = Environment.ExpandEnvironmentVariables((text ?? string.Empty).Trim().Trim('"').Trim());
    if (path.Length == BareDriveLength && char.IsAsciiLetter(path[0]) && path[1] == Path.VolumeSeparatorChar)
      path += Path.DirectorySeparatorChar; // "D:" alone would mean the current directory of that drive
    if (!Path.IsPathFullyQualified(path)) return null;

    try
    {
      return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
    catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
    {
      return null; // not a path at all: the caller falls back to the default directory
    }
  }
}
