using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// Interface for level generation service.
/// </summary>
public interface ILevelGenService
{
  /// <summary>The theme catalogs to choose from, and the one picked for new runs.</summary>
  ICatalogLibrary Catalogs { get; }

  /// <summary>
  /// The picked theme catalog, which new runs use; always the same instance for the same pick. Null when it can't be used
  /// (<see cref="CatalogProblems"/>): then runs can't be started from scratch. A continued run, also
  /// one from an imported map, keeps the catalog of its own world (<c>LilWorld.Meta.Catalog</c>), so to draw or check a
  /// world, take that one. The first use of a catalog reads its files.
  /// </summary>
  ThmCatalog? Catalog { get; }

  /// <summary>
  /// Why the picked catalog can't be used, one sentence for each problem; empty when it can. Always the same instance for the same
  /// pick.
  /// </summary>
  IReadOnlyList<string> CatalogProblems { get; }

  /// <summary>
  /// Try to start level generation.
  /// </summary>
  /// <param name="props">Properties used in config generation.</param>
  /// <param name="overrides">Configuration fields forced over the generated configuration; null for none.</param>
  /// <returns>True if start succeeded, otherwise false.</returns>
  /// <remarks>Resuming a paused run ignores both arguments (the run keeps its configuration).</remarks>
  bool Start(PropMain props, LevelGenConfigOverrides? overrides = null);

  /// <summary>
  /// Try to advance one step in level generation.
  /// </summary>
  /// <param name="props">Properties used in config generation.</param>
  /// <param name="overrides">Configuration fields forced over the generated configuration; null for none.</param>
  /// <returns>True if step succeeded, otherwise false.</returns>
  /// <remarks>Resuming a paused run ignores both arguments (the run keeps its configuration).</remarks>
  bool Step(PropMain props, LevelGenConfigOverrides? overrides = null);

  /// <summary>
  /// Why the last <see cref="Start"/> or <see cref="Step"/> was refused, one sentence for the user; for example, what the theme
  /// catalog lacks. Null when it was accepted, before the first one, and when the reason is unknown or only that a run is in
  /// flight.
  /// </summary>
  string? StartProblem { get; }

  /// <summary>
  /// Try to pause level generation.
  /// </summary>
  /// <returns>True if pause succeeded, otherwise false.</returns>
  bool Pause();

  /// <summary>
  /// Try to cancel level generation.
  /// </summary>
  /// <returns>True if cancel succeeded, otherwise false.</returns>
  bool Cancel();

  /// <summary>
  /// Try to discard a non-running session (typically a paused one, which can't be canceled),
  /// returning to the never-ran state. Never blocks.
  /// </summary>
  /// <returns>True if the session was cleared, otherwise false (for example, while running).</returns>
  bool Clear();

  /// <summary>
  /// Try to show a map read from a file instead of the generated one. Discards the current world, also that of a paused
  /// run. A map that can be continued and has no validation errors becomes a paused run, which <see cref="Start"/> and
  /// <see cref="Step"/> continue. Does not wait for a run.
  /// </summary>
  /// <param name="map">Map to show; its world must not be changed afterward.</param>
  /// <returns>True if the map is now the current world, otherwise false (while running).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentException">The map claims that it can be continued, but the library refuses it.</exception>
  /// <remarks>
  /// The map stays until a run starts or continues, another map is imported or <see cref="Clear"/> succeeds.
  /// </remarks>
  bool Import(ImportedMap map);

  /// <summary>
  /// Get the imported map.
  /// </summary>
  /// <returns>
  /// Map the current world was imported from, or null if the world does not come from a file or was continued since.
  /// </returns>
  ImportedMap? Imported();

  /// <summary>
  /// Get status of generation.
  /// </summary>
  /// <returns>
  /// Status of generation. For an imported map: <see cref="EnGenResult.ValidationError"/> if its issues contain an
  /// error, <see cref="EnGenResult.Paused"/> if it can be continued, otherwise <see cref="EnGenResult.Finished"/>. It
  /// has no elapsed time, and seed 0 when the file holds no configuration.
  /// </returns>
  GenerationStatus Status();

