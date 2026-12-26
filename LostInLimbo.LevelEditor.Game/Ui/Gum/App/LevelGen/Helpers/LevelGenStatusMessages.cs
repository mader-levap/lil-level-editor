using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Status log texts for level generation actions and outcomes. Inputs are plain values so the
/// texts are testable without a generated world.
/// </summary>
public static class LevelGenStatusMessages
{
  /// <summary>
  /// Message before a command that a tool gave (world inspection), so the user knows who gave it.
  /// </summary>
  /// <param name="command">Command.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForToolCommand(EnLevelGenCommand command)
  {
    string name = command switch
    {
      EnLevelGenCommand.LoopOn => "loop on",
      EnLevelGenCommand.LoopOff => "loop off",
      _ => command.ToString().ToLowerInvariant(),
    };
    return new StatusEntry($"Requested by a tool: {name}.", EnStatusSeverity.Tool);
  }

  /// <summary>Message before a map import that a tool asked for.</summary>
  public static StatusEntry ToolImport { get; } = new("Requested by a tool: import.", EnStatusSeverity.Tool);

  /// <summary>Message before the message about a map export that a tool asked for.</summary>
  public static StatusEntry ToolExport { get; } = new("Requested by a tool: export.", EnStatusSeverity.Tool);

  /// <summary>Message about form values that a tool changes without starting a run.</summary>
  public static StatusEntry ToolForms { get; } = new("Requested by a tool: change of the forms.", EnStatusSeverity.Tool);

  /// <summary>Message that replaces the lines of a log that a tool cleared.</summary>
  public static StatusEntry ToolLogCleared { get; } = new("Requested by a tool: clear the log.", EnStatusSeverity.Tool);

  /// <summary>
  /// Message about options that a tool changes. Nothing else in the log tells about options.
  /// </summary>
  /// <param name="changes">Options and their new values.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForToolOptions(string changes) => new($"Requested by a tool: options ({changes}).", EnStatusSeverity.Tool);

  /// <summary>
  /// Message about a file that a tool deleted. The file is gone for good, so the user must learn of it.
  /// </summary>
  /// <param name="filePath">Path of the file.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForToolDeletion(string filePath) => new($"Requested by a tool: deleted \"{filePath}\".", EnStatusSeverity.Tool);

  /// <summary>
  /// Message after Start was clicked.
  /// </summary>
  /// <param name="wasPaused">Whether the run was paused before (so Start meant resume).</param>
  /// <param name="succeeded">Whether the service accepted the request.</param>
  /// <param name="seedText">
  /// Text seed of a fresh start, shown in quotes; empty, blank or null means a time-based seed. Not
  /// shown on resume (a resumed run keeps the seed it was started with).
  /// </param>
  /// <param name="error">Why the request failed, shown on failure only; null or empty when unknown.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForStart(bool wasPaused, bool succeeded, string? seedText, string? error = null) => (wasPaused, succeeded) switch
  {
    (true, true) => new("Resumed generation.", EnStatusSeverity.Info),
    (false, true) => new($"Started generation with {SeedLabel(seedText)}.", EnStatusSeverity.Info),
    (true, false) => new($"Failed to resume generation{Reason(error)}.", EnStatusSeverity.Error),
    (false, false) => new($"Failed to start generation{Reason(error)}.", EnStatusSeverity.Error),
  };

  /// <summary>
  /// Message after Step was clicked.
  /// </summary>
  /// <param name="succeeded">Whether the service accepted the request.</param>
  /// <param name="error">Why the request failed, shown on failure only; null or empty when unknown.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForStep(bool succeeded, string? error = null) => succeeded
    ? new("Made one generation step.", EnStatusSeverity.Info)
    : new($"Failed to make one generation step{Reason(error)}.", EnStatusSeverity.Error);

  /// <summary>
  /// Reason of a failure as the end of a sentence, without its period.
  /// </summary>
  /// <param name="error">Reason; null or empty when unknown.</param>
  /// <returns>Separator and reason; empty when unknown.</returns>
  private static string Reason(string? error) => string.IsNullOrEmpty(error) ? string.Empty : $" - {error.TrimEnd('.')}";

  #region Catalog

  /// <summary>Most problems of the theme catalog that are listed; the others are only counted.</summary>
  public const int MaxListedCatalogProblems = 10;

