using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Headless tests for <see cref="LevelGenService"/> (a real generation session; no engine).
/// </summary>
public sealed class LevelGenServiceTests
{
  /// <summary>Longest wait for one generation step to end.</summary>
  private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);

  /// <summary>
  /// Waits until the service is no longer running.
  /// </summary>
  /// <param name="service">Service.</param>
  private static void WaitWhileRunning(LevelGenService service)
  {
    var clock = Stopwatch.StartNew();
    while (service.Status().Result == EnGenResult.Running)
    {
      Assert.True(clock.Elapsed < StepTimeout, "The step did not end in time.");
      Thread.Sleep(1);
    }
  }

  /// <summary>
  /// The command version rises once per successful Step and Clear, and not for commands that do nothing.
  /// </summary>
  [Fact]
  public void CommandVersion_RisesOnSuccessfulCommandsOnly()
  {
    // Arrange: A fresh service.
    var service = new LevelGenService();
    Assert.Equal(0, service.CommandVersion);

    // Act + Assert: A Step from scratch counts.
    Assert.True(service.Step(PropMain.Default));
    Assert.Equal(1, service.CommandVersion);
    WaitWhileRunning(service);

    // Act + Assert: Pause and Cancel of a run that is not running do nothing and do not count.
    Assert.False(service.Pause());
    Assert.False(service.Cancel());
    Assert.Equal(1, service.CommandVersion);

    // Act + Assert: The next Step (a resume) counts, then a Clear.
    if (service.Status().Result == EnGenResult.Paused)
    {
      Assert.True(service.Step(PropMain.Default));
      Assert.Equal(2, service.CommandVersion);
      WaitWhileRunning(service);
    }
    long beforeClear = service.CommandVersion;
    Assert.True(service.Clear());
    Assert.Equal(beforeClear + 1, service.CommandVersion);
  }
}