  /// <summary>
  /// Get generated world.
  /// </summary>
  /// <returns>Generated world or null if world is not available.</returns>
  /// <remarks>
  /// The world is copied from the generator once per published state and the same instance is returned to every
  /// caller until the state changes (a run ends, a new command starts). It is shared: treat it as read-only. Call on
  /// the game thread.
  /// </remarks>
  LilWorld? World();

  /// <summary>
  /// Get the properties and generated configuration of the current or last run, as they were
  /// when the run was started from scratch (a resumed run keeps them), or those of the imported map.
  /// </summary>
  /// <returns>
  /// Run inputs, or null if no run was started, the session was cleared or the imported map holds no configuration.
  /// </returns>
  /// <remarks>The numeric seed actually used is <see cref="GenerationStatus.Seed"/>.</remarks>
  LevelGenRunInputs? RunInputs();

  /// <summary>
  /// Raised by one whenever <see cref="Start"/>, <see cref="Step"/>, <see cref="Clear"/> or <see cref="Import"/>
  /// succeeds (resuming included); 0 before the first. Cheap.
  /// </summary>
  /// <remarks>
  /// For consumers that poll the status once per frame: a run can be claimed and finish between two polls (a Step on
  /// a warm generator is Paused before and Paused after), so the result and run inputs alone can miss a published
  /// world. Commands run on the game thread and set the status to Running before they return, so a consumer that also
  /// compares this version sees every published world.
  /// </remarks>
  long CommandVersion { get; }
}

/// <summary>
/// Level generation service. Acts as wrapper for <c>LevelGenSession</c>.
/// </summary>
public sealed class LevelGenService : GameServiceBase, ILevelGenService
{
  /// <summary>Level generation session.</summary>
  private readonly LevelGenSession _levelGenSession = new();

  /// <inheritdoc />
  public ICatalogLibrary Catalogs { get; }

  /// <inheritdoc />
  public ThmCatalog? Catalog => Catalogs.Get(Catalogs.Selected.Id).Catalog;

  /// <inheritdoc />
  public IReadOnlyList<string> CatalogProblems => Catalogs.Get(Catalogs.Selected.Id).Problems;

  /// <summary>
  /// Properties and configuration of the run last started from scratch or of the map last imported; null before the
  /// first, after <see cref="Clear"/> and for a map without a configuration.
  /// </summary>
  private LevelGenRunInputs? _runInputs;

  /// <summary>Imported map the current world comes from; null when there is none or it was continued.</summary>
  private ImportedMap? _imported;

  /// <summary>
  /// Status reported for an <see cref="_imported"/> map that is shown instead of the session's world (the session is
  /// idle meanwhile); one instance per import. Null when the session holds the map as a paused run, or without one.
  /// </summary>
  private GenerationStatus? _importedStatus;

  /// <summary>World returned by the last <see cref="World"/> call that copied it; shared by all callers.</summary>
  private LilWorld? _cachedWorld;

  /// <summary>Status observed when <see cref="_cachedWorld"/> was copied (compared by reference); null before the first copy.</summary>
  private GenerationStatus? _cachedWorldStatus;

  /// <summary><see cref="CommandVersion"/> observed when <see cref="_cachedWorld"/> was copied.</summary>
  private long _cachedWorldVersion;

  /// <inheritdoc />
  public long CommandVersion { get; private set; }

  /// <inheritdoc />
  public string? StartProblem { get; private set; }

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="catalogs">Theme catalogs of new runs.</param>
  /// <exception cref="ArgumentNullException"><paramref name="catalogs"/> is null.</exception>
  public LevelGenService(ICatalogLibrary catalogs)
  {
    Catalogs = catalogs ?? throw new ArgumentNullException(nameof(catalogs));
  }

  #region Commands