  /// <summary>
  /// Messages when a theme catalog is picked that can't be used: what that means, then the problems.
  /// </summary>
  /// <param name="catalog">Name of the catalog.</param>
  /// <param name="problems">Problems, one sentence each.</param>
  /// <returns>Status entries; none without problems.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="problems"/> is null.</exception>
  public static IReadOnlyList<StatusEntry> ForCatalogProblems(string catalog, IReadOnlyList<string> problems)
  {
    ArgumentNullException.ThrowIfNull(problems);
    if (problems.Count == 0) return [];

    var texts = new List<string>
    {
      $"The theme catalog {Quote(catalog)} can't be used, so no level can be generated from it and none is shown. Correct its files and restart the editor.",
    };
    texts.AddRange(problems.Take(MaxListedCatalogProblems).Select(problem => $"Theme catalog: {problem}"));
    int unlisted = problems.Count - MaxListedCatalogProblems;
    if (unlisted > 0) texts.Add($"Theme catalog: and {Count(unlisted)}.");
    return texts.Select(text => new StatusEntry(text, EnStatusSeverity.Error)).ToArray();
  }

  /// <summary>
  /// Why no run can be started without the theme catalog.
  /// </summary>
  /// <param name="problems">Problems of the catalog, one sentence each.</param>
  /// <returns>Sentence with the first problem and the number of others; null without problems.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="problems"/> is null.</exception>
  public static string? CatalogReason(IReadOnlyList<string> problems)
  {
    ArgumentNullException.ThrowIfNull(problems);
    if (problems.Count == 0) return null;
    string others = problems.Count == 1 ? string.Empty : $" (and {Count(problems.Count - 1)})";
    return $"The theme catalog can't be used: {problems[0].TrimEnd('.')}{others}.";
  }

  /// <summary>
  /// Formats the number of problems that are not listed.
  /// </summary>
  /// <param name="problems">Number of them.</param>
  /// <returns>For example <c>1 more problem</c>.</returns>
  private static string Count(int problems) => $"{problems.ToString(CultureInfo.InvariantCulture)} more problem{(problems == 1 ? string.Empty : "s")}";

  #endregion

  /// <summary>Message when Pause was refused.</summary>
  public static StatusEntry PauseFailed { get; } = new("Failed to pause generation.", EnStatusSeverity.Error);

  /// <summary>Message after Stop discarded a paused run.</summary>
  public static StatusEntry Cleared { get; } = new("Discarded paused generation.", EnStatusSeverity.Info);

  /// <summary>Message when Stop was refused.</summary>
  public static StatusEntry StopFailed { get; } = new("Failed to stop generation.", EnStatusSeverity.Error);

  /// <summary>Message after Clear discarded the generated map.</summary>
  public static StatusEntry MapCleared { get; } = new("Cleared generated map.", EnStatusSeverity.Info);

  /// <summary>Message when Clear was refused.</summary>
  public static StatusEntry ClearFailed { get; } = new("Failed to clear generated map.", EnStatusSeverity.Error);

