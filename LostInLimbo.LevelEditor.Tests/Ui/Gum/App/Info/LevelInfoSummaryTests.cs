using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.LevelGen;
using System.Collections.Generic;
using System.Reflection;
using LostInLimbo.LevelEditor.Ui.Gum.App.Info;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Info;

/// <summary>
/// Headless tests for <see cref="LevelInfoSummary"/> (rows of the level information card).
/// </summary>
public sealed class LevelInfoSummaryTests
{
  #region Status column

  /// <summary>
  /// Verifies the explanation shown when no world is available, per generation result.
  /// </summary>
  [Theory]
  [InlineData(EnGenResult.None, LevelInfoSummary.NoLevelYet)]
  [InlineData(EnGenResult.Running, LevelInfoSummary.InProgress)]
  [InlineData(EnGenResult.Cancelled, LevelInfoSummary.NoLevelAvailable)]
  [InlineData(EnGenResult.Error, LevelInfoSummary.NoLevelAvailable)]
  public void Build_WithoutWorld_ShowsStatusAndExplanation(EnGenResult result, string explanation)
  {
    // Act: Build rows without a world.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Build(result, [], null);

    // Assert: Status row followed by the explanation.
    Assert.Equal(
      [new LevelInfoRow("Status:", result.ToString()), new LevelInfoRow("Level:", explanation)],
      rows);
  }

  /// <summary>
  /// Verifies the world facts rows for a finished run (the text seed is in the properties column).
  /// </summary>
  [Fact]
  public void Build_WithWorld_ShowsFacts()
  {
    // Arrange: Facts of a completed world.
    var facts = new LevelWorldFacts(EnPhase.Completed, -8341167147440548823L, TimeSpan.FromMilliseconds(1520.6), 1234L);

    // Act: Build rows.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Build(EnGenResult.Finished, [], facts);

    // Assert: Status, phase, numeric seed, elapsed time (whole ms) and steps in display order.
    Assert.Equal(
      [
        new LevelInfoRow("Status:", "Finished"),
        new LevelInfoRow("Phase:", "Completed"),
        new LevelInfoRow("Numeric seed:", "-8341167147440548823"),
        new LevelInfoRow("Elapsed time:", "1521 ms"),
        new LevelInfoRow("Map steps:", "1234"),
      ],
      rows);
  }

  /// <summary>
  /// Verifies validation issues become Error/Warning rows, colored by severity, right after the status, in reporting order.
  /// </summary>
  [Fact]
  public void Build_WithIssues_AddsIssueRowsAfterStatus()
  {
    // Arrange: Facts of a world that failed validation, with an error and a warning.
    var facts = new LevelWorldFacts(EnPhase.Map, 7L, TimeSpan.FromMilliseconds(5), 10L);
    LilIssue[] issues =
    [
      new(EnIssueSeverity.Error, EnIssueCode.ExitUnreachable, "Exit is unreachable."),
      new(EnIssueSeverity.Warning, EnIssueCode.DebugWarning, "Debug warning."),
    ];

    // Act: Build rows with the issues.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Build(EnGenResult.ValidationError, issues, facts);

    // Assert: Issue rows follow the status row; world rows follow them.
    Assert.Equal(new LevelInfoRow("Status:", "ValidationError"), rows[0]);
    Assert.Equal(new LevelInfoRow("Error:", "ExitUnreachable: Exit is unreachable.", EnStatusSeverity.Error), rows[1]);
    Assert.Equal(new LevelInfoRow("Warning:", "DebugWarning: Debug warning.", EnStatusSeverity.Warning), rows[2]);
    Assert.Equal(new LevelInfoRow("Phase:", "Map"), rows[3]);
    Assert.Equal(7, rows.Count);
  }

