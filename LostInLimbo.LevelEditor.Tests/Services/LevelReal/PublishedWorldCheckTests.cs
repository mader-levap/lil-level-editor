using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal;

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
    Assert.False(PublishedWorldCheck.HasChanged(EnGenResult.Paused, Inputs, EnGenResult.Paused, Inputs));
  }

  /// <summary>
  /// A new result (e.g. a Step ended) means a new world may be published.
  /// </summary>
  [Fact]
  public void HasChanged_ResultChanged_True()
  {
    // Act + Assert: First look, and a changed result.
    Assert.True(PublishedWorldCheck.HasChanged(null, null, EnGenResult.None, null));
    Assert.True(PublishedWorldCheck.HasChanged(EnGenResult.Running, Inputs, EnGenResult.Paused, Inputs));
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
    Assert.True(PublishedWorldCheck.HasChanged(EnGenResult.Finished, Inputs, EnGenResult.Finished, newInputs));
  }
}
