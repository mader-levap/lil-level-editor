using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Graph;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config.Graph.Validator;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Services.Maps;

/// <summary>
/// Interface for reading and writing map files.
/// </summary>
/// <remarks>
/// Failures are thrown (<see cref="IOException"/>, <see cref="UnauthorizedAccessException"/>, ...), so the caller can
/// tell the user. <see cref="Read"/> and <see cref="Write"/> may run on any thread.
/// </remarks>
public interface IMapFileService
{
  /// <summary>Gets the full path of the directory used when no other one is known.</summary>
  string DefaultDirectory { get; }

  /// <summary>
  /// Finds the directory to show for a typed one (see <see cref="MapDirectoryResolver.Resolve"/>). Creates
  /// <see cref="DefaultDirectory"/> when it is missing.
  /// </summary>
  /// <param name="text">Typed path; null or blank means the default directory.</param>
  /// <returns>The directory to use.</returns>
  MapDirectoryResolution Resolve(string? text);

  /// <summary>
  /// Lists the subdirectories and map files of a directory. Entries that are both hidden and system are left out.
  /// </summary>
  /// <param name="directory">Full path of the directory.</param>
  /// <returns>Listing.</returns>
  /// <exception cref="IOException">The directory is missing or cannot be read.</exception>
  /// <exception cref="UnauthorizedAccessException">Access is denied.</exception>
  MapDirectoryListing List(string directory);

  /// <summary>
  /// Whether a file exists.
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  /// <returns>True when it exists.</returns>
  bool Exists(string path);

  /// <summary>
  /// Reads a map file, validates the map and checks whether its generation can be continued. Neither fails the read.
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  /// <returns>The map.</returns>
  /// <exception cref="IOException">The file is missing or cannot be read.</exception>
  /// <exception cref="UnauthorizedAccessException">Access is denied.</exception>
  /// <exception cref="InvalidDataException">The file is not a map file of the supported version, or it is damaged.</exception>
  ImportedMap Read(string path);

  /// <summary>
  /// Writes a map file, replacing an existing one. A failed write leaves the existing file as it was.
  /// </summary>
  /// <param name="path">Full path of the file; its directory must exist.</param>
  /// <param name="world">World to write; only read.</param>
  /// <exception cref="IOException">The file cannot be written.</exception>
  /// <exception cref="UnauthorizedAccessException">Access is denied.</exception>
  /// <exception cref="ArgumentException">The world cannot be written by the library.</exception>
  void Write(string path, LilWorld world);
}

/// <summary>
/// Reads and writes map files in the library's binary world format (<see cref="LevelGenWorldSerializer"/>).
/// </summary>
/// <remarks>The default directory is given by the caller, so this class holds no machine-specific paths.</remarks>
public sealed class MapFileService : GameServiceBase, IMapFileService
{
  /// <summary>Suffix of the temporary file written during <see cref="Write"/>.</summary>
  private const string TempSuffix = ".tmp";

  /// <summary>Attributes of entries Windows itself hides (for example <c>$RECYCLE.BIN</c>).</summary>
  private const FileAttributes ProtectedAttributes = FileAttributes.Hidden | FileAttributes.System;

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="defaultDirectory">Directory used when no other one is known; created when first needed.</param>
  /// <exception cref="ArgumentException"><paramref name="defaultDirectory"/> is null, empty or whitespace.</exception>
  public MapFileService(string defaultDirectory)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(defaultDirectory);
    DefaultDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(defaultDirectory));
  }

  /// <inheritdoc />
  public string DefaultDirectory { get; }

  /// <inheritdoc />
  public MapDirectoryResolution Resolve(string? text)
  {
    try
    {
      Directory.CreateDirectory(DefaultDirectory); // does nothing when it exists
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // Other directories still work; listing the default one reports the problem to the user.
      Log.Error($"Maps: Could not create \"{DefaultDirectory}\" - {exception.Message}");
    }
    return MapDirectoryResolver.Resolve(text, DefaultDirectory, Directory.Exists);
  }

  /// <inheritdoc />
  public MapDirectoryListing List(string directory)
  {
    var info = new DirectoryInfo(directory);
    // The default options would silently skip what cannot be read; an unreadable directory must be reported.
    var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
    string[] directories = Names(info.EnumerateDirectories("*", options));
    string[] files = Names(info.EnumerateFiles("*", options).Where(file => MapFileName.IsMapFile(file.Name)));
    return new MapDirectoryListing(info.FullName, info.Parent?.FullName, directories, files);
  }

  /// <inheritdoc />
  public bool Exists(string path) => File.Exists(path);

  /// <inheritdoc />
  public ImportedMap Read(string path)
  {
    using var stream = new MemoryStream(File.ReadAllBytes(path), writable: false);
    LilWorld world = LevelGenWorldSerializer.Read(stream);
    LevelGenSession.CanRestore(world, out string? continueProblem);
    return new ImportedMap(path, world, Validate(world), continueProblem);
  }

  /// <inheritdoc />
  public void Write(string path, LilWorld world)
  {
    ArgumentNullException.ThrowIfNull(world);

    string tempPath = path + TempSuffix;
    try
    {
      using (FileStream stream = File.Create(tempPath)) LevelGenWorldSerializer.Write(world, stream);
      File.Move(tempPath, path, overwrite: true);
    }
    catch
    {
      TryDelete(tempPath);
      throw;
    }
  }

  /// <summary>
  /// Validates the parts of a world that generation has finished: a map exported from a paused run has no complete
  /// graph or map yet, and checking those would only report that.
  /// </summary>
  /// <param name="world">World.</param>
  /// <returns>Issues, graph first.</returns>
  private static IReadOnlyList<LilIssue> Validate(LilWorld world)
  {
    var issues = new List<LilIssue>();
    // A graph that failed validation stays in the Graph phase, but has nodes.
    if (world.Phase > EnPhase.Graph || world.Graph.Nodes.Count > 0)
      issues.AddRange(LevelGraphValidation.Validate(world, CnfValidGraphOpt.DefEnabled).Issues);
    if (world.Phase >= EnPhase.Finalization)
      issues.AddRange(LevelMapValidation.Validate(world, CnfValidMapOpt.DefEnabled).Issues);
    return issues;
  }

  /// <summary>
  /// Sorted names of directory entries, without protected ones.
  /// </summary>
  /// <param name="entries">Entries.</param>
  /// <returns>Names, sorted ignoring case.</returns>
  private static string[] Names(IEnumerable<FileSystemInfo> entries) => entries
    .Where(entry => (entry.Attributes & ProtectedAttributes) != ProtectedAttributes)
    .Select(entry => entry.Name)
    .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
    .ThenBy(name => name, StringComparer.Ordinal)
    .ToArray();

  /// <summary>
  /// Deletes a leftover temporary file; failures are ignored, because the write itself is already reported as failed.
  /// </summary>
  /// <param name="path">File to delete.</param>
  private static void TryDelete(string path)
  {
    try
    {
      File.Delete(path);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // Best-effort cleanup.
    }
  }
}
