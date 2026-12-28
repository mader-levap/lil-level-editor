using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;

namespace LostInLimbo.LevelEditor.Services.Settings;

/// <summary>
/// Converts editor settings to and from JSON text.
/// </summary>
/// <remarks>
/// <para>
/// Follows the library's JSON conventions (camelCase names, indented output, enums as member
/// names, case-insensitive reading), with two deliberate differences: unknown members are
/// ignored, so older and newer editor builds can share one file, and missing sections keep their
/// defaults.
/// </para>
/// <para>
/// Every section is read on its own, so a problem in one never discards the others: a section with an unreadable value,
/// a null section, and unusable properties (including another config version) get their defaults; out-of-range options
/// are corrected (<c>Sanitized</c>). Each such problem is reported to the caller. Only a file of which nothing can be
/// used is rejected. Values that can only be judged when they are restored (camera pose, animation file, maps directory,
/// overlay and tab names, theme catalog and realizers) are read as they are.
/// </para>
/// <para>Only strings cross this boundary; file reading and writing stay with the callers.</para>
/// </remarks>
public static class EditorSettingsSerializer
{
  /// <summary>Serializer options shared by reading and writing, so the format stays consistent.</summary>
  private static readonly JsonSerializerOptions Options = new()
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
  };

  /// <summary>
  /// Serializes settings into JSON.
  /// </summary>
  /// <param name="settings">Settings to write; the level generation forms are validated first.</param>
  /// <returns>JSON text.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// The level generation or UI section is null, or the properties, the configuration form or the start form are invalid.
  /// </exception>
  public static string Serialize(DatEditorSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    Validate(settings);
    return JsonSerializer.Serialize(settings, Options);
  }

  #region Reading

  /// <summary>
  /// Deserializes JSON into settings, ignoring which problems were found.
  /// </summary>
  /// <param name="json">JSON text written by <see cref="Serialize"/> or by hand.</param>
  /// <returns>Settings; missing and unusable sections have their defaults.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
  /// <exception cref="ArgumentException">Nothing in the JSON can be used (see the other overload).</exception>
  public static DatEditorSettings Deserialize(string json) => Deserialize(json, out _);

  /// <summary>
  /// Deserializes JSON into settings, section by section.
  /// </summary>
  /// <param name="json">JSON text written by <see cref="Serialize"/> or by hand.</param>
  /// <param name="problems">
  /// One line per section that got its defaults and per section with corrected values: place in the file, then the
  /// reason. Empty when everything was read; missing sections and unknown members are not problems.
  /// </param>
  /// <returns>Settings; missing and unusable sections have their defaults.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="json"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// Nothing in the JSON can be used: it is empty, malformed or not an object, or has a different settings version.
  /// </exception>
  public static DatEditorSettings Deserialize(string json, out IReadOnlyList<string> problems)
  {
    ArgumentNullException.ThrowIfNull(json);
    // No parameter names in these exceptions: their messages are shown to the user.
    if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("The file is empty.");

    var found = new List<string>();
    try
    {
      using JsonDocument document = JsonDocument.Parse(json);
      DatEditorSettings settings = ReadSettings(document.RootElement, found);
      problems = found;
      return settings;
    }
    catch (Exception exception) when (exception is JsonException or InvalidOperationException)
    {
      // InvalidOperationException: a member name with a broken Unicode escape.
      throw new ArgumentException($"The file is not valid JSON: {exception.Message}", exception);
    }
  }

  /// <summary>
  /// Reads the whole file. Every section of <see cref="DatEditorSettings"/> must be listed here.
  /// </summary>
  /// <param name="root">Root element.</param>
  /// <param name="problems">Receives the problems found.</param>
  /// <returns>Settings.</returns>
  /// <exception cref="ArgumentException">The root is not an object, or the settings version is not the current one.</exception>
  private static DatEditorSettings ReadSettings(JsonElement root, List<string> problems)
  {
    if (root.ValueKind != JsonValueKind.Object) throw new ArgumentException("The file does not hold a JSON object.");
    CheckSettingsVersion(root);

    JsonElement? levelGen = ReadGroup(root, "levelGen", problems);
    JsonElement? options = ReadGroup(root, "options", problems);
    return new DatEditorSettings
    {
      LevelGen = new DatLevelGenSettings
      {
        Catalog = ReadSection(levelGen, "levelGen.", "catalog", DatLevelGenSettings.Default.Catalog, problems),
        Properties = ReadSection(levelGen, "levelGen.", "properties", PropMain.Default, problems, FindProblem),
        Configuration = ReadSection(levelGen, "levelGen.", "configuration", DatConfigFormSettings.Default, problems, FindProblem),
        Start = ReadSection(levelGen, "levelGen.", "start", DatStartFormSettings.Default, problems, FindProblem),
      },
      Ui = ReadSection(root, "", "ui", DatUiSettings.Default, problems),
      Options = new DatOptions
      {
        Controls = ReadSection(options, "options.", "controls", DatControlsOptions.Default, problems,
                               correct: controls => controls.Sanitized()),
        Graphics = ReadSection(options, "options.", "graphics", DatGraphicsOptions.Default, problems,
                               correct: graphics => graphics.Sanitized()),
      },
      Window = ReadSection(root, "", "window", DatWindowPlacement.Default, problems),
      Camera = ReadSection(root, "", "camera", DatCameraPose.Default, problems),
      Machinima = ReadSection(root, "", "machinima", DatMachinimaSettings.Default, problems),
      Maps = ReadSection(root, "", "maps", DatMapsSettings.Default, problems),
    };
  }

  /// <summary>
  /// Checks the settings version; a missing one counts as the current version.
  /// </summary>
  /// <param name="root">Root element (an object).</param>
  /// <exception cref="ArgumentException">The version is not a whole number, or not the current one.</exception>
  private static void CheckSettingsVersion(JsonElement root)
  {
    if (FindMember(root, "settingsVersion") is not { } element) return;
    if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out int version))
      throw new ArgumentException("The settings version is not a whole number.");
    if (version != DatEditorSettings.CurrentVersion)
      throw new ArgumentException($"The file has settings version {version}; the supported version is {DatEditorSettings.CurrentVersion}.");
  }

  /// <summary>
  /// Finds a group of sections.
  /// </summary>
  /// <param name="root">Root element (an object).</param>
  /// <param name="name">Member name of the group.</param>
  /// <param name="problems">Receives a problem when the group is there but not an object.</param>
  /// <returns>The group (an object); null when it is missing or unusable, so its sections get their defaults.</returns>
  private static JsonElement? ReadGroup(JsonElement root, string name, List<string> problems)
  {
    if (FindMember(root, name) is not { } group) return null;
    if (group.ValueKind == JsonValueKind.Object) return group;
    problems.Add(Unreadable(name));
    return null;
  }

  /// <summary>
  /// Reads one section.
  /// </summary>
  /// <typeparam name="T">Section type (a record: compared by value to notice corrections).</typeparam>
  /// <param name="parent">Object holding the section; null when there is none.</param>
  /// <param name="parentPath">Path of the parent with a trailing dot, or empty for the root.</param>
  /// <param name="name">Member name of the section.</param>
  /// <param name="fallback">Default, used when the section is missing or unusable.</param>
  /// <param name="problems">Receives the problem found, if any.</param>
  /// <param name="findProblem">Tells why a read section cannot be used, or null when it can; null for no check.</param>
  /// <param name="correct">Brings the values of a section into their ranges; null when it has none.</param>
  /// <returns>Section.</returns>
  private static T ReadSection<T>(JsonElement? parent, string parentPath, string name, T fallback, List<string> problems,
                                  Func<T, string?>? findProblem = null, Func<T, T>? correct = null)
    where T : class, IEquatable<T>
  {
    if (parent is not { } parentElement || FindMember(parentElement, name) is not { } element) return fallback;

    string path = parentPath + name;
    T? section;
    try
    {
      section = element.Deserialize<T>(Options);
    }
    catch (JsonException exception)
    {
      // Path starts with "$", the section itself. Its line number is useless here: it counts from the section.
      problems.Add(Unreadable(path + exception.Path?.TrimStart('$')));
      return fallback;
    }

    if (section == null) // an explicit JSON null
    {
      problems.Add(Unreadable(path));
      return fallback;
    }

    if (findProblem?.Invoke(section) is { } problem)
    {
      problems.Add($"{path}: {problem}");
      return fallback;
    }

    if (correct == null) return section;
    T corrected = correct(section);
    if (!corrected.Equals(section)) problems.Add($"{path}: a value out of range was corrected");
    return corrected;
  }

  /// <summary>
  /// Finds a member like the serializer does: ignoring case, and the last one when it is repeated.
  /// </summary>
  /// <param name="parent">Object to search.</param>
  /// <param name="name">Member name.</param>
  /// <returns>Value of the member; null when there is none.</returns>
  private static JsonElement? FindMember(JsonElement parent, string name)
  {
    JsonElement? found = null;
    foreach (JsonProperty member in parent.EnumerateObject())
    {
      if (string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase)) found = member.Value;
    }
    return found;
  }

  /// <summary>
  /// Problem text for a value that is not what its place needs.
  /// </summary>
  /// <param name="path">Place in the file.</param>
  /// <returns>Problem text.</returns>
  private static string Unreadable(string path) => $"{path}: unreadable value";

  #endregion

  #region Checks

  /// <summary>
  /// Checks the parts of the settings that have invariants, before writing.
  /// </summary>
  /// <param name="settings">Settings to check.</param>
  /// <exception cref="ArgumentException">
  /// The level generation or UI section is null, or the properties, the configuration form or the start form are invalid.
  /// </exception>
  private static void Validate(DatEditorSettings settings)
  {
    DatLevelGenSettings levelGen = settings.LevelGen
      ?? throw new ArgumentException("Level generation settings must not be null.", nameof(settings));
    if (levelGen.Catalog == null) throw new ArgumentException("The saved theme catalog must not be null.", nameof(settings));
    if (levelGen.Properties == null) throw new ArgumentException("Saved properties must not be null.", nameof(settings));
    if (levelGen.Configuration == null) throw new ArgumentException("Saved configuration form must not be null.", nameof(settings));
    if (levelGen.Start == null) throw new ArgumentException("Saved start form must not be null.", nameof(settings));
    if (settings.Ui == null) throw new ArgumentException("UI settings must not be null.", nameof(settings));

    if (FindProblem(levelGen.Properties) is { } propertiesProblem)
      throw new ArgumentException($"Saved properties are invalid: {propertiesProblem}", nameof(settings));
    if (FindProblem(levelGen.Configuration) is { } configurationProblem)
      throw new ArgumentException($"Saved configuration form is invalid: {configurationProblem}", nameof(settings));
    if (FindProblem(levelGen.Start) is { } startProblem)
      throw new ArgumentException($"Saved start form is invalid: {startProblem}", nameof(settings));
  }

  /// <summary>
  /// Tells why properties cannot be used.
  /// </summary>
  /// <param name="properties">Properties to check.</param>
  /// <returns>Reason in one line; null when they are fine.</returns>
  private static string? FindProblem(PropMain properties)
  {
    if (properties.ConfigVersion != CnfLevelGeneration.CurrentConfigVersion)
      return $"made for config version {properties.ConfigVersion}, supported is {CnfLevelGeneration.CurrentConfigVersion}";

    try
    {
      properties.Validate();
      return null;
    }
    catch (ArgumentException exception)
    {
      // Without what .NET appends to the message (parameter name, and the actual value on a second line).
      return exception.Message.Split(" (Parameter ")[0];
    }
  }

  /// <summary>
  /// Tells why a saved configuration form cannot be used.
  /// </summary>
  /// <param name="configuration">Form state to check.</param>
  /// <returns>Reason; null when it is fine.</returns>
  private static string? FindProblem(DatConfigFormSettings configuration) =>
    configuration.GraphBuilder is { } builder && !Enum.IsDefined(builder) ? $"unknown graph builder {builder}" : null;

  /// <summary>
  /// Tells why a saved start form cannot be used. Whether its texts mean something doesn't matter: they are kept as typed.
  /// </summary>
  /// <param name="start">Form state to check.</param>
  /// <returns>Reason; null when it is fine.</returns>
  private static string? FindProblem(DatStartFormSettings start)
  {
    if (!Enum.IsDefined(start.Graph)) return $"unknown graph choice {start.Graph}";
    // A null in the file gets past the type.
    string?[] texts = [start.Builder, start.Size, start.Theme, start.Subtheme, start.Zone, start.Tags];
    return texts.Contains(null) ? "a text is missing" : null;
  }

  #endregion
}