  /// <summary>
  /// Message when a run reached a non-running state.
  /// </summary>
  /// <param name="result">Reached state.</param>
  /// <param name="seedText">Text seed the run was started with; empty, blank or null means a time-based seed.</param>
  /// <param name="nodes">Graph node count (0 if no world).</param>
  /// <param name="edges">Graph edge count (0 if no world).</param>
  /// <param name="steps">Map generation steps (0 if no world).</param>
  /// <param name="map">Map counts (<see cref="LevelMapCounts.Empty"/> if no world).</param>
  /// <param name="error">Error description for <see cref="EnGenResult.Error"/>; may be null.</param>
  /// <param name="elapsed">Generation time the library reported for the run.</param>
  /// <param name="errorCount">Number of validation errors; shown for finished and validation-error runs.</param>
  /// <param name="warningCount">
  /// Number of validation warnings; shown for finished and validation-error runs. A finished run
  /// with warnings is reported as a warning instead of a success.
  /// </param>
  /// <param name="numericSeed">
  /// Shown instead of the text seed when that is unknown (a continued map whose file holds no properties); null when
  /// the text seed is known.
  /// </param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForOutcome(
    EnGenResult result, string? seedText, int nodes, int edges, long steps, LevelMapCounts map, string? error, TimeSpan elapsed,
    int errorCount, int warningCount, long? numericSeed = null)
  {
    string counts = Counts(nodes, edges, steps, map);
    string prefix = numericSeed is { } seed
      ? $"LevelGen: numeric seed {seed.ToString(CultureInfo.InvariantCulture)}"
      : $"LevelGen: {SeedLabel(seedText)}";
    string time = Time(elapsed);
    string issues = Issues(errorCount, warningCount);
    return result switch
    {
      EnGenResult.Finished => new($"{prefix} Finished {time}. {counts}{issues}", FinishedSeverity(warningCount)),
      EnGenResult.ValidationError => new($"{prefix} ValidationError {time}. {counts}{issues}", EnStatusSeverity.Error),
      EnGenResult.Error => new($"{prefix} Error {time} - {error}", EnStatusSeverity.Error),
      _ => new($"{prefix} {result} {time}.", EnStatusSeverity.Debug),
    };
  }

  #region Loop

  /// <summary>
  /// Message when a generation loop started.
  /// </summary>
  /// <param name="seed">Seed of the first iteration.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForLoopStart(string seed) =>
    new($"Loop: started with seed {Quote(seed)}.", EnStatusSeverity.Info);

  /// <summary>
  /// Message when a loop iteration finished.
  /// </summary>
  /// <param name="seed">Seed of the finished iteration.</param>
  /// <param name="nodes">Graph node count (0 if no world).</param>
  /// <param name="edges">Graph edge count (0 if no world).</param>
  /// <param name="steps">Map generation steps (0 if no world).</param>
  /// <param name="map">Map counts (<see cref="LevelMapCounts.Empty"/> if no world).</param>
  /// <param name="elapsed">Generation time the library reported for the iteration's run.</param>
  /// <param name="errorCount">Number of validation errors of the iteration's run.</param>
  /// <param name="warningCount">Number of validation warnings of the iteration's run; any make the entry a warning.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForLoopIteration(
    string seed, int nodes, int edges, long steps, LevelMapCounts map, TimeSpan elapsed, int errorCount, int warningCount) =>
    new(
      $"Loop: seed {Quote(seed)} Finished {Time(elapsed)}. {Counts(nodes, edges, steps, map)}{Issues(errorCount, warningCount)}",
      FinishedSeverity(warningCount));

  /// <summary>
  /// Message when a loop iteration ended with anything other than success; the loop stops.
  /// </summary>
  /// <param name="seed">Seed of the failed iteration.</param>
  /// <param name="result">Reached state.</param>
  /// <param name="error">Error description; may be null.</param>
  /// <param name="elapsed">Generation time the library reported for the iteration's run.</param>
  /// <param name="errorCount">Number of validation errors of the iteration's run.</param>
  /// <param name="warningCount">Number of validation warnings of the iteration's run.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForLoopFailure(
    string seed, EnGenResult result, string? error, TimeSpan elapsed, int errorCount, int warningCount)
  {
    string detail = string.IsNullOrEmpty(error) ? string.Empty : $" - {error}";
    return new(
      $"Loop: seed {Quote(seed)} ended with {result} {Time(elapsed)}{detail}.{Issues(errorCount, warningCount)} Loop stopped.",
      EnStatusSeverity.Error);
  }

  /// <summary>
  /// Message when the service refused to start a loop iteration; the loop stops.
  /// </summary>
  /// <param name="seed">Seed of the iteration that could not start.</param>
  /// <param name="error">Why the service refused; null or empty when unknown.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForLoopStartFailed(string seed, string? error = null) =>
    new($"Loop: failed to start generation with seed {Quote(seed)}{Reason(error)}. Loop stopped.", EnStatusSeverity.Error);

  /// <summary>
  /// Message when a loop did not begin, because no run can be started.
  /// </summary>
  /// <param name="reason">Reason.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForLoopRefused(string reason) => new($"Loop: failed to start{Reason(reason)}.", EnStatusSeverity.Error);

  /// <summary>Message when the user stopped the loop.</summary>
  public static StatusEntry LoopStopped { get; } = new("Loop: stopped by user.", EnStatusSeverity.Info);

  #endregion

  #region Quick generate

  /// <summary>
  /// Message when quick generation (F5) started a run.
  /// </summary>
  /// <param name="seed">Seed of the run.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForQuickGenerateStart(string seed) =>
    new($"F5: started generation with seed {Quote(seed)}.", EnStatusSeverity.Info);

  /// <summary>
  /// Message when the service refused to start a quick generation (F5) run.
  /// </summary>
  /// <param name="seed">Seed of the run that could not start.</param>
  /// <param name="error">Why the service refused; null or empty when unknown.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForQuickGenerateStartFailed(string seed, string? error = null) =>
    new($"F5: failed to start generation with seed {Quote(seed)}{Reason(error)}.", EnStatusSeverity.Error);

  /// <summary>
  /// Message when quick generation (F5) did not even choose a seed, because no run can be started.
  /// </summary>
  /// <param name="reason">Reason.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForQuickGenerateRefused(string reason) =>
    new($"F5: failed to start generation{Reason(reason)}.", EnStatusSeverity.Error);

  #endregion

  #region Maps

  /// <summary>
  /// Message after a map file was imported. Tells how a paused map is continued, or why an incomplete one can't be.
  /// Warns when an incomplete map can't be continued or validators reported warnings; validation errors make it an
  /// error, as for a run.
  /// </summary>
  /// <param name="filePath">Path of the file.</param>
  /// <param name="result">Result the generation service reports for the map; paused when it can be continued.</param>
  /// <param name="phase">Generation phase the map was exported in.</param>
  /// <param name="nodes">Graph node count.</param>
  /// <param name="edges">Graph edge count.</param>
  /// <param name="steps">Map generation steps.</param>
  /// <param name="map">Map counts.</param>
  /// <param name="errorCount">Number of validation errors.</param>
  /// <param name="warningCount">Number of validation warnings.</param>
  /// <param name="continueProblem">Why the map can't be continued; null when validation errors are the only reason.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForImport(
    string filePath, EnGenResult result, EnPhase phase, int nodes, int edges, long steps, LevelMapCounts map, int errorCount,
    int warningCount, string? continueProblem)
  {
    bool paused = result == EnGenResult.Paused;
    bool stuck = !paused && phase != EnPhase.Completed;
    string state = paused ? $" It is paused in phase {phase}; Start or Step continues it."
      : stuck ? $" The map is incomplete (phase {phase}) and can't be continued: {continueProblem ?? "It has validation errors."}"
      : string.Empty;
    EnStatusSeverity severity = errorCount > 0 ? EnStatusSeverity.Error
      : stuck || warningCount > 0 ? EnStatusSeverity.Warning
      : paused ? EnStatusSeverity.Info
      : EnStatusSeverity.Success;
    return new(
      $"Imported map \"{filePath}\". {Counts(nodes, edges, steps, map)}{Issues(errorCount, warningCount)}{state}", severity);
  }

  /// <summary>Message when the filled forms do not describe an imported map exactly.</summary>
  public static StatusEntry ImportedFormDiffers { get; } =
    new("The forms can't reproduce the imported map: a new run with them will give a different map.", EnStatusSeverity.Warning);

  /// <summary>
  /// Message after the map was exported.
  /// </summary>
  /// <param name="filePath">Path of the written file.</param>
  /// <returns>Status entry.</returns>
  public static StatusEntry ForExport(string filePath) => new($"Exported map to \"{filePath}\".", EnStatusSeverity.Success);

  #endregion

  #region Helpers

  /// <summary>
  /// Formats world counts.
  /// </summary>
  /// <param name="nodes">Graph node count.</param>
  /// <param name="edges">Graph edge count.</param>
  /// <param name="steps">Map generation steps.</param>
  /// <param name="map">Map counts.</param>
  /// <returns>Counts text.</returns>
  private static string Counts(int nodes, int edges, long steps, LevelMapCounts map)
  {
    ArgumentNullException.ThrowIfNull(map);
    return $"Graph: nodes={nodes}, edges={edges}. "
           + $"Map: steps={steps}, faces={map.Faces}, openings={map.Openings}, pieces={map.Pieces}, entity pieces={map.EntityPieces}.";
  }

  /// <summary>
  /// Formats validation issue counts as a suffix; nothing when there are no issues.
  /// </summary>
  /// <param name="errorCount">Number of error issues.</param>
  /// <param name="warningCount">Number of warning issues.</param>
  /// <returns>For example <c>" Issues: errors=1, warnings=2."</c> (leading space), or empty.</returns>
  private static string Issues(int errorCount, int warningCount) =>
    errorCount == 0 && warningCount == 0 ? string.Empty : $" Issues: errors={errorCount}, warnings={warningCount}.";

  /// <summary>
  /// Severity of a finished run: success, or warning when validators reported warnings.
  /// </summary>
  /// <param name="warningCount">Number of validation warnings of the run.</param>
  /// <returns>Severity of the entry.</returns>
  private static EnStatusSeverity FinishedSeverity(int warningCount) =>
    warningCount > 0 ? EnStatusSeverity.Warning : EnStatusSeverity.Success;

  /// <summary>
  /// Formats a run's generation time for a message (see <see cref="LevelGenTimeFormat.Milliseconds"/>).
  /// </summary>
  /// <param name="elapsed">Generation time.</param>
  /// <returns>For example <c>(1234 ms)</c>.</returns>
  private static string Time(TimeSpan elapsed) => $"({LevelGenTimeFormat.Milliseconds(elapsed)})";

  /// <summary>
  /// Puts a loop seed in quotes (see <see cref="LevelGenSeedFormat.Quote"/>).
  /// </summary>
  /// <param name="seed">Seed.</param>
  /// <returns>Quoted seed.</returns>
  private static string Quote(string? seed) => LevelGenSeedFormat.Quote(seed);

  /// <summary>
  /// Formats the seed of a single (non-loop) run; an empty or blank seed is marked as time-based.
  /// </summary>
  /// <param name="seedText">Text seed; empty, blank or null means a time-based seed.</param>
  /// <returns>For example <c>seed "abc"</c> or <c>seed "" (current time)</c>.</returns>
  private static string SeedLabel(string? seedText) => $"seed {LevelGenSeedFormat.TextSeed(seedText)}";

  #endregion
}
