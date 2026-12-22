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

    // Assert: Texts and severities.
    Assert.Equal(new StatusEntry("Loop: started with seed \"5\".", EnStatusSeverity.Info), start);
    Assert.Equal(new StatusEntry("Loop: seed \"5\" Finished (42 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5.", EnStatusSeverity.Success), iteration);
    Assert.Equal(new StatusEntry("Loop: seed \"6\" ended with ValidationError (42 ms). Loop stopped.", EnStatusSeverity.Error), invalid);
    Assert.Equal(new StatusEntry("Loop: seed \"7\" ended with Error (42 ms) - boom. Loop stopped.", EnStatusSeverity.Error), error);
    Assert.Equal(new StatusEntry("Loop: failed to start generation with seed \"8\". Loop stopped.", EnStatusSeverity.Error), startFailed);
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

    // Assert: Counts follow the existing text; finished runs with warnings become warnings.
    Assert.Equal(new StatusEntry("LevelGen: seed \"mordor\" Finished (42 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5. Issues: errors=0, warnings=2.", EnStatusSeverity.Warning), finished);
    Assert.Equal(new StatusEntry("LevelGen: seed \"007\" ValidationError (42 ms). Graph: nodes=1, edges=0. Map: steps=3, faces=30, openings=2, pieces=17, entity pieces=5. Issues: errors=3, warnings=1.", EnStatusSeverity.Error), invalid);
    Assert.Equal(new StatusEntry("Loop: seed \"5\" Finished (42 ms). Graph: nodes=5, edges=4. Map: steps=12, faces=30, openings=2, pieces=17, entity pieces=5. Issues: errors=0, warnings=1.", EnStatusSeverity.Warning), iteration);
    Assert.Equal(new StatusEntry("Loop: seed \"6\" ended with ValidationError (42 ms). Issues: errors=2, warnings=0. Loop stopped.", EnStatusSeverity.Error), loopInvalid);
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

    // Assert: Texts and severities.
    Assert.Equal(new StatusEntry("F5: started generation with seed \"42\".", EnStatusSeverity.Info), start);
    Assert.Equal(new StatusEntry("F5: failed to start generation with seed \"43\".", EnStatusSeverity.Error), startFailed);
  }
}
