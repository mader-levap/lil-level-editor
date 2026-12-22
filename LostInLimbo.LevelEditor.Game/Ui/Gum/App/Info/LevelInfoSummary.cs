using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Info;

/// <summary>
/// One label/value row of the level information card.
/// </summary>
/// <param name="Label">Row label, for example <c>"Status:"</c>.</param>
/// <param name="Value">Row value.</param>
/// <param name="Severity">
/// Severity that colors the value (for example a validation warning or error); null means the
/// normal text color.
/// </param>
public sealed record LevelInfoRow(string Label, string Value, EnStatusSeverity? Severity = null);

/// <summary>
/// The facts about a generated world that the information card shows. Extracted from the
/// library's world by the panel, so the formatting stays testable without building a world.
/// </summary>
/// <param name="Phase">Generation phase the world is in.</param>
/// <param name="NumericSeed">Numeric seed the library actually used (reproduces the run); null when unknown (a map file without a configuration).</param>
/// <param name="Elapsed">Processing time the library reported for the run; null when unknown (imported map).</param>
/// <param name="Steps">Map generation steps.</param>
/// <param name="ImportedFrom">Name of the file the world was imported from; null for a generated world.</param>
public sealed record LevelWorldFacts(EnPhase Phase, long? NumericSeed, TimeSpan? Elapsed, long Steps, string? ImportedFrom = null)
{
  /// <summary>
  /// Collects the facts about the current world.
  /// </summary>
  /// <param name="world">World.</param>
  /// <param name="status">Status of generation.</param>
  /// <param name="runInputs">Run inputs, or null if unknown (the status then has no seed).</param>
  /// <param name="imported">Map file the world was imported from; null for a generated world.</param>
  /// <returns>Facts.</returns>
  public static LevelWorldFacts Of(LilWorld world, GenerationStatus status, LevelGenRunInputs? runInputs, ImportedMap? imported) =>
    new(world.Phase,
        runInputs == null ? null : status.Seed,
        imported == null ? status.Elapsed : null,
        world.Stats.Steps,
        imported == null ? null : Path.GetFileName(imported.FilePath));
}

/// <summary>
/// Builds the rows of the level information card's three columns: generation status, the
/// properties the run was started with, and selected fields of the configuration it used.
/// </summary>
public static class LevelInfoSummary
{
  /// <summary>Title of the status column.</summary>
  public const string StatusTitle = "Level information";

  /// <summary>Title of the properties column.</summary>
  public const string PropertiesTitle = "Properties";

  /// <summary>Title of the graph configuration column.</summary>
  public const string ConfigurationTitle = "Graph config";

  /// <summary>Value shown when nothing was generated yet.</summary>
  public const string NoLevelYet = "No level generated yet.";

  /// <summary>Value shown while a run is in progress.</summary>
  public const string InProgress = "Generation in progress.";

  /// <summary>Value shown when a run ended without a world (cancelled or failed).</summary>
  public const string NoLevelAvailable = "No level available.";

  /// <summary>Text shown centered in a column that has no rows (no run inputs known), and as an unknown value.</summary>
  public const string NotAvailable = "Not available.";

  /// <summary>Text for a true flag.</summary>
  public const string Yes = "Yes";

  /// <summary>Text for a false flag.</summary>
  public const string No = "No";

  /// <summary>Most validation issues shown as rows; the rest are summarized in one overflow row.</summary>
  public const int MaxIssueRows = 5;

  /// <summary>Label of the overflow row that counts issues not shown.</summary>
  public const string IssuesOverflowLabel = "Issues:";

  /// <summary>
  /// Builds the status column rows for the current generation state.
  /// </summary>
  /// <param name="result">Current generation result.</param>
  /// <param name="issues">
  /// Validation issues of the run in reporting order; each becomes an <c>Error:</c> or
  /// <c>Warning:</c> row after the status (at most <see cref="MaxIssueRows"/>, then an overflow row).
  /// </param>
  /// <param name="world">Facts about the available world, or null if no world is available.</param>
  /// <returns>Rows in display order.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="issues"/> is null.</exception>
  public static IReadOnlyList<LevelInfoRow> Build(EnGenResult result, IReadOnlyList<LilIssue> issues, LevelWorldFacts? world)
  {
    ArgumentNullException.ThrowIfNull(issues);

    var rows = new List<LevelInfoRow>
    {
      new("Status:", result.ToString()),
    };

    AddIssueRows(rows, issues);

    if (world == null)
    {
      rows.Add(new("Level:", NoWorldText(result)));
      return rows;
    }

    if (world.ImportedFrom != null) rows.Add(new("Imported from:", world.ImportedFrom));
    rows.Add(new("Phase:", world.Phase.ToString()));
    rows.Add(new("Numeric seed:", world.NumericSeed?.ToString(CultureInfo.InvariantCulture) ?? NotAvailable));
    rows.Add(new("Elapsed time:", world.Elapsed is { } elapsed ? LevelGenTimeFormat.Milliseconds(elapsed) : NotAvailable));
    rows.Add(new("Map steps:", world.Steps.ToString(CultureInfo.InvariantCulture)));
    return rows;
  }

