using System;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal;

/// <summary>
/// Drives <see cref="ILevelRealService"/> from the scene: a service does not tick on its own.
/// Add it to one entity of the main scene in Game Studio.
/// </summary>
/// <remarks>
/// Phase E1: spawns the coordinate test on start. Later phases build the level from published worlds.
/// </remarks>
public sealed class LevelRealScript : SyncScript
{
  /// <summary>Level realization service, resolved in <see cref="Start"/>.</summary>
  private ILevelRealService _levelReal = default!;

  /// <summary>
  /// Resolves the service and spawns the coordinate test.
  /// </summary>
  /// <exception cref="InvalidOperationException">The service is not registered.</exception>
  public override void Start()
  {
    _levelReal = Game.Services.GetService<ILevelRealService>()
      ?? throw new InvalidOperationException("ILevelRealService was not registered.");
    _levelReal.SpawnCoordinateTest();
  }

  /// <inheritdoc />
  public override void Update()
  {
    // Nothing per frame yet; phase E6 polls for newly published worlds here.
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    // Script removed or app closing: take down everything spawned.
    _levelReal?.Clear();
  }
}