  /// <inheritdoc />
  public bool Start(PropMain props, LevelGenConfigOverrides? overrides = null)
  {
    StartProblem = null;
    var status = _levelGenSession.Status();
    if (status.Result == EnGenResult.Running) return false; // already running

    bool started = status.Result == EnGenResult.Paused
      ? ResumeGen(EnRunKind.All)
      : StartGen(EnRunKind.All, props, overrides ?? LevelGenConfigOverrides.None);
    if (started) CommandVersion++;
    return started;
  }

  /// <inheritdoc />
  public bool Step(PropMain props, LevelGenConfigOverrides? overrides = null)
  {
    StartProblem = null;
    var status = _levelGenSession.Status();
    if (status.Result == EnGenResult.Running) return false; // already running

    bool started = status.Result == EnGenResult.Paused
      ? ResumeGen(EnRunKind.Step)
      : StartGen(EnRunKind.Step, props, overrides ?? LevelGenConfigOverrides.None);
    if (started) CommandVersion++;
    return started;
  }

  /// <inheritdoc />
  public bool Pause()
  {
    var status = _levelGenSession.Status();
    if (status.Result != EnGenResult.Running) return false; // not running

    return _levelGenSession.Pause();
  }

  /// <inheritdoc />
  public bool Cancel()
  {
    var status = _levelGenSession.Status();
    if (status.Result != EnGenResult.Running) return false; // not running

    return _levelGenSession.Cancel();
  }

  /// <inheritdoc />
  public bool Clear()
  {
    var status = _levelGenSession.Status();
    if (status.Result == EnGenResult.Running) return false; // running runs are canceled, not cleared

    // Zero timeout: never wait. A non-running session has no run in flight, so it clears at once.
    bool cleared = _levelGenSession.Clear(TimeSpan.Zero);
    if (cleared)
    {
      _runInputs = null;
      DropImported();
      CommandVersion++;
    }
    return cleared;
  }

  /// <inheritdoc />
  public bool Import(ImportedMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (_levelGenSession.Status().Result == EnGenResult.Running) return false; // the run would publish over the map

    // Errors are more useful to see than a paused run: continuing a broken map would only lead to a broken level.
    bool hasErrors = map.Issues.Any(issue => issue.IsError);
    bool continuable = map.ContinueProblem == null && !hasErrors;
    if (!(continuable ? _levelGenSession.Restore(map.World) : _levelGenSession.Clear(TimeSpan.Zero))) return false;

    CnfLevelGeneration? config = map.World.Meta.Config;
    _runInputs = config == null ? null : new LevelGenRunInputs(map.World.Meta.Props, config);
    _imported = map;
    _importedStatus = continuable ? null : new GenerationStatus
    {
      Result = hasErrors ? EnGenResult.ValidationError : EnGenResult.Finished,
      Seed = config?.General.Seed ?? 0,
      Completion = 1f,
      ValidationIssues = map.Issues,
    };
    CommandVersion++;
    return true;
  }

  #endregion

  #region Queries

  /// <inheritdoc />
  public GenerationStatus Status()
  {
    return _importedStatus ?? _levelGenSession.Status();
  }

  /// <inheritdoc />
  public ImportedMap? Imported()
  {
    return _imported;
  }

  /// <inheritdoc />
  /// <remarks>
  /// The session deep-copies the world on every call, so the copy is cached until the status instance or the command
  /// version changes. The session publishes a new immutable status with every change and statuses only move forward,
  /// so a stale key can at worst cause one extra copy: when the worker publishes between the status read and the
  /// world sample, the cached world is newer than its key, and the next call sees a new status and copies again. The
  /// command version guards against a status instance reused across commands (for example the default after Clear).
  /// </remarks>
  public LilWorld? World()
  {
    if (_imported != null && _importedStatus != null) return _imported.World;

    GenerationStatus status = _levelGenSession.Status();
    long version = CommandVersion;
    if (ReferenceEquals(status, _cachedWorldStatus) && version == _cachedWorldVersion) return _cachedWorld;

    LilWorld? world = _levelGenSession.World();
    _cachedWorldStatus = status;
    _cachedWorldVersion = version;
    _cachedWorld = world;
    return world;
  }

