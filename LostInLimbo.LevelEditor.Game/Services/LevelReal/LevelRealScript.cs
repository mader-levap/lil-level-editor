using System;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal;

/// <summary>
/// Drives <see cref="ILevelRealService"/> from the scene: a service does not tick on its own.
/// Add it to one entity of the main scene in Game Studio.
/// </summary>
/// <remarks>
/// Phase E2: rebuilds the whole level whenever generation publishes a new world (a Start finishes,
/// each Step). Phase E6 replaces this with chunk redraws and the run-id rules.
/// </remarks>
public sealed class LevelRealScript : SyncScript
{
  /// <summary>Level realization service, resolved in <see cref="Start"/>.</summary>
  private ILevelRealService _levelReal = default!;

  /// <summary>Level generation service, resolved in <see cref="Start"/>.</summary>
  private ILevelGenService _levelGen = default!;

  /// <summary>Generation result seen last frame; null before the first look.</summary>
  private EnGenResult? _seenResult;

  /// <summary>Run inputs seen last frame (compared by reference).</summary>
  private LevelGenRunInputs? _seenRunInputs;

  /// <summary>
  /// Resolves the services.
  /// </summary>
  /// <exception cref="InvalidOperationException">A service is not registered.</exception>
  public override void Start()
  {
    _levelReal = Game.Services.GetService<ILevelRealService>()
      ?? throw new InvalidOperationException("ILevelRealService was not registered.");
    _levelGen = Game.Services.GetService<ILevelGenService>()
      ?? throw new InvalidOperationException("ILevelGenService was not registered.");
  }

  /// <inheritdoc />
  public override void Update()
  {
    // Cheap check first: fetching the world deep-copies it.
    EnGenResult result = _levelGen.Status().Result;
    LevelGenRunInputs? runInputs = _levelGen.RunInputs();
    if (!PublishedWorldCheck.HasChanged(_seenResult, _seenRunInputs, result, runInputs)) return;

    _seenResult = result;
    _seenRunInputs = runInputs;

    // No world (running, cancelled, failed, pristine): keep what is shown.
    LilWorld? world = _levelGen.World();
    if (world != null) _levelReal.Rebuild(world);
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    // Script removed or app closing: take down everything spawned.
    _levelReal?.Clear();
  }
}
