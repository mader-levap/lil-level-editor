using LostInLimbo.LevelGen.Data.Result.Stats;
using System;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.LevelGen.Helpers;

/// <summary>
/// Headless tests for <see cref="LevelGenStatusMessages"/> (level generation log texts).
/// </summary>
public sealed class LevelGenStatusMessagesTests
{
  /// <summary>Map counts used by finished-run messages.</summary>
  private static readonly LevelMapCounts Map = new(30, 2, 17, 5);

  /// <summary>
  /// Verifies start/resume messages for success and failure; a fresh start shows the seed in quotes.
  /// </summary>
  [Theory]
  [InlineData(false, true, "mordor", "Started generation with seed \"mordor\".", EnStatusSeverity.Info)]
  [InlineData(false, true, "007", "Started generation with seed \"007\".", EnStatusSeverity.Info)]
  [InlineData(false, true, "", "Started generation with seed \"\" (current time).", EnStatusSeverity.Info)]
  [InlineData(false, true, " ", "Started generation with seed \" \" (current time).", EnStatusSeverity.Info)]
  [InlineData(false, true, null, "Started generation with seed \"\" (current time).", EnStatusSeverity.Info)]
  [InlineData(true, true, "mordor", "Resumed generation.", EnStatusSeverity.Info)]
  [InlineData(false, false, "mordor", "Failed to start generation.", EnStatusSeverity.Error)]
  [InlineData(true, false, "mordor", "Failed to resume generation.", EnStatusSeverity.Error)]
  public void ForStart_ReturnsExpectedMessage(bool wasPaused, bool succeeded, string? seedText, string text, EnStatusSeverity severity)
  {
    // Act: Build the message.
    StatusEntry entry = LevelGenStatusMessages.ForStart(wasPaused, succeeded, seedText);

    // Assert: Text and severity.
    Assert.Equal(new StatusEntry(text, severity), entry);
  }

  /// <summary>
  /// A failed start, resume or step tells the reason when there is one, ending with a single period.
  /// </summary>
  /// <param name="error">Reason given.</param>
  /// <param name="suffix">Expected end of the text.</param>
  [Theory]
  [InlineData(null, ".")]
  [InlineData("", ".")]
  [InlineData("no thread", " - no thread.")]
  [InlineData("No thread.", " - No thread.")]
  public void ForStartAndForStep_Failed_TellReason(string? error, string suffix)
  {
    // Act: Build the failure messages.
    StatusEntry start = LevelGenStatusMessages.ForStart(false, false, "5", error);
    StatusEntry resume = LevelGenStatusMessages.ForStart(true, false, "5", error);
    StatusEntry step = LevelGenStatusMessages.ForStep(false, error);

    // Assert: The reason follows the usual text; still errors.
    Assert.Equal(new StatusEntry("Failed to start generation" + suffix, EnStatusSeverity.Error), start);
    Assert.Equal(new StatusEntry("Failed to resume generation" + suffix, EnStatusSeverity.Error), resume);
    Assert.Equal(new StatusEntry("Failed to make one generation step" + suffix, EnStatusSeverity.Error), step);
  }

  /// <summary>
  /// A reason given with a success is ignored.
  /// </summary>
  [Fact]
  public void ForStartAndForStep_Succeeded_IgnoreReason()
  {
    // Act + Assert: Same entries as without a reason.
    Assert.Equal(LevelGenStatusMessages.ForStart(false, true, "5"), LevelGenStatusMessages.ForStart(false, true, "5", "boom"));
    Assert.Equal(LevelGenStatusMessages.ForStart(true, true, "5"), LevelGenStatusMessages.ForStart(true, true, "5", "boom"));
    Assert.Equal(LevelGenStatusMessages.ForStep(true), LevelGenStatusMessages.ForStep(true, "boom"));
  }