  /// <inheritdoc />
  public LevelGenRunInputs? RunInputs()
  {
    return _runInputs;
  }

  #endregion

  #region Internals

  /// <summary>
  /// Start generation from scratch.
  /// </summary>
  /// <param name="runKind">Run kind.</param>
  /// <param name="props">Properties used in config generation.</param>
  /// <param name="overrides">Configuration fields forced over the generated configuration.</param>
  /// <returns>True if start succeeded, otherwise false.</returns>
  private bool StartGen(EnRunKind runKind, PropMain props, LevelGenConfigOverrides overrides)
  {
    if (Catalog is not { } catalog)
    {
      StartProblem = "The theme catalog can't be used.";
      Log.Error("LevelGen: Could not start generation - the theme catalog can't be used.");
      return false;
    }

    CnfLevelGeneration config;
    bool started;
    try
    {
      // Config generation validates the properties, so it belongs inside the try as well.
      config = GenerateConfig(props, overrides, catalog);
      started = _levelGenSession.Start(runKind, config, catalog, props: props);
    }
    catch (Exception exception)
    {
      // Invalid properties or config: no run was claimed, so the button can be enabled again immediately.
      StartProblem = ProblemOf(exception);
      Log.Error($"LevelGen: Could not start generation - {exception}");
      return false;
    }

    if (!started)
    {
      // Another run already holds the claim, or the worker thread failed to launch.
      Log.Warning("LevelGen: Generation was not started; a run is already in flight or the worker failed to launch.");
    }
    else
    {
      _runInputs = new LevelGenRunInputs(props, config);
      DropImported(); // the run replaces it
    }
    return started;
  }

  /// <summary>
  /// Resume generation from paused state.
  /// </summary>
  /// <param name="runKind">Run kind.</param>
  /// <returns>True if resume succeeded, otherwise false.</returns>
  private bool ResumeGen(EnRunKind runKind)
  {
    bool resumed;
    try
    {
      resumed = _levelGenSession.Resume(runKind);
    }
    catch (Exception exception)
    {
      // Resume refused by the session: no run was claimed, so the button can be enabled again immediately.
      StartProblem = ProblemOf(exception);
      Log.Error($"LevelGen: Could not resume generation - {exception}");
      return false;
    }

    if (!resumed)
    {
      // A run that failed to launch stays paused and its status holds the reason; otherwise another run already
      // holds the claim.
      GenerationStatus status = _levelGenSession.Status();
      if (status is { Result: EnGenResult.Paused, Error: { } error })
      {
        StartProblem = ProblemOf(error);
        Log.Error($"LevelGen: Could not resume generation, it stays paused - {error}");
      }
      else
      {
        Log.Warning("LevelGen: Generation was not resumed.");
      }
    }
    else
    {
      DropImported(); // from now on the world is no longer the one in the file
    }
    return resumed;
  }

  /// <summary>
  /// Tells the user why a run was refused.
  /// </summary>
  /// <param name="exception">What the library threw or reported.</param>
  /// <returns>Its message, without the name of a parameter in our code, which .NET adds at the end.</returns>
  private static string ProblemOf(Exception exception) =>
    exception is ArgumentException ? exception.Message.Split(" (Parameter ")[0] : exception.Message;

  /// <summary>
  /// Forgets the imported map.
  /// </summary>
  private void DropImported()
  {
    _imported = null;
    _importedStatus = null;
  }

  /// <summary>
  /// Generate config from properties, then apply the overrides.
  /// </summary>
  /// <param name="props">Properties used in config generation.</param>
  /// <param name="overrides">Configuration fields forced over the generated configuration.</param>
  /// <param name="catalog">Theme catalog of the run.</param>
  /// <returns>Config for level generation.</returns>
  private static CnfLevelGeneration GenerateConfig(PropMain props, LevelGenConfigOverrides overrides, ThmCatalog catalog)
  {
    CnfLevelGeneration config = LevelGenConfig.Execute(props, catalog);
    return overrides.Apply(config);
  }

  #endregion
}
