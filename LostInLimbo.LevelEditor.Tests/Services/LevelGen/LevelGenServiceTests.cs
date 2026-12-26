using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Result;
using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;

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
    var service = TestLevelGenServices.Create();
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
    var service = TestLevelGenServices.Create();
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
    var service = TestLevelGenServices.Create();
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
    var service = TestLevelGenServices.Create();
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
    var service = TestLevelGenServices.Create();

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
  /// failure and the reason, the version and the run inputs stay as they were.
  /// </summary>
  [Fact]
  public void Step_InvalidProps_ReturnsFalseWithoutThrowing()
  {
    // Arrange: A fresh service and an out-of-range difficulty.
    var service = TestLevelGenServices.Create();
    PropMain invalid = PropMain.Default with { Difficulty = -1 };

    // Act
    bool stepped = service.Step(invalid);
    bool started = service.Start(invalid);

    // Assert: Refused, nothing recorded.
    Assert.False(stepped);
    Assert.False(started);
    Assert.Equal(0, service.CommandVersion);
    Assert.Null(service.RunInputs());
    Assert.Contains("ifficulty", service.StartProblem);
    Assert.DoesNotContain("Parameter", service.StartProblem);
  }

  /// <summary>
  /// A catalog without an entry the library's builder needs starts nothing, and the reason names the entry. The next accepted
  /// command clears it.
  /// </summary>
  /// <param name="step">Whether Step is called instead of Start.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void StartProblem_CatalogLacksAnEntry_NamesIt(bool step)
  {
    // Arrange: The first catalog has no chair, the second one is complete.
    const string Chair = "debug.ent.chair";
    var catalogs = new FakeCatalogLibrary();
    ThmCatalog complete = TestCatalogs.Placeholder();
    var assets = complete.Assets.Assets.Where(pair => pair.Key != Chair).ToDictionary();
    ThmCatalog incomplete = ThmCatalog.Create(complete.Assets with { Assets = assets }, complete.Degeneration, complete.Themes.Values);
    catalogs.Contents[FakeCatalogLibrary.First] = LoadedCatalog.Usable(incomplete);
    var service = new LevelGenService(catalogs);
    Assert.Null(service.StartProblem);

    // Act + Assert: Refused, although the catalog itself is sound.
    Assert.Empty(service.CatalogProblems);
    Assert.False(Run());
    Assert.Contains($"'{Chair}'", service.StartProblem);
    Assert.DoesNotContain("Parameter", service.StartProblem);

    // Act + Assert: Accepted.
    catalogs.Select(FakeCatalogLibrary.Second);
    Assert.True(Run());
    Assert.Null(service.StartProblem);
    WaitWhileRunning(service);

    bool Run() => step ? service.Step(PropMain.Default) : service.Start(PropMain.Default);
  }

  /// <summary>
  /// The catalog stays the same instance, and the world of a run holds its content.
  /// </summary>
  [Fact]
  public void Catalog_IsThatOfTheRunsWorld()
  {
    // Arrange
    var service = TestLevelGenServices.Create();
    ThmCatalog? catalog = service.Catalog;

    // Act
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);

    // Assert
    Assert.NotNull(catalog);
    Assert.Empty(service.CatalogProblems);
    Assert.Same(catalog, service.Catalog);
    Assert.NotNull(service.World()?.Meta.Catalog);
    Assert.True(CatalogContent.AreEqual(catalog, service.World()!.Meta.Catalog), "The world must hold the service's catalog.");
  }

  /// <summary>
  /// New runs use the picked catalog; a paused run goes on with the one it was started with.
  /// </summary>
  [Fact]
  public void PickedCatalog_UsedByNewRunsOnly()
  {
    // Arrange: A run of the first catalog, paused after a step.
    var catalogs = new FakeCatalogLibrary();
    var service = new LevelGenService(catalogs);
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);

    // Act + Assert: Continued with its own catalog, although another one is picked.
    catalogs.Select(FakeCatalogLibrary.Second);
    Assert.Equal(FakeCatalogLibrary.Second, service.Catalog?.Assets.Id);
    Assert.True(service.Start(PropMain.Default));
    WaitWhileRunning(service);
    Assert.Equal(FakeCatalogLibrary.First, service.World()?.Meta.Catalog?.Assets.Id);

    // Act + Assert: The next run uses the picked one.
    Assert.True(service.Start(PropMain.Default));
    WaitWhileRunning(service);
    Assert.Equal(FakeCatalogLibrary.Second, service.World()?.Meta.Catalog?.Assets.Id);

    // Act + Assert: One that can't be used starts nothing.
    catalogs.Break(FakeCatalogLibrary.First, "Broken.");
    catalogs.Select(FakeCatalogLibrary.First);
    Assert.Equal(["Broken."], service.CatalogProblems);
    Assert.False(service.Start(PropMain.Default));
  }

  /// <summary>
  /// Without a catalog nothing can be generated from scratch, and a refused command changes nothing.
  /// </summary>
  [Fact]
  public void NoCatalog_NewRunsRefused()
  {
    // Arrange
    LevelGenService service = TestLevelGenServices.CreateWithoutCatalog("a", "b");

    // Act + Assert
    Assert.Null(service.Catalog);
    Assert.Equal(["a", "b"], service.CatalogProblems);
    Assert.False(service.Start(PropMain.Default));
    Assert.False(service.Step(PropMain.Default));
    Assert.Equal("The theme catalog can't be used.", service.StartProblem);
    Assert.Equal(EnGenResult.None, service.Status().Result);
    Assert.Null(service.RunInputs());
    Assert.Equal(0, service.CommandVersion);
  }

  /// <summary>
  /// An imported paused map has its own catalog, so it can be continued to the end without the editor's.
  /// </summary>
  [Fact]
  public void NoCatalog_ImportedPausedMapContinues()
  {
    // Arrange
    ImportedMap map = ExportAndRead(Stepped(1, PropMain.Default));
    LevelGenService service = TestLevelGenServices.CreateWithoutCatalog("a");
    Assert.True(service.Import(map));

    // Act
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);
    Assert.True(service.Start(PropMain.Default));
    WaitWhileRunning(service);

    // Assert: Finished; the next run would be a new one.
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
    Assert.False(service.Start(PropMain.Default));
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
  }

  #region Import

  /// <summary>
  /// Builds an imported map that is already complete.
  /// </summary>
  /// <param name="issues">Validation issues; none when null.</param>
  /// <returns>Map.</returns>
  private static ImportedMap Map(IReadOnlyList<LilIssue>? issues = null) =>
    new(@"C:\maps\level.lilmap", new LilWorld { Phase = EnPhase.Completed }, issues ?? [], "The world is already complete.");

  /// <summary>
  /// Importing over a paused run discards it: the imported world and a finished status are reported, run inputs are
  /// dropped and the command version rises.
  /// </summary>
  [Fact]
  public void Import_OverPausedRun_ReplacesIt()
  {
    // Arrange: A paused run.
    var service = TestLevelGenServices.Create();
    Assert.True(service.Step(PropMain.Default));
    WaitWhileRunning(service);
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    long version = service.CommandVersion;
    ImportedMap map = Map();

    // Act
    bool imported = service.Import(map);

    // Assert: The imported map in place of the run, as one more command.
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
    var service = TestLevelGenServices.Create();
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
    var service = TestLevelGenServices.Create();
    Assert.True(service.Import(Map()));
    Assert.True(service.Clear());
    Assert.Null(service.Imported());
    Assert.Null(service.World());

    // Arrange + Act + Assert: Step from scratch.
    ImportedMap map = Map();
    Assert.True(service.Import(map));
    Assert.True(service.Step(PropMain.Default));
    Assert.Null(service.Imported());
    Assert.NotNull(service.RunInputs());
    WaitWhileRunning(service);
    Assert.NotSame(map.World, service.World());
  }

  /// <summary>
  /// A start the library refuses keeps the imported map.
  /// </summary>
  [Fact]
  public void Import_ThenRefusedStart_Kept()
  {
    // Arrange
    var service = TestLevelGenServices.Create();
    ImportedMap map = Map();
    Assert.True(service.Import(map));

    // Act
    bool started = service.Start(PropMain.Default with { Difficulty = -1 });

    // Assert: Refused, and the map is still shown.
    Assert.False(started);
    Assert.Same(map, service.Imported());
    Assert.Same(map.World, service.World());
  }

  #endregion

  #region Import of a paused map

  /// <summary>
  /// A service whose run was stepped the given number of times and is paused.
  /// </summary>
  /// <param name="steps">Number of steps.</param>
  /// <param name="props">Properties of the run.</param>
  /// <returns>Service.</returns>
  private static LevelGenService Stepped(int steps, PropMain props)
  {
    var service = TestLevelGenServices.Create();
    for (int step = 0; step < steps; step++)
    {
      Assert.True(service.Step(props));
      WaitWhileRunning(service);
    }
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    return service;
  }

  /// <summary>
  /// Writes the world of a service to a map file and reads it back, as export and import do.
  /// </summary>
  /// <param name="service">Service with a world.</param>
  /// <param name="change">Changes the exported world first; null for none.</param>
  /// <returns>Map read from the file.</returns>
  private static ImportedMap ExportAndRead(LevelGenService service, Action<LilWorld>? change = null)
  {
    string directory = Path.Combine(Path.GetTempPath(), "lil-level-gen-tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
      var files = new MapFileService(directory);
      string path = Path.Combine(directory, "level.lilmap");
      LilWorld world = WorldCopy.Copy(service.World())!;
      change?.Invoke(world);
      files.Write(path, world);
      return files.Read(path);
    }
    finally
    {
      Directory.Delete(directory, recursive: true);
    }
  }

  /// <summary>
  /// Content of a world as saved (everything except the run id).
  /// </summary>
  /// <param name="world">World.</param>
  /// <returns>Bytes.</returns>
  private static byte[] Bytes(LilWorld? world)
  {
    Assert.NotNull(world);
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    return stream.ToArray();
  }

  /// <summary>
  /// A paused map exported to a file, imported into another service and stepped to the end is the same as the run that
  /// never left its service.
  /// </summary>
  /// <param name="builder">Graph builder forced by the user; null for none.</param>
  [Theory]
  [InlineData(null)]
  [InlineData(EnGraphBuilder.Linear)]
  public void Import_PausedMap_ContinuesLikeOriginalRun(EnGraphBuilder? builder)
  {
    // Arrange: A paused run, and its map from a file.
    PropMain props = PropMain.Default with { TextSeed = "continue", Difficulty = 5 };
    var original = TestLevelGenServices.Create();
    Assert.True(original.Step(props, new LevelGenConfigOverrides(builder)));
    WaitWhileRunning(original);
    ImportedMap map = ExportAndRead(original);
    var service = TestLevelGenServices.Create();

    // Act + Assert: Imported as paused, with its inputs, seed and world.
    Assert.True(service.Import(map));
    Assert.Same(map, service.Imported());
    Assert.Equal(1, service.CommandVersion);
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    Assert.Equal(original.Status().Seed, service.Status().Seed);
    Assert.Equal(original.Status().Completion, service.Status().Completion);
    Assert.Equal(original.RunInputs(), service.RunInputs());
    Assert.Equal(Bytes(original.World()), Bytes(service.World()));

    // Act + Assert: The first step makes it an ordinary run (no longer the map in the file), with the same inputs.
    // The run id stays too, so only changed chunks are redrawn.
    LevelGenRunInputs? inputs = service.RunInputs();
    long runId = service.World()!.RunId;
    Assert.True(service.Step(PropMain.Default with { TextSeed = "ignored" }));
    Assert.Null(service.Imported());
    Assert.Same(inputs, service.RunInputs());
    WaitWhileRunning(service);
    Assert.NotEqual(0, runId);
    Assert.Equal(runId, service.World()!.RunId);

    // Act: Both to the end.
    foreach (LevelGenService each in new[] { original, service })
    {
      while (each.Status().Result != EnGenResult.Finished)
      {
        Assert.True(each.Step(PropMain.Default), $"Step refused: {each.Status()}");
        WaitWhileRunning(each);
      }
    }

    // Assert: The same map.
    Assert.Equal(Bytes(original.World()), Bytes(service.World()));
  }

  /// <summary>
  /// An imported paused map keeps its own catalog when it is continued; the next new run uses the service's again.
  /// </summary>
  [Fact]
  public void Import_PausedMapWithOtherCatalog_KeptByItsRunOnly()
  {
    // Arrange: A paused map whose catalog has one more material.
    ImportedMap map = ExportAndRead(Stepped(1, PropMain.Default), world => world.Meta.Catalog = TestCatalogs.WithExtraMaterial());
    var service = TestLevelGenServices.Create();
    ThmCatalog? catalog = service.Catalog;
    Assert.True(service.Import(map));

    // Act + Assert: Continued with the map's catalog.
    Assert.True(service.Start(PropMain.Default));
    WaitWhileRunning(service);
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
    Assert.True(CatalogContent.AreEqual(map.World.Meta.Catalog, service.World()?.Meta.Catalog), "The continued run must keep the map's catalog.");

    // Act + Assert: A new run has the service's.
    Assert.True(service.Start(PropMain.Default));
    WaitWhileRunning(service);
    Assert.True(CatalogContent.AreEqual(catalog, service.World()?.Meta.Catalog), "A new run must use the service's catalog.");
  }

  /// <summary>
  /// An imported paused map can be continued with Start in one go, or discarded with Clear.
  /// </summary>
  [Fact]
  public void Import_PausedMap_StartOrClear()
  {
    // Arrange
    ImportedMap map = ExportAndRead(Stepped(2, PropMain.Default with { TextSeed = "start" }));
    var service = TestLevelGenServices.Create();

    // Act + Assert: Start resumes it.
    Assert.True(service.Import(map));
    Assert.True(service.Start(PropMain.Default));
    WaitWhileRunning(service);
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
    Assert.Equal("start", service.RunInputs()?.Props?.TextSeed);

    // Act + Assert: Imported again over the finished run, then cleared.
    Assert.True(service.Import(map));
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    Assert.True(service.Clear());
    Assert.Equal(EnGenResult.None, service.Status().Result);
    Assert.Null(service.Imported());
    Assert.Null(service.RunInputs());
    Assert.Null(service.World());
  }

  /// <summary>
  /// Imports replace each other in any order: paused over paused, complete over paused, paused over complete.
  /// </summary>
  [Fact]
  public void Import_OverImport_Replaces()
  {
    // Arrange: Two different paused maps and a complete one; a paused run to begin with.
    ImportedMap first = ExportAndRead(Stepped(1, PropMain.Default with { TextSeed = "first" }));
    ImportedMap second = ExportAndRead(Stepped(2, PropMain.Default with { TextSeed = "second" }));
    ImportedMap complete = Map();
    LevelGenService service = Stepped(1, PropMain.Default);

    foreach (ImportedMap map in new[] { first, second, complete, first })
    {
      // Act
      Assert.True(service.Import(map));

      // Assert: The latest import is shown.
      Assert.Same(map, service.Imported());
      Assert.Equal(map == complete ? EnGenResult.Finished : EnGenResult.Paused, service.Status().Result);
      Assert.Equal(map.World.Meta.Props?.TextSeed, service.RunInputs()?.Props?.TextSeed);
      Assert.Equal(Bytes(map.World), Bytes(service.World()));
    }
  }

  /// <summary>
  /// A paused map with a validation error keeps showing its errors instead of being continued.
  /// </summary>
  [Fact]
  public void Import_PausedMapWithErrors_ReportsValidationError()
  {
    // Arrange
    var error = new LilIssue(EnIssueSeverity.Error, EnIssueCode.NodeIdEmpty, "e");
    ImportedMap map = ExportAndRead(Stepped(2, PropMain.Default)) with { Issues = [error] };
    var service = TestLevelGenServices.Create();

    // Act
    Assert.True(service.Import(map));

    // Assert: The errors and the world, not a paused run.
    Assert.Equal(EnGenResult.ValidationError, service.Status().Result);
    Assert.Equal([error], service.Status().ValidationIssues);
    Assert.Same(map.World, service.World());
  }

  /// <summary>
  /// A map that can't be continued still shows its seed and run inputs; the next command starts from scratch.
  /// </summary>
  [Fact]
  public void Import_CompleteMap_ReportsSeedAndRunInputs()
  {
    // Arrange: A finished run, exported.
    var original = TestLevelGenServices.Create();
    Assert.True(original.Start(PropMain.Default with { TextSeed = "complete" }));
    WaitWhileRunning(original);
    ImportedMap map = ExportAndRead(original);
    var service = TestLevelGenServices.Create();

    // Act
    Assert.True(service.Import(map));

    // Assert: Finished, with the seed and the inputs of the original run.
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
    Assert.Equal(original.Status().Seed, service.Status().Seed);
    Assert.Equal(original.RunInputs(), service.RunInputs());

    // Act + Assert: A step starts a new run with the given properties.
    Assert.True(service.Step(PropMain.Default with { TextSeed = "next" }));
    Assert.Null(service.Imported());
    WaitWhileRunning(service);
    Assert.Equal("next", service.RunInputs()?.Props?.TextSeed);
  }

  /// <summary>
  /// A map with a configuration but no properties can be continued; its run inputs have no properties.
  /// </summary>
  [Fact]
  public void Import_PausedMapWithoutProps_CanBeContinued()
  {
    // Arrange
    ImportedMap map = ExportAndRead(Stepped(2, PropMain.Default), world => world.Meta.Props = null);
    var service = TestLevelGenServices.Create();

    // Act
    Assert.True(service.Import(map));

    // Assert: Paused, with the configuration of the map and no properties.
    Assert.Equal(EnGenResult.Paused, service.Status().Result);
    LevelGenRunInputs? inputs = service.RunInputs();
    Assert.NotNull(inputs);
    Assert.Null(inputs.Props);
    Assert.Equal(map.World.Meta.Config, inputs.Config);
  }

  #endregion
}
