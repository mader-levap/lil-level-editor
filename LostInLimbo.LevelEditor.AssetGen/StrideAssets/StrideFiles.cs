using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Assets.Materials;
using Stride.Assets.Models;
using Stride.Core.Assets;
using Stride.Core.Assets.Yaml;
using Stride.Core.Diagnostics;
using Stride.Core.IO;
using Stride.Core.Reflection;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// Reads and writes Stride's files with its own serializer, so they look as if Game Studio had saved them.
/// </summary>
internal static class StrideFiles
{
  /// <summary>
  /// Makes the kinds of assets known to Stride, and the editor's own settings of materials. Without it, the serializer doesn't know their files.
  /// </summary>
  static StrideFiles()
  {
    foreach (System.Reflection.Assembly assembly in new[] { typeof(ModelAsset).Assembly, typeof(MaterialAsset).Assembly, typeof(TintedEnvironment).Assembly })
    {
      AssemblyRegistry.Register(assembly, AssemblyCommonCategories.Assets);
      RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
    }
  }

  /// <summary>
  /// Reads a file.
  /// </summary>
  /// <typeparam name="T">Kind of the asset, or the package.</typeparam>
  /// <param name="path">Path.</param>
  /// <returns>Asset, and what the serializer has to know when it saves it again.</returns>
  /// <exception cref="AssetGenException">The file can't be read as this kind.</exception>
  public static AssetLoadResult<T> Load<T>(string path)
  {
    var log = new LoggerResult();
    AssetLoadResult<T> result;
    try
    {
      result = AssetFileSerializer.Load<T>(path, log);
    }
    // The serializer throws many kinds, and each of them means that the file is wrong.
    catch (Exception exception) when (exception is not OutOfMemoryException)
    {
      throw new AssetGenException($"The file can't be read: {exception.Message}", exception);
    }
    // Stride only warns when it leaves out what it can't read. Saved again, that would be lost.
    if (Messages(log, LogMessageType.Warning) is { Length: > 0 } problems) throw new AssetGenException($"The file can't be read completely: {problems}");
    if (result.Asset is Asset asset && asset.Id == AssetId.Empty) throw new AssetGenException("The file can't be read: its id is missing or wrong.");
    return result;
  }

  /// <summary>
  /// Makes the content of a file, with the line endings of the file it replaces.
  /// </summary>
  /// <param name="path">Path the content is for.</param>
  /// <param name="asset">Asset, or the package.</param>
  /// <param name="metadata">What came with it when it was read; null for a new one.</param>
  /// <returns>Content.</returns>
  /// <exception cref="AssetGenException">The asset can't be written.</exception>
  public static byte[] Write(string path, object asset, AttachedYamlAssetMetadata? metadata)
  {
    var log = new LoggerResult();
    using var stream = new MemoryStream();
    AssetFileSerializer.Save(stream, asset, metadata, log);
    if (log.HasErrors) throw new AssetGenException($"{path} can't be written: {Messages(log, LogMessageType.Error)}");

    string text = Encoding.UTF8.GetString(stream.ToArray());
    string ending = !File.Exists(path) || File.ReadAllText(path).Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    return Encoding.UTF8.GetBytes(text.ReplaceLineEndings(ending));
  }

  /// <summary>
  /// Path of a source file as an asset stores it.
  /// </summary>
  /// <param name="assetFile">File of the asset.</param>
  /// <param name="source">Source file.</param>
  /// <returns>Relative path.</returns>
  public static UFile RelativeSource(string assetFile, string source) =>
    new(Path.GetRelativePath(Path.GetDirectoryName(assetFile)!, source).Replace('\\', '/'));

  /// <summary>
  /// Full path of the source file of an asset.
  /// </summary>
  /// <param name="assetFile">File of the asset.</param>
  /// <param name="source">Source as stored; null for none.</param>
  /// <returns>Path; null for none.</returns>
  public static string? FullSource(string assetFile, UFile? source) =>
    source is null || string.IsNullOrEmpty(source.ToString()) ? null : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(assetFile)!, source.ToString()));

  /// <summary>
  /// Messages of a log.
  /// </summary>
  /// <param name="log">Log.</param>
  /// <param name="level">Least important kind of message to take.</param>
  /// <returns>Text; empty when there are none.</returns>
  private static string Messages(LoggerResult log, LogMessageType level) =>
    string.Join(" ", log.Messages.Where(message => message.IsAtLeast(level)).Select(message => message.Text));
}
