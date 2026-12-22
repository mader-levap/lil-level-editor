using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// Headless tests for <see cref="PublishedWorldCheck"/>.
/// </summary>
public sealed class PublishedWorldCheckTests
{
  /// <summary>Run inputs of one run.</summary>
  private static readonly LevelGenRunInputs Inputs = new(PropMain.Default, CnfLevelGeneration.Default);

  /// <summary>
  /// Same result and same inputs: nothing to fetch.
  /// </summary>
  [Fact]
  public void HasChanged_NothingChanged_False()
  {
    // Act + Assert: No change.
    Assert.False(PublishedWorldCheck.HasChanged(EnGenResult.Paused, Inputs, 3, EnGenResult.Paused, Inputs, 3));
  }

  /// <summary>
  /// A new result (e.g. a Step ended) means a new world may be published.
  /// </summary>
  [Fact]
  public void HasChanged_ResultChanged_True()
  {
    // Act + Assert: First look, and a changed result.
    Assert.True(PublishedWorldCheck.HasChanged(null, null, 0, EnGenResult.None, null, 0));
    Assert.True(PublishedWorldCheck.HasChanged(EnGenResult.Running, Inputs, 3, EnGenResult.Paused, Inputs, 3));
  }

  /// <summary>
  /// New run inputs (a new run) with the same result still count, compared by reference.
  /// </summary>
  [Fact]
  public void HasChanged_NewRunInputs_True()
  {
    // Arrange: Equal by value, a different instance.
    var newInputs = new LevelGenRunInputs(PropMain.Default, CnfLevelGeneration.Default);

    // Act + Assert: Reference change detected.
    Assert.True(PublishedWorldCheck.HasChanged(EnGenResult.Finished, Inputs, 3, EnGenResult.Finished, newInputs, 3));
  }

  /// <summary>
  /// A Step that started and ended between two looks (Paused before and after, same run) is still a change: the
  /// command version rose.
  /// </summary>
  [Fact]
  public void HasChanged_StepBetweenLooks_True()
  {
    // Act + Assert: Only the command version differs.
    Assert.True(PublishedWorldCheck.HasChanged(EnGenResult.Paused, Inputs, 3, EnGenResult.Paused, Inputs, 4));
  }

  /// <summary>
  /// A published world is drawn, whatever the result.
  /// </summary>
  /// <param name="result">Current result.</param>
  [Theory]
  [InlineData(EnGenResult.Paused)]
  [InlineData(EnGenResult.Finished)]
  [InlineData(EnGenResult.ValidationError)]
  public void Decide_World_Draw(EnGenResult result)
  {
    // Act + Assert: Drawn, with or without a new run.
    Assert.Equal(EnSyncAction.Draw, PublishedWorldCheck.Decide(true, result, runInputsChanged: false));
    Assert.Equal(EnSyncAction.Draw, PublishedWorldCheck.Decide(true, result, runInputsChanged: true));
  }

  /// <summary>
  /// No world after a generation Clear (result None), or a new run without a world yet: the level is cleared.
  /// </summary>
  [Fact]
  public void Decide_ClearedOrNewRunWithoutWorld_Clear()
  {
    // Act + Assert: Both cases clear.
    Assert.Equal(EnSyncAction.Clear, PublishedWorldCheck.Decide(false, EnGenResult.None, runInputsChanged: true));
    Assert.Equal(EnSyncAction.Clear, PublishedWorldCheck.Decide(false, EnGenResult.None, runInputsChanged: false));
    Assert.Equal(EnSyncAction.Clear, PublishedWorldCheck.Decide(false, EnGenResult.Running, runInputsChanged: true));
  }

  /// <summary>
  /// No world while the same run goes on (a Step or Resume): the level is kept, so it does not flicker.
  /// </summary>
  [Fact]
  public void Decide_SameRunRunning_Keep()
  {
    // Act + Assert: Kept.
    Assert.Equal(EnSyncAction.Keep, PublishedWorldCheck.Decide(false, EnGenResult.Running, runInputsChanged: false));
  }

  /// <summary>
  /// A continued run that was stopped or failed has lost its world for good: the level is cleared (BUG-11).
  /// </summary>
  /// <param name="result">Current result.</param>
  [Theory]
  [InlineData(EnGenResult.Cancelled)]
  [InlineData(EnGenResult.Error)]
  public void Decide_SameRunEndedWithoutWorld_Clear(EnGenResult result)
  {
    // Act + Assert: Cleared.
    Assert.Equal(EnSyncAction.Clear, PublishedWorldCheck.Decide(false, result, runInputsChanged: false));
  }
}
