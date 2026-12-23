using System;
using System.IO;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result;

namespace LostInLimbo.LevelEditor.Services.Maps;

/// <summary>
/// Writes worlds to files in the library's binary world format (<see cref="LevelGenWorldSerializer"/>).
/// </summary>
/// <remarks>
/// Writes a temporary file next to the target and then moves it to the target, so a failed write leaves an existing file
/// as it was.
/// </remarks>
public static class WorldFileWriter
{
  /// <summary>Suffix of the temporary file.</summary>
  private const string TempSuffix = ".tmp";

  /// <summary>
  /// Writes a world.
  /// </summary>
  /// <param name="path">Full path of the file.</param>
  /// <param name="world">World; only read.</param>
  /// <param name="overwrite">Whether to replace an existing file.</param>
  /// <returns>Size of the file, in bytes.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
  /// <exception cref="ArgumentException">The world cannot be written by the library.</exception>
  /// <exception cref="IOException">The file cannot be written, or exists and must not be replaced.</exception>
  /// <exception cref="UnauthorizedAccessException">The file must not be written, or is a directory.</exception>
  public static long Write(string path, LilWorld world, bool overwrite = true)
  {
    ArgumentNullException.ThrowIfNull(world);

    string tempPath = path + TempSuffix;
    try
    {
      long size;
      using (FileStream stream = File.Create(tempPath))
      {
        LevelGenWorldSerializer.Write(world, stream);
        size = stream.Length;
      }
      File.Move(tempPath, path, overwrite);
      return size;
    }
    catch
    {
      TryDelete(tempPath);
      throw;
    }
  }

  /// <summary>
  /// Deletes a leftover temporary file; failures are ignored (the write already failed).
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
