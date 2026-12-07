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

  /// <summary>
  /// The world is copied once per published state: repeated calls without a state change return the same instance.
  /// </summary>
  [Fact]
  public void World_UnchangedState_ReturnsSameInstance()
  {
    // Arrange: One finished step, which publishes a world (Paused or Finished).
    var service = new LevelGenService();
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);

    // Act: Fetch the world twice.
    var first = service.World();
    var second = service.World();

    // Assert: A world, shared by both calls.
    Assert.NotNull(first);
    Assert.Same(first, second);
  }

  /// <summary>
  /// A new command publishes a new state: the next call copies the new world, and a Clear leaves none.
  /// </summary>
  [Fact]
  public void World_AfterNextCommand_ReturnsNewInstance()
  {
    // Arrange: One finished step and its world.
    var service = new LevelGenService();
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);
    var first = service.World();
    Assert.NotNull(first);

    // Act + Assert: The next step (possible only while paused) publishes a different world instance.
    if (service.Status().Result == EnGenResult.Paused)
    {
      Assert.True(service.Step(PropMain.Default));
      WaitWhileRunning(service);
      var second = service.World();
      Assert.NotNull(second);
      Assert.NotSame(first, second);
    }

    // Act + Assert: After a Clear there is no world, not the cached one.
    Assert.True(service.Clear());
    Assert.Null(service.World());
  }
}
