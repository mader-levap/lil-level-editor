using System;
using System.IO;
using System.Linq;

namespace LostInLimbo.LevelEditor.AssetGen.Blender;

/// <summary>
/// Finds Blender on the computer.
/// </summary>
public static class BlenderFinder
{
  /// <summary>Environment variable with the path of <c>blender.exe</c>, for another version or place.</summary>
  public const string PathVariable = "LIL_BLENDER";

  /// <summary>Name of the program.</summary>
  private const string Program = "blender.exe";

  /// <summary>Beginning of the names of the folders of all versions, for example <c>Blender 5.3</c>.</summary>
  private const string VersionPrefix = "Blender ";

  /// <summary>
  /// Finds the program.
  /// </summary>
  /// <param name="fromVariable">Value of <see cref="PathVariable"/>; null or empty when it isn't set.</param>
  /// <param name="programs">Folder with the folders of all versions.</param>
  /// <returns>Path of the program: the one of the variable, or else of the newest version.</returns>
  /// <exception cref="AssetGenException">There is no Blender.</exception>
  public static string Find(string? fromVariable, string programs)
  {
    ArgumentNullException.ThrowIfNull(programs);
    if (!string.IsNullOrWhiteSpace(fromVariable))
      return File.Exists(fromVariable) ? fromVariable : throw new AssetGenException($"{PathVariable} says \"{fromVariable}\", but there is no such file.");

    string? newest = !Directory.Exists(programs) ? null : Directory.EnumerateDirectories(programs, VersionPrefix + "*")
      .Select(folder => (Program: Path.Combine(folder, Program), Version: VersionOf(folder)))
      .Where(candidate => candidate.Version != null && File.Exists(candidate.Program))
      .OrderByDescending(candidate => candidate.Version)
      .Select(candidate => candidate.Program)
      .FirstOrDefault();
    return newest ?? throw new AssetGenException($"Blender wasn't found in \"{programs}\". Say where {Program} is in the environment variable {PathVariable}.");
  }

  /// <summary>Folder where Blender's installer puts all versions.</summary>
  /// <returns>Path.</returns>
  public static string DefaultPrograms() =>
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Blender Foundation");

  /// <summary>
  /// Version of a Blender by its folder.
  /// </summary>
  /// <param name="folder">Path of the folder.</param>
  /// <returns>Version; null when the name says none.</returns>
  private static Version? VersionOf(string folder) =>
    Version.TryParse(Path.GetFileName(folder)[VersionPrefix.Length..], out Version? version) ? version : null;
}
