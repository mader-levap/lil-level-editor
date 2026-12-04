using System;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal;

/// <summary>
/// Drives <see cref="ILevelRealService"/> from the scene: a service does not tick on its own.
/// Add it to one entity of the main scene in Game Studio.
/// </summary>
/// <remarks>
/// Rebuilds the whole level whenever generation publishes a new world (see
/// <see cref="ILevelRealService.Sync"/>). Loop generation waits for it (see
/// <see cref="ILevelRealService.IsInSync"/>), so without this script in the scene a loop stalls.
/// Phase E6 replaces whole rebuilds with chunk redraws and the run-id rules.
/// </remarks>
public sealed class LevelRealScript : SyncScript
{
  /// <summary>Level realization service, resolved in <see cref="Start"/>.</summary>
  private ILevelRealService _levelReal = default!;

  /// <summary>
  /// Resolves the service.
  /// </summary>
  /// <exception cref="InvalidOperationException">The service is not registered.</exception>
  public override void Start()
  {
    _levelReal = Game.Services.GetService<ILevelRealService>()
      ?? throw new InvalidOperationException("ILevelRealService was not registered.");
  }

  /// <inheritdoc />
  public override void Update()
  {
    _levelReal.Sync();
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    // Script removed or app closing: take down everything spawned.
    _levelReal?.Clear();
  }
}