  /// <summary>
  /// Verifies outcome messages: quoted seed (time-based when empty), generation time in whole
  /// milliseconds, and counts for finished and validation-error runs.
  /// </summary>
  [Fact]
  public void ForOutcome_ReturnsExpectedMessages()
  {
    // Arrange: Generation time that rounds up.
    TimeSpan elapsed = TimeSpan.FromMilliseconds(1520.6);

    // Act: Build messages for each kind of outcome.
    StatusEntry finished = LevelGenStatusMessages.ForOutcome(EnGenResult.Finished, "mordor", 5, 4, 12, Map, null, elapsed, 0, 0);
    StatusEntry invalid = LevelGenStatusMessages.ForOutcome(EnGenResult.ValidationError, "007", 1, 0, 3, Map, null, elapsed, 0, 0);
    StatusEntry error = LevelGenStatusMessages.ForOutcome(EnGenResult.Error, "mordor", 0, 0, 0, LevelMapCounts.Empty, "boom", elapsed, 0, 0);
    StatusEntry cancelled = LevelGenStatusMessages.ForOutcome(EnGenResult.Cancelled, "mordor", 0, 0, 0, LevelMapCounts.Empty, null, elapsed, 0, 0);
    StatusEntry timeSeeded = LevelGenStatusMessages.ForOutcome(EnGenResult.Finished, "", 5, 4, 12, Map, null, elapsed, 0, 0);
    StatusEntry nullSeed = LevelGenStatusMessages.ForOutcome(EnGenResult.Paused, null, 0, 0, 0, LevelMapCounts.Empty, null, elapsed, 0, 0);

    // Assert: Texts (with quoted seed and time) and severities.
    Assert.Equal(new StatusEntry("LevelGen: seed \"mordor\" Finished (1521 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5.", EnStatusSeverity.Success), finished);
    Assert.Equal(new StatusEntry("LevelGen: seed \"007\" ValidationError (1521 ms). Graph: nodes=1, edges=0. Map: steps=3, faces=30, openings=2, pieces=17, entity pieces=5.", EnStatusSeverity.Error), invalid);
    Assert.Equal(new StatusEntry("LevelGen: seed \"mordor\" Error (1521 ms) - boom", EnStatusSeverity.Error), error);
    Assert.Equal(new StatusEntry("LevelGen: seed \"mordor\" Cancelled (1521 ms).", EnStatusSeverity.Debug), cancelled);
    Assert.Equal(new StatusEntry("LevelGen: seed \"\" (current time) Finished (1521 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5.", EnStatusSeverity.Success), timeSeeded);
    Assert.Equal(new StatusEntry("LevelGen: seed \"\" (current time) Paused (1521 ms).", EnStatusSeverity.Debug), nullSeed);
  }

  /// <summary>
  /// Verifies loop messages: seeds are quoted, run-ending messages show the generation time,
  /// failures are errors.
  /// </summary>
  [Fact]
  public void LoopMessages_ReturnExpectedTexts()
  {
    // Arrange: Generation time.
    TimeSpan elapsed = TimeSpan.FromMilliseconds(42);

    // Act: Build each loop message.
    StatusEntry start = LevelGenStatusMessages.ForLoopStart("5");
    StatusEntry iteration = LevelGenStatusMessages.ForLoopIteration("5", 5, 4, 12, Map, elapsed, 0, 0);
    StatusEntry invalid = LevelGenStatusMessages.ForLoopFailure("6", EnGenResult.ValidationError, null, elapsed, 0, 0);
    StatusEntry error = LevelGenStatusMessages.ForLoopFailure("7", EnGenResult.Error, "boom", elapsed, 0, 0);
    StatusEntry startFailed = LevelGenStatusMessages.ForLoopStartFailed("8");
    StatusEntry startFailedWithReason = LevelGenStatusMessages.ForLoopStartFailed("8", "No chair.");

    // Assert: Texts and severities.
    Assert.Equal(new StatusEntry("Loop: started with seed \"5\".", EnStatusSeverity.Info), start);
    Assert.Equal(new StatusEntry("Loop: seed \"5\" Finished (42 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5.", EnStatusSeverity.Success), iteration);
    Assert.Equal(new StatusEntry("Loop: seed \"6\" ended with ValidationError (42 ms). Loop stopped.", EnStatusSeverity.Error), invalid);
    Assert.Equal(new StatusEntry("Loop: seed \"7\" ended with Error (42 ms) - boom. Loop stopped.", EnStatusSeverity.Error), error);
    Assert.Equal(new StatusEntry("Loop: failed to start generation with seed \"8\". Loop stopped.", EnStatusSeverity.Error), startFailed);
    Assert.Equal(new StatusEntry("Loop: failed to start generation with seed \"8\" - No chair. Loop stopped.", EnStatusSeverity.Error), startFailedWithReason);
    Assert.Equal(new StatusEntry("Loop: stopped by user.", EnStatusSeverity.Info), LevelGenStatusMessages.LoopStopped);
  }

