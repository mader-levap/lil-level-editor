using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// Reads the theme catalog of new levels from its JSON files.
/// </summary>
/// <remarks>
/// The Game project copies <c>Resources/Game/AdvPlaceholder/Catalog/*.json</c> to <see cref="ContentFolder"/> in the output
/// folder. They are <see cref="AssetsFile"/>, <see cref="DegenerationFile"/> and one file per theme, named after its key, in the
/// format of the library's <see cref="LevelGenSerializer"/>. Only files of themes have names without <see cref="SharedPrefix"/>.
/// </remarks>
public static class CatalogFiles
{
  /// <summary>Folder (relative to the application base directory) that holds the files.</summary>
  public static readonly string ContentFolder = Path.Combine("LevelContent", "AdvPlaceholder", "Catalog");

  /// <summary>Beginning of the names of all files that are not themes, but shared by them.</summary>
  public const string SharedPrefix = "_";

  /// <summary>File of the boundary types, materials and assets.</summary>
  public const string AssetsFile = SharedPrefix + "assets.json";

  /// <summary>File of the degeneration data.</summary>
  public const string DegenerationFile = SharedPrefix + "degeneration.json";

  /// <summary>Pattern of all files of a catalog.</summary>
  private const string FilePattern = "*.json";

  /// <summary>Path the serializer gives for an error outside of all fields; it says nothing.</summary>
  private const string RootPath = "$";

  /// <summary>Where the serializer's error messages begin to tell the place, which is told in another way here.</summary>
  private static readonly string[] PlaceMarks = [" Path: ", " LineNumber: "];

