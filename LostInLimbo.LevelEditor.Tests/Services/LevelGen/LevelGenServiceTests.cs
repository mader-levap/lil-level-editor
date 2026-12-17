using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelGen.Data.Result;
using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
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
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    Assert.True(service.Step(PropMain.Default));
    Assert.Equal(2, service.CommandVersion);
    WaitWhileRunning(service);
    Assert.True(service.Clear());
    Assert.Equal(3, service.CommandVersion);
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
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);
    var second = service.World();
    Assert.NotNull(second);
    Assert.NotSame(first, second);

    // Act + Assert: After a Clear there is no world, not the cached one.
    Assert.True(service.Clear());
    Assert.Null(service.World());
  }

  /// <summary>
  /// Run inputs are absent before the first run, recorded by a fresh start, kept by a resume and dropped by a Clear.
  /// </summary>
  [Fact]
  public void RunInputs_Lifecycle()
  {
    // Arrange: A fresh service and form properties with a seed.
    var service = new LevelGenService();
    PropMain props = PropMain.Default with { TextSeed = "inputs" };

    // Assert: Nothing attempted yet.
    Assert.Null(service.RunInputs());

    // Act + Assert: A fresh step records the properties it was given.
    Assert.True(service.Step(props));
    WaitWhileRunning(service);
    LevelGenRunInputs? first = service.RunInputs();
    Assert.NotNull(first);
    Assert.Equal(props, first.Props);

    // Act + Assert: A resume keeps the inputs of the run it resumes, even when the form changed.
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    Assert.True(service.Step(props with { TextSeed = "changed" }));
    WaitWhileRunning(service);
    Assert.Same(first, service.RunInputs());

    // Act + Assert: A Clear drops them.
    Assert.True(service.Clear());
    Assert.Null(service.RunInputs());
  }

  /// <summary>
  /// The overrides given to a start reach the configuration recorded in the run inputs.
  /// </summary>
  /// <param name="builder">Graph builder forced by the overrides.</param>
  [Theory]
  [InlineData(EnGraphBuilder.Simple)]
  [InlineData(EnGraphBuilder.Linear)]
  public void Step_Overrides_ReachRunConfig(EnGraphBuilder builder)
  {
    // Arrange
    var service = new LevelGenService();

    // Act
    Assert.True(service.Step(PropMain.Default, new LevelGenConfigOverrides(builder)));
    WaitWhileRunning(service);

    // Assert: The recorded configuration uses the forced builder.
    LevelGenRunInputs? inputs = service.RunInputs();
    Assert.NotNull(inputs);
    Assert.Equal(builder, inputs.Config.Graph.GraphBuilder.Builder);
  }

  /// <summary>
  /// Properties the library rejects do not start a run and do not throw out of the service: the command reports
  /// failure, the version and the run inputs stay as they were.
  /// </summary>
  [Fact]
  public void Step_InvalidProps_ReturnsFalseWithoutThrowing()
  {
    // Arrange: A fresh service and an out-of-range difficulty.
    var service = new LevelGenService();
    PropMain invalid = PropMain.Default with { Difficulty = -1 };

    // Act
    bool stepped = service.Step(invalid);
    bool started = service.Start(invalid);

    // Assert: Refused, nothing recorded.
    Assert.False(stepped);
    Assert.False(started);
    Assert.Equal(0, service.CommandVersion);
    Assert.Null(service.RunInputs());
  }

  #region Import

  /// <summary>
  /// An imported map without errors.
  /// </summary>
  /// <param name="issues">Validation issues; none when null.</param>
  /// <returns>Map.</returns>
  private static ImportedMap Map(IReadOnlyList<LilIssue>? issues = null) =>
    new(@"C:\maps\level.lilmap", new LilWorld { Phase = EnPhase.Completed }, issues ?? []);

  /// <summary>
  /// Importing over a paused run discards it: the imported world and a finished status are reported, run inputs are
  /// dropped and the command version rises.
  /// </summary>
  [Fact]
  public void Import_OverPausedRun_ReplacesIt()
  {
    // Arrange: A paused run.
    var service = new LevelGenService();
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    long version = service.CommandVersion;
    ImportedMap map = Map();

    // Act
    bool imported = service.Import(map);

    // Assert
    Assert.True(imported);
    Assert.Same(map, service.Imported());
    Assert.Same(map.World, service.World());
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
    Assert.Equal(1f, service.Status().Completion);
    Assert.Null(service.RunInputs());
    Assert.Equal(version + 1, service.CommandVersion);
  }

  /// <summary>
  /// A map with an error issue reports a validation error and carries its issues; warnings alone do not.
  /// </summary>
  [Fact]
  public void Import_Issues_ReportedInStatus()
  {
    // Arrange
    var service = new LevelGenService();
    var warning = new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w");
    var error = new LilIssue(EnIssueSeverity.Error, EnIssueCode.NodeIdEmpty, "e");

    // Act + Assert: Warning only.
    Assert.True(service.Import(Map([warning])));
    Assert.Equal(EnGenResult.Finished, service.Status().Result);

    // Act + Assert: With an error.
    Assert.True(service.Import(Map([warning, error])));
    Assert.Equal(EnGenResult.ValidationError, service.Status().Result);
    Assert.Equal([warning, error], service.Status().ValidationIssues);
  }

  /// <summary>
  /// Clear removes the imported map; a new run replaces it.
  /// </summary>
  [Fact]
  public void Import_ThenClearOrRun_Dropped()
  {
    // Arrange + Act + Assert: Clear.
    var service = new LevelGenService();
    Assert.True(service.Import(Map()));
    Assert.True(service.Clear());
    Assert.Null(service.Imported());
    Assert.Null(service.World());

    // Arrange + Act + Assert: Step from scratch.
    Assert.True(service.Import(Map()));
    Assert.True(service.Step(PropMain.Default));
    Assert.Null(service.Imported());
    Assert.NotNull(service.RunInputs());
    WaitWhileRunning(service);
    Assert.NotSame(Map().World, service.World());
  }

  /// <summary>
  /// A start the library refuses keeps the imported map.
  /// </summary>
  [Fact]
  public void Import_ThenRefusedStart_Kept()
  {
    // Arrange
    var service = new LevelGenService();
    ImportedMap map = Map();
    Assert.True(service.Import(map));

    // Act
    bool started = service.Start(PropMain.Default with { Difficulty = -1 });

    // Assert
    Assert.False(started);
    Assert.Same(map, service.Imported());
    Assert.Same(map.World, service.World());
  }

  #endregion
}