  /// <summary>
  /// Verifies validation issue counts are appended to run-ending messages, and that a finished
  /// run with warnings is reported as a warning.
  /// </summary>
  [Fact]
  public void RunEndMessages_WithIssues_AppendIssueCounts()
  {
    // Arrange: Generation time.
    TimeSpan elapsed = TimeSpan.FromMilliseconds(42);

    // Act: Build run-ending messages with issue counts.
    StatusEntry finished = LevelGenStatusMessages.ForOutcome(EnGenResult.Finished, "mordor", 5, 4, 12, Map, null, elapsed, 0, 2);
    StatusEntry invalid = LevelGenStatusMessages.ForOutcome(EnGenResult.ValidationError, "007", 1, 0, 3, Map, null, elapsed, 3, 1);
    StatusEntry iteration = LevelGenStatusMessages.ForLoopIteration("5", 5, 4, 12, Map, elapsed, 0, 1);
    StatusEntry loopInvalid = LevelGenStatusMessages.ForLoopFailure("6", EnGenResult.ValidationError, null, elapsed, 2, 0);

    // Assert: Counts follow the usual text; finished runs with warnings become warnings.
    Assert.Equal(new StatusEntry("LevelGen: seed \"mordor\" Finished (42 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5. Issues: errors=0, warnings=2.", EnStatusSeverity.Warning), finished);
    Assert.Equal(new StatusEntry("LevelGen: seed \"007\" ValidationError (42 ms). Graph: nodes=1, edges=0. Map: steps=3, faces=30, openings=2, pieces=17, entity pieces=5. Issues: errors=3, warnings=1.", EnStatusSeverity.Error), invalid);
    Assert.Equal(new StatusEntry("Loop: seed \"5\" Finished (42 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5. Issues: errors=0, warnings=1.", EnStatusSeverity.Warning), iteration);
    Assert.Equal(new StatusEntry("Loop: seed \"6\" ended with ValidationError (42 ms). Issues: errors=2, warnings=0. Loop stopped.", EnStatusSeverity.Error), loopInvalid);
  }

  /// <summary>
  /// The problems of the theme catalog are listed one by one up to a limit; a refusal names the first.
  /// </summary>
  /// <param name="count">Number of problems.</param>
  /// <param name="lines">Expected number of lines.</param>
  /// <param name="lastLine">Expected last line; null for no lines.</param>
  /// <param name="reason">Expected reason of a refusal.</param>
  [Theory]
  [InlineData(0, 0, null, null)]
  [InlineData(1, 2, "Theme catalog: P1.", "The theme catalog can't be used: P1.")]
  [InlineData(2, 3, "Theme catalog: P2.", "The theme catalog can't be used: P1 (and 1 more problem).")]
  [InlineData(10, 11, "Theme catalog: P10.", "The theme catalog can't be used: P1 (and 9 more problems).")]
  [InlineData(11, 12, "Theme catalog: and 1 more problem.", "The theme catalog can't be used: P1 (and 10 more problems).")]
  public void CatalogMessages_ReturnExpectedTexts(int count, int lines, string? lastLine, string? reason)
  {
    // Arrange
    string[] problems = Enumerable.Range(1, count).Select(number => $"P{number}.").ToArray();

    // Act
    IReadOnlyList<StatusEntry> entries = LevelGenStatusMessages.ForCatalogProblems("Some catalog", problems);

    // Assert
    Assert.Equal(lines, entries.Count);
    Assert.All(entries, entry => Assert.Equal(EnStatusSeverity.Error, entry.Severity));
    if (count > 0) Assert.Contains("\"Some catalog\"", entries[0].Text);
    Assert.Equal(lastLine, entries.LastOrDefault()?.Text);
    Assert.Equal(reason, LevelGenStatusMessages.CatalogReason(problems));
  }

