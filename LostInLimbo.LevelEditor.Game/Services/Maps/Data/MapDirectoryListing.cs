using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.Maps.Data;

/// <summary>
/// What the Maps panel shows of one directory.
/// </summary>
/// <param name="Directory">Full path of the directory.</param>
/// <param name="Parent">Full path of the directory above; null for a drive root.</param>
/// <param name="Directories">Names of the subdirectories, sorted ignoring case.</param>
/// <param name="Files">Names of the map files (with extension), sorted ignoring case.</param>
public sealed record MapDirectoryListing(
  string Directory, string? Parent, IReadOnlyList<string> Directories, IReadOnlyList<string> Files);