  /// <summary>
  /// Verifies that more issues than fit are capped and summarized in one overflow row.
  /// </summary>
  [Fact]
  public void Build_WithTooManyIssues_CapsRowsAndAddsOverflowRow()
  {
    // Arrange: Three issues more than the cap.
    const int extra = 3;
    LilIssue[] issues = Enumerable.Range(0, LevelInfoSummary.MaxIssueRows + extra)
      .Select(index => new LilIssue(EnIssueSeverity.Error, EnIssueCode.NodeIdEmpty, $"Issue {index}."))
      .ToArray();

    // Act: Build rows without a world.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Build(EnGenResult.ValidationError, issues, null);

    // Assert: Status, capped issue rows, overflow row, explanation.
    Assert.Equal(LevelInfoSummary.MaxIssueRows, rows.Count(row => row.Label == "Error:"));
    Assert.Equal(new LevelInfoRow("Error:", "NodeIdEmpty: Issue 0.", EnStatusSeverity.Error), rows[1]);
    Assert.Equal(
      new LevelInfoRow(LevelInfoSummary.IssuesOverflowLabel, LevelInfoSummary.MoreIssuesText(extra)),
      rows[LevelInfoSummary.MaxIssueRows + 1]);
    Assert.Equal("+3 more", LevelInfoSummary.MoreIssuesText(extra));
    Assert.Equal(LevelInfoSummary.MaxIssueRows + 3, rows.Count);
  }

  /// <summary>
  /// Verifies that no issues add no issue rows.
  /// </summary>
  [Fact]
  public void Build_WithoutIssues_OmitsIssueRows()
  {
    // Act: Build rows without issues.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Build(EnGenResult.Cancelled, [], null);

    // Assert: Only status and explanation.
    Assert.Equal(
      [new LevelInfoRow("Status:", "Cancelled"), new LevelInfoRow("Level:", LevelInfoSummary.NoLevelAvailable)],
      rows);
  }

  /// <summary>
  /// Verifies a null issue list is rejected.
  /// </summary>
  [Fact]
  public void Build_WithNullIssues_Throws()
  {
    // Act + Assert: Null issues throw (null! deliberately breaks the non-null contract under test).
    Assert.Throws<ArgumentNullException>(() => LevelInfoSummary.Build(EnGenResult.Finished, null!, null));
  }

  #endregion

  #region Properties column

  /// <summary>
  /// Verifies every property field is shown, in declaration order.
  /// </summary>
  [Fact]
  public void Properties_ShowsAllFieldsInOrder()
  {
    // Arrange: Non-default properties.
    var props = PropMain.Default with { TextSeed = "mordor", Difficulty = 100, ManyThemes = true };

    // Act: Build rows.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Properties(props);

    // Assert: Config version, text seed, difficulty and themes flag in display order.
    Assert.Equal(
      [
        new LevelInfoRow("Config version:", props.ConfigVersion.ToString()),
        new LevelInfoRow("Text seed:", "\"mordor\""),
        new LevelInfoRow("Difficulty:", "100"),
        new LevelInfoRow("Many themes:", LevelInfoSummary.Yes),
      ],
      rows);
  }

  /// <summary>
  /// Verifies the text seed row: quoted, and marked as time-based when empty or blank.
  /// </summary>
  /// <param name="textSeed">Text seed in the properties.</param>
  /// <param name="expected">Expected row value.</param>
  [Theory]
  [InlineData("007", "\"007\"")]
  [InlineData("", "\"\" (current time)")]
  [InlineData(" ", "\" \" (current time)")]
  [InlineData(null, "\"\" (current time)")]
  public void Properties_FormatsTextSeed(string? textSeed, string expected)
  {
    // Act: Build rows for the given text seed.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Properties(PropMain.Default with { TextSeed = textSeed });

    // Assert: Text seed row formatted.
    Assert.Contains(new LevelInfoRow("Text seed:", expected), rows);
  }

  /// <summary>
  /// Verifies a false themes flag shows as "No".
  /// </summary>
  [Fact]
  public void Properties_ManyThemesOff_ShowsNo()
  {
    // Act: Build rows for default properties (themes flag off).
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Properties(PropMain.Default with { ManyThemes = false });

    // Assert: Flag shown as No.
    Assert.Contains(new LevelInfoRow("Many themes:", LevelInfoSummary.No), rows);
  }

  /// <summary>
  /// Verifies there is one row per public property field, so a field added to the library fails
  /// this test until the column shows it.
  /// </summary>
  [Fact]
  public void Properties_CoversEveryPropMainField()
  {
    // Arrange: Public instance properties of the properties record (static Default excluded).
    int fieldCount = typeof(PropMain).GetProperties(BindingFlags.Public | BindingFlags.Instance).Length;

    // Act: Build rows.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Properties(PropMain.Default);

    // Assert: One row per field.
    Assert.Equal(fieldCount, rows.Count);
  }

  /// <summary>
  /// Verifies unknown properties give no rows (the column shows "not available" instead).
  /// </summary>
  [Fact]
  public void Properties_Null_IsEmpty()
  {
    // Act: Build rows without properties.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Properties(null);

    // Assert: No rows.
    Assert.Empty(rows);
  }