  /// <summary>
  /// Verifies quick generation (F5) messages: seeds are quoted, a refused start is an error.
  /// </summary>
  [Fact]
  public void QuickGenerateMessages_ReturnExpectedTexts()
  {
    // Act: Build each quick generation message.
    StatusEntry start = LevelGenStatusMessages.ForQuickGenerateStart("42");
    StatusEntry startFailed = LevelGenStatusMessages.ForQuickGenerateStartFailed("43");
    StatusEntry startFailedWithReason = LevelGenStatusMessages.ForQuickGenerateStartFailed("43", "No chair.");

    // Assert: Texts and severities.
    Assert.Equal(new StatusEntry("F5: started generation with seed \"42\".", EnStatusSeverity.Info), start);
    Assert.Equal(new StatusEntry("F5: failed to start generation with seed \"43\".", EnStatusSeverity.Error), startFailed);
    Assert.Equal(new StatusEntry("F5: failed to start generation with seed \"43\" - No chair.", EnStatusSeverity.Error), startFailedWithReason);
  }

  /// <summary>
  /// Import messages: a complete map gets only its counts; a paused one says how to continue it; an incomplete one that can't
  /// be continued says why.
  /// </summary>
  [Fact]
  public void ForImport_ReturnsExpectedMessages()
  {
    // Arrange
    const string path = @"C:\maps\a.lilmap";
    const string text = "Imported map \"C:\\maps\\a.lilmap\". Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5.";

    // Act
    StatusEntry complete = Import(EnGenResult.Finished, EnPhase.Completed, 0, 0, "The world is already complete.");
    StatusEntry paused = Import(EnGenResult.Paused, EnPhase.Map, 0, 0, null);
    StatusEntry warned = Import(EnGenResult.Paused, EnPhase.Finalization, 0, 1, null);
    StatusEntry foreign = Import(EnGenResult.Finished, EnPhase.Prepass, 0, 0, "The world has no configuration.");
    StatusEntry invalid = Import(EnGenResult.ValidationError, EnPhase.Finalization, 2, 0, null);

    // Assert: Texts and severities.
    Assert.Equal(new StatusEntry(text, EnStatusSeverity.Success), complete);
    Assert.Equal(new StatusEntry($"{text} It is paused in phase Map; Start or Step continues it.", EnStatusSeverity.Info), paused);
    Assert.Equal(new StatusEntry($"{text} Issues: errors=0, warnings=1. It is paused in phase Finalization; Start or Step continues it.",
                                 EnStatusSeverity.Warning), warned);
    Assert.Equal(new StatusEntry($"{text} The map is incomplete (phase Prepass) and can't be continued: The world has no configuration.",
                                 EnStatusSeverity.Warning), foreign);
    Assert.Equal(new StatusEntry($"{text} Issues: errors=2, warnings=0. The map is incomplete (phase Finalization) and can't be continued: "
                                 + "It has validation errors.", EnStatusSeverity.Error), invalid);

    static StatusEntry Import(EnGenResult result, EnPhase phase, int errors, int warnings, string? problem) =>
      LevelGenStatusMessages.ForImport(path, result, phase, 5, 4, 12, Map, errors, warnings, problem);
  }

  /// <summary>
  /// A run whose text seed is unknown is named by its numeric seed.
  /// </summary>
  [Fact]
  public void ForOutcome_NumericSeed_ShownInsteadOfText()
  {
    // Act
    StatusEntry paused = LevelGenStatusMessages.ForOutcome(EnGenResult.Paused, null, 0, 0, 0, LevelMapCounts.Empty, null,
                                                           TimeSpan.FromMilliseconds(3), 0, 0, numericSeed: 123);

    // Assert: The numeric seed, without quotes.
    Assert.Equal(new StatusEntry("LevelGen: numeric seed 123 Paused (3 ms).", EnStatusSeverity.Debug), paused);
  }
}
