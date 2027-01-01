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
/// Reads a theme catalog of new levels from its JSON files.
/// </summary>
/// <remarks>
/// The Game project copies <c>Resources/Game/&lt;folder&gt;/Catalog/*.json</c> to the output folder (<see cref="ContentFolderOf"/>),
/// one folder for each catalog of <see cref="ThemeCatalogs"/>. The files are <see cref="AssetsFile"/>, any number of files
/// <c>_assets-&lt;name&gt;.json</c> that are joined with it (<see cref="AssetsParts"/>), <see cref="DegenerationFile"/> and one file per
/// theme, named after its key, in the format of the library's <see cref="LevelGenSerializer"/>. Only files of themes have names without
/// <see cref="SharedPrefix"/>.
/// </remarks>
public static class CatalogFiles
{
  /// <summary>Folder (relative to the application base directory) with everything that levels need.</summary>
  private const string ContentRoot = "LevelContent";

  /// <summary>Folder of the catalog in the content folder of each catalog.</summary>
  private const string CatalogFolder = "Catalog";

  /// <summary>Beginning of the names of all files that are not themes, but shared by them.</summary>
  public const string SharedPrefix = "_";

  /// <summary>File of the id, boundary types, materials and assets, as far as they are in no other file.</summary>
  public const string AssetsFile = AssetsParts.MainFile;

  /// <summary>File of the degeneration data.</summary>
  public const string DegenerationFile = SharedPrefix + "degeneration.json";

  /// <summary>Pattern of all files of a catalog.</summary>
  private const string FilePattern = "*.json";

  /// <summary>Path the serializer gives for an error outside of all fields; it says nothing.</summary>
  private const string RootPath = "$";

  /// <summary>Where the serializer's error messages begin to tell the place, which is told in another way here.</summary>
  private static readonly string[] PlaceMarks = [" Path: ", " LineNumber: "];

  /// <summary>
  /// Tells where the files of a catalog are.
  /// </summary>
  /// <param name="source">The catalog.</param>
  /// <returns>Path relative to the application base directory.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
  public static string ContentFolderOf(ThemeCatalogSource source)
  {
    ArgumentNullException.ThrowIfNull(source);
    return Path.Combine(ContentRoot, source.Folder, CatalogFolder);
  }

  /// <summary>
  /// Reads and checks one of the editor's catalogs (see <see cref="Load(string, string)"/>).
  /// </summary>
  /// <param name="source">The catalog.</param>
  /// <returns>The catalog, or why there is none.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
  public static LoadedCatalog Load(ThemeCatalogSource source) =>
    Load(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ContentFolderOf(source))), source.Id);

  /// <summary>
  /// Reads and checks a catalog. Files that are missing or wrong don't throw; all their problems are listed.
  /// </summary>
  /// <param name="folder">Folder with the files; subfolders are ignored.</param>
  /// <param name="id">Id the catalog must have, in any case: levels made from it are recognized by it.</param>
  /// <returns>The catalog, or why there is none.</returns>
  /// <exception cref="ArgumentException">An argument is null, empty or whitespace.</exception>
  public static LoadedCatalog Load(string folder, string id)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(folder);
    ArgumentException.ThrowIfNullOrWhiteSpace(id);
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
    ThmAssets? assets = ReadAssets(folder, files, problems);
    ThmDegeneration? degeneration = Read(folder, DegenerationFile, LevelGenSerializer.DeserializeDegeneration, problems);
    // A missing id is reported by the library's checks.
    if (assets is { Id.Length: > 0 } && !string.Equals(assets.Id, id, StringComparison.OrdinalIgnoreCase))
      problems.Add($"{AssetsFile}: The catalog's id is \"{assets.Id}\", but it must be \"{id}\".");
    // Probably a misspelled name; ignored, it would only seem to be used.
    foreach (string file in files.Where(file => IsShared(file) && !AssetsParts.IsPart(file) && !IsFile(file, DegenerationFile)))
      problems.Add($"{file}: Unknown file. With \"{SharedPrefix}\" begin only {AssetsFile}, _assets-<name>.json and {DegenerationFile}; the file of a theme has the name of its key.");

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
  /// Reads all files with assets and joins them.
  /// </summary>
  /// <param name="folder">Folder of the files.</param>
  /// <param name="files">Names of all files in it.</param>
  /// <param name="problems">Gets the problems of each file, and what two files have.</param>
  /// <returns>Assets; null when there is a problem.</returns>
  private static ThmAssets? ReadAssets(string folder, IReadOnlyList<string> files, List<string> problems)
  {
    // The main file is read even when it is missing, so that this is told.
    string[] names = [AssetsFile, .. files.Where(file => AssetsParts.IsPart(file) && !IsFile(file, AssetsFile))];
    var parts = new List<(string File, ThmAssets Assets)>();
    foreach (string name in names)
      if (Read(folder, name, LevelGenSerializer.DeserializeAssets, problems) is { } part) parts.Add((name, part));
    if (parts.Count < names.Length) return null;
    try
    {
      return AssetsParts.Join(parts);
    }
    catch (ArgumentException exception)
    {
      problems.Add(MessageOf(exception));
      return null;
    }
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