  #endregion

  #region Configuration column

  /// <summary>
  /// Verifies the configuration column shows the graph size, connectivity and complexity, the
  /// goal amounts, then the graph builder used.
  /// </summary>
  [Fact]
  public void Configuration_ShowsGraphFieldsAndBuilder()
  {
    // Arrange: Configuration with distinct graph and goal values, using the Linear builder.
    var config = CnfLevelGeneration.Default with
    {
      Graph = CnfGraph.Default with
      {
        Size = 12,
        Connectivity = 3,
        Complexity = 5,
        GraphBuilder = new CnfGraphBuilder { Builder = EnGraphBuilder.Linear, CnfLinear = CnfGraphBuilderLinear.Default },
        ProcOpts = CnfProcOpt.Default with
        {
          NodeObjectives = CnfProcNodeObjectivesOpt.Default with { GoalAmount = 2, OptGoalAmount = 4 },
        },
      },
    };

    // Act: Build rows.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Configuration(config);

    // Assert: Graph field rows in order, the goal amounts, then the builder row.
    Assert.Equal(
      [
        new LevelInfoRow("Size:", "12"),
        new LevelInfoRow("Connectivity:", "3"),
        new LevelInfoRow("Complexity:", "5"),
        new LevelInfoRow("Goals:", "2"),
        new LevelInfoRow("Opt goals:", "4"),
        new LevelInfoRow("Builder:", "Linear"),
      ],
      rows);
  }

  /// <summary>
  /// Verifies an unknown configuration gives no rows (the column shows "not available" instead).
  /// </summary>
  [Fact]
  public void Configuration_Null_IsEmpty()
  {
    // Act: Build rows without configuration.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Configuration(null);

    // Assert: No rows.
    Assert.Empty(rows);
  }

  #endregion

  /// <summary>
  /// Verifies the facts of an imported world: the source file before the phase, seed and time not available.
  /// </summary>
  [Fact]
  public void Build_ImportedWorld_ShowsSourceAndNotAvailable()
  {
    // Arrange: Facts of an imported world.
    var facts = new LevelWorldFacts(EnPhase.Completed, null, null, 12L, "level.lilmap");

    // Act: Build rows.
    IReadOnlyList<LevelInfoRow> rows = LevelInfoSummary.Build(EnGenResult.Finished, [], facts);

    // Assert: Source row, then the usual rows with missing values marked.
    Assert.Equal(
      [
        new LevelInfoRow("Status:", "Finished"),
        new LevelInfoRow("Imported from:", "level.lilmap"),
        new LevelInfoRow("Phase:", "Completed"),
        new LevelInfoRow("Numeric seed:", LevelInfoSummary.NotAvailable),
        new LevelInfoRow("Elapsed time:", LevelInfoSummary.NotAvailable),
        new LevelInfoRow("Map steps:", "12"),
      ],
      rows);
  }

  /// <summary>
  /// Facts of a world: a generated one has seed and time; an imported one its file name, and a seed only when the file
  /// holds the configuration.
  /// </summary>
  [Fact]
  public void WorldFacts_GeneratedAndImported()
  {
    // Arrange
    var world = new LilWorld { Phase = EnPhase.Map, Stats = { Steps = 4 } };
    GenerationStatus status = GenerationStatus.Default with { Seed = 77, Elapsed = TimeSpan.FromMilliseconds(5) };
    var inputs = new LevelGenRunInputs(null, CnfLevelGeneration.Default);
    var map = new ImportedMap(@"C:\maps\a.lilmap", world, [], null);

    // Act
    LevelWorldFacts generated = LevelWorldFacts.Of(world, status, inputs, null);
    LevelWorldFacts imported = LevelWorldFacts.Of(world, status, inputs, map);
    LevelWorldFacts foreign = LevelWorldFacts.Of(world, status with { Seed = 0 }, null, map);

    // Assert: Only the generated world has a time; the foreign one has no seed either.
    Assert.Equal(new LevelWorldFacts(EnPhase.Map, 77, TimeSpan.FromMilliseconds(5), 4), generated);
    Assert.Equal(new LevelWorldFacts(EnPhase.Map, 77, null, 4, "a.lilmap"), imported);
    Assert.Equal(new LevelWorldFacts(EnPhase.Map, null, null, 4, "a.lilmap"), foreign);
  }
}
