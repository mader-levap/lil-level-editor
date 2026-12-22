using System;
using System.Linq;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// Interface for level generation service.
/// </summary>
public interface ILevelGenService
{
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
  /// Try to discard a non-running session (typically a paused one, which can't be cancelled),
  /// returning to the never-ran state. Never blocks.
  /// </summary>
  /// <returns>True if the session was cleared, otherwise false (for example, while running).</returns>
  bool Clear();

  /// <summary>
  /// Try to show a map read from a file instead of the generated one. Discards the current world, also that of a paused
  /// run. Never blocks.
  /// </summary>
  /// <param name="map">Map to show; its world must not be changed afterwards.</param>
  /// <returns>True if the map is now the current world, otherwise false (while running).</returns>
  /// <remarks>The map stays until a run starts, another map is imported or <see cref="Clear"/> succeeds.</remarks>
  bool Import(ImportedMap map);

  /// <summary>
  /// Get the imported map.
  /// </summary>
  /// <returns>Map whose world <see cref="World"/> returns, or null if the world does not come from a file.</returns>
  ImportedMap? Imported();

  /// <summary>
  /// Get status of generation.
  /// </summary>
  /// <returns>
  /// Status of generation. For an imported map: <see cref="EnGenResult.ValidationError"/> if its issues contain an
  /// error, otherwise <see cref="EnGenResult.Finished"/>, with seed 0 and no elapsed time (the file holds neither).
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
  /// when the run was started from scratch (a resumed run keeps them).
  /// </summary>
  /// <returns>Run inputs, or null if no run was started (or the session was cleared).</returns>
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

  /// <summary>Properties and configuration of the run last started from scratch; null before the first run and after <see cref="Clear"/>.</summary>
  private LevelGenRunInputs? _runInputs;

  /// <summary>Imported map shown instead of the session's world; null when there is none. The session is idle meanwhile.</summary>
  private ImportedMap? _imported;

  /// <summary>Status reported for <see cref="_imported"/>; one instance per import.</summary>
  private GenerationStatus _importedStatus = GenerationStatus.Default;

  /// <summary>World returned by the last <see cref="World"/> call that copied it; shared by all callers.</summary>
  private LilWorld? _cachedWorld;

  /// <summary>Status observed when <see cref="_cachedWorld"/> was copied (compared by reference); null before the first copy.</summary>
  private GenerationStatus? _cachedWorldStatus;

  /// <summary><see cref="CommandVersion"/> observed when <see cref="_cachedWorld"/> was copied.</summary>
  private long _cachedWorldVersion;

  /// <inheritdoc />
  public long CommandVersion { get; private set; }

  #region Commands

  /// <inheritdoc />
  public bool Start(PropMain props, LevelGenConfigOverrides? overrides = null)
  {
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
    if (status.Result == EnGenResult.Running) return false; // running runs are cancelled, not cleared

    // Zero timeout: never wait. A non-running session has no run in flight, so it clears at once.
    bool cleared = _levelGenSession.Clear(TimeSpan.Zero);
    if (cleared)
    {
      _runInputs = null;
      _imported = null;
      CommandVersion++;
    }
    return cleared;
  }

  /// <inheritdoc />
  public bool Import(ImportedMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (_levelGenSession.Status().Result == EnGenResult.Running) return false; // the run would publish over the map
    if (!_levelGenSession.Clear(TimeSpan.Zero)) return false;

    _runInputs = null;
    _imported = map;
    _importedStatus = new GenerationStatus
    {
      Result = map.Issues.Any(issue => issue.IsError) ? EnGenResult.ValidationError : EnGenResult.Finished,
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
    return _imported == null ? _levelGenSession.Status() : _importedStatus;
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
    if (_imported != null) return _imported.World;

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
    CnfLevelGeneration config;
    bool started;
    try
    {
      // Config generation validates the properties, so it belongs inside the try as well.
      config = GenerateConfig(props, overrides);
      started = _levelGenSession.Start(runKind, config);
    }
    catch (Exception exception)
    {
      // Invalid properties or config: no run was claimed, so the button can be enabled again immediately.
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
      _imported = null; // the run replaces it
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
      Log.Error($"LevelGen: Could not resume generation - {exception}");
      return false;
    }

    if (!resumed)
    {
      // A run that failed to launch stays paused and its status holds the reason; otherwise another run already
      // holds the claim.
      GenerationStatus status = _levelGenSession.Status();
      if (status is { Result: EnGenResult.Paused, Error: { } error })
        Log.Error($"LevelGen: Could not resume generation, it stays paused - {error}");
      else
        Log.Warning("LevelGen: Generation was not resumed.");
    }
    return resumed;
  }

  /// <summary>
  /// Generate config from properties, then apply the overrides.
  /// </summary>
  /// <param name="props">Properties used in config generation.</param>
  /// <param name="overrides">Configuration fields forced over the generated configuration.</param>
  /// <returns>Config for level generation.</returns>
  private static CnfLevelGeneration GenerateConfig(PropMain props, LevelGenConfigOverrides overrides)
  {
    CnfLevelGeneration config = LevelGenConfig.Execute(props);
    return overrides.Apply(config);
  }

  #endregion
}