  /// <summary>
  /// Builds the properties column rows: every field of the properties, in declaration order.
  /// </summary>
  /// <param name="props">Properties the run was started with, or null if unknown.</param>
  /// <returns>Rows in display order; empty when <paramref name="props"/> is null.</returns>
  public static IReadOnlyList<LevelInfoRow> Properties(PropMain? props)
  {
    if (props == null) return [];

    return
    [
      new("Config version:", props.ConfigVersion.ToString(CultureInfo.InvariantCulture)),
      new("Text seed:", LevelGenSeedFormat.TextSeed(props.TextSeed)),
      new("Difficulty:", props.Difficulty.ToString(CultureInfo.InvariantCulture)),
      new("Many themes:", props.ManyThemes ? Yes : No),
    ];
  }

  /// <summary>
  /// Builds the configuration column rows: selected fields of the configuration the run used
  /// (overrides included).
  /// </summary>
  /// <param name="config">Configuration the run used, or null if unknown.</param>
  /// <returns>Rows in display order; empty when <paramref name="config"/> is null.</returns>
  public static IReadOnlyList<LevelInfoRow> Configuration(CnfLevelGeneration? config)
  {
    if (config == null) return [];

    return
    [
      new("Size:", config.Graph.Size.ToString(CultureInfo.InvariantCulture)),
      new("Connectivity:", config.Graph.Connectivity.ToString(CultureInfo.InvariantCulture)),
      new("Complexity:", config.Graph.Complexity.ToString(CultureInfo.InvariantCulture)),
      new("Goals:", config.Graph.ProcOpts.NodeObjectives.GoalAmount.ToString(CultureInfo.InvariantCulture)),
      new("Opt goals:", config.Graph.ProcOpts.NodeObjectives.OptGoalAmount.ToString(CultureInfo.InvariantCulture)),
      new("Builder:", config.Graph.GraphBuilder.Builder.ToString()),
    ];
  }

  /// <summary>
  /// Adds one row per issue (capped at <see cref="MaxIssueRows"/>) and an overflow row for the rest.
  /// </summary>
  /// <param name="rows">Rows to add to.</param>
  /// <param name="issues">Issues in reporting order.</param>
  private static void AddIssueRows(List<LevelInfoRow> rows, IReadOnlyList<LilIssue> issues)
  {
    int shown = Math.Min(issues.Count, MaxIssueRows);
    for (int index = 0; index < shown; index++)
    {
      LilIssue issue = issues[index];
      rows.Add(issue.IsError
        ? new("Error:", $"{issue.Code}: {issue.Message}", EnStatusSeverity.Error)
        : new("Warning:", $"{issue.Code}: {issue.Message}", EnStatusSeverity.Warning));
    }

    int hidden = issues.Count - shown;
    if (hidden > 0)
    {
      rows.Add(new(IssuesOverflowLabel, MoreIssuesText(hidden)));
    }
  }

  /// <summary>
  /// Text of the overflow row.
  /// </summary>
  /// <param name="hidden">Number of issues not shown.</param>
  /// <returns>For example <c>"+3 more"</c>.</returns>
  public static string MoreIssuesText(int hidden) => $"+{hidden.ToString(CultureInfo.InvariantCulture)} more";

  /// <summary>
  /// Explains why no world is shown.
  /// </summary>
  /// <param name="result">Current generation result.</param>
  /// <returns>Explanation text.</returns>
  private static string NoWorldText(EnGenResult result) => result switch
  {
    EnGenResult.None => NoLevelYet,
    EnGenResult.Running => InProgress,
    _ => NoLevelAvailable,
  };
}