  /// <summary>
  /// Resolves the absolute path of the folder with the editor's own catalog.
  /// </summary>
  /// <returns>Absolute path.</returns>
  public static string ResolveFolder() => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ContentFolder));

  /// <summary>
  /// Reads and checks a catalog. Files that are missing or wrong don't throw; all their problems are listed.
  /// </summary>
  /// <param name="folder">Folder with the files; subfolders are ignored.</param>
  /// <returns>The catalog, or why there is none.</returns>
  /// <exception cref="ArgumentException"><paramref name="folder"/> is null, empty or whitespace.</exception>
  public static LoadedCatalog Load(string folder)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(folder);
    if (!Directory.Exists(folder)) return LoadedCatalog.Unusable([$"The folder \"{folder}\" is missing."]);

    string[] files;
    try
    {
      files = Directory.EnumerateFiles(folder, FilePattern)
        .Select(path => Path.GetFileName(path))
        .Order(StringComparer.OrdinalIgnoreCase)
        .ToArray();
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      return LoadedCatalog.Unusable([$"The folder \"{folder}\" can't be read: {exception.Message}"]);
    }

    var problems = new List<string>();
    ThmAssets? assets = Read(folder, AssetsFile, LevelGenSerializer.DeserializeAssets, problems);
    ThmDegeneration? degeneration = Read(folder, DegenerationFile, LevelGenSerializer.DeserializeDegeneration, problems);
    // Probably a misspelled name; ignored, it would only seem to be used.
    foreach (string file in files.Where(file => IsShared(file) && !IsFile(file, AssetsFile) && !IsFile(file, DegenerationFile)))
      problems.Add($"{file}: Unknown file. With \"{SharedPrefix}\" begin only {AssetsFile} and {DegenerationFile}; the file of a theme has the name of its key.");

    string[] themeFiles = files.Where(file => !IsShared(file)).ToArray();
    var themes = new List<ThmTheme>();
    foreach (string file in themeFiles)
    {
      if (Read(folder, file, LevelGenSerializer.DeserializeTheme, problems) is not { } theme) continue;
      themes.Add(theme);
      if (!string.Equals(Path.GetFileNameWithoutExtension(file), theme.Key, StringComparison.OrdinalIgnoreCase))
        problems.Add($"{file}: The theme's key is \"{theme.Key}\", but it must be the name of the file.");
    }
    if (themeFiles.Length == 0) problems.Add("There is no file of a theme (<key of the theme>.json).");

    // With a part missing, everything that refers to it would be reported as well.
    if (assets == null || degeneration == null || themes.Count < themeFiles.Length) return LoadedCatalog.Unusable(problems);
    return Check(assets, degeneration, themes, problems);
  }

  /// <summary>
  /// Checks the parts together and makes the catalog of them.
  /// </summary>
  /// <param name="assets">Boundary types, materials and assets.</param>
  /// <param name="degeneration">Degeneration data.</param>
  /// <param name="themes">Themes.</param>
  /// <param name="problems">Problems found so far.</param>
  /// <returns>The catalog, or why there is none.</returns>
  private static LoadedCatalog Check(ThmAssets assets, ThmDegeneration degeneration, IReadOnlyList<ThmTheme> themes, IReadOnlyList<string> problems)
  {
    try
    {
      // An issue names its entry itself, for example "assets/<key>/light".
      LilResult result = ThemeCatalogValidation.Validate(assets, degeneration, themes);
      string[] warnings = result.Issues.Where(issue => !issue.IsError).Select(issue => issue.Message).ToArray();
      string[] all = [.. problems, .. result.Issues.Where(issue => issue.IsError).Select(issue => issue.Message)];
      return all.Length > 0
        ? LoadedCatalog.Unusable(all, warnings)
        : LoadedCatalog.Usable(ThmCatalog.Create(assets, degeneration, themes), warnings);
    }
    catch (ArgumentException exception)
    {
      // For example two keys that differ only in case.
      return LoadedCatalog.Unusable([.. problems, MessageOf(exception)]);
    }
  }

  /// <summary>
  /// Reads one file.
  /// </summary>
  /// <typeparam name="T">Data class.</typeparam>
  /// <param name="folder">Folder of the file.</param>
  /// <param name="file">File name.</param>
  /// <param name="deserialize">Reads the text; throws <see cref="ArgumentException"/> when it is wrong.</param>
  /// <param name="problems">Gets the problem if there is one.</param>
  /// <returns>Data; null when there is a problem.</returns>
  private static T? Read<T>(string folder, string file, Func<string, T> deserialize, List<string> problems) where T : class
  {
    try
    {
      return deserialize(File.ReadAllText(Path.Combine(folder, file)));
    }
    catch (FileNotFoundException)
    {
      problems.Add($"{file}: The file is missing.");
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      problems.Add($"{file}: The file can't be read: {exception.Message}");
    }
    catch (ArgumentException exception)
    {
      problems.Add($"{file}{DescribeError(exception)}");
    }
    return null;
  }

  /// <summary>
  /// Describes why the text of a file is wrong.
  /// </summary>
  /// <param name="exception">Exception of the serializer.</param>
  /// <returns>For example <c>, line 5: 'x' is an invalid start of a value. ($.materials)</c>, to follow the file name.</returns>
  private static string DescribeError(ArgumentException exception)
  {
    if (exception.InnerException is not JsonException { LineNumber: { } line } error) return $": {MessageOf(exception)}";

    string message = error.Message;
    foreach (string mark in PlaceMarks)
    {
      int start = message.LastIndexOf(mark, StringComparison.Ordinal);
      if (start > 0) message = message[..start];
    }
    string place = error.Path is null or "" or RootPath ? string.Empty : $" ({error.Path})";
    return $", line {line + 1}: {message}{place}"; // .NET counts lines from 0, editors from 1
  }

  /// <summary>
  /// Message of an exception without the parameter's name, which says nothing about the files.
  /// </summary>
  /// <param name="exception">Exception.</param>
  /// <returns>Message.</returns>
  private static string MessageOf(ArgumentException exception)
  {
    string suffix = $" (Parameter '{exception.ParamName}')";
    return exception.Message.EndsWith(suffix, StringComparison.Ordinal) ? exception.Message[..^suffix.Length] : exception.Message;
  }

  /// <summary>
  /// Whether a file is shared by the themes, by its name.
  /// </summary>
  /// <param name="file">File name.</param>
  /// <returns>True when it is, false for the file of a theme.</returns>
  private static bool IsShared(string file) => file.StartsWith(SharedPrefix, StringComparison.Ordinal);

  /// <summary>
  /// Whether a file has the given name, as Windows compares names.
  /// </summary>
  /// <param name="file">File name.</param>
  /// <param name="name">Expected name.</param>
  /// <returns>True when it does.</returns>
  private static bool IsFile(string file, string name) => string.Equals(file, name, StringComparison.OrdinalIgnoreCase);
}
