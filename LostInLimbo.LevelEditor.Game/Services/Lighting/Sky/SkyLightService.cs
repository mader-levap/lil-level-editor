using System;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelEditor.Services.Lighting.Sky;

/// <summary>
/// Lets the sky's light into the shown level through its windows and doors only.
/// </summary>
public interface ISkyLightService
{
  /// <summary>
  /// Starts to calculate the light of a level. Until it is there, the light so far stays.
  /// </summary>
  /// <param name="map">Map of the level; nothing may change it anymore.</param>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  void Show(LilMap map);

  /// <summary>
  /// Forgets the level: the sky's light reaches everything.
  /// </summary>
  void Clear();

  /// <summary>
  /// Uses the light that was calculated in the meantime, if any. Call it every frame; it never waits.
  /// </summary>
  void Update();
}

/// <summary>
/// Default <see cref="ISkyLightService"/>: calculates on a pool thread and hands the result to the <see cref="SkyLightRenderer"/>.
/// </summary>
/// <param name="setLight">Hands the light to what draws it; null for free sky everywhere.</param>
/// <param name="calculation">Calculates the light.</param>
/// <remarks>Game thread only.</remarks>
public sealed class SkyLightService(Action<LilSkyLight?> setLight, SkyLightCalculation calculation) : GameServiceBase, ISkyLightService
{
  /// <summary>Hands the light to what draws it.</summary>
  private readonly Action<LilSkyLight?> _setLight = setLight ?? throw new ArgumentNullException(nameof(setLight));

  /// <summary>Calculates the light.</summary>
  private readonly SkyLightCalculation _calculation = calculation ?? throw new ArgumentNullException(nameof(calculation));

  /// <inheritdoc />
  public void Show(LilMap map) => _calculation.Start(map);

  /// <inheritdoc />
  public void Clear()
  {
    _calculation.Cancel();
    _setLight(null);
  }

  /// <inheritdoc />
  public void Update()
  {
    if (_calculation.TryTake() is not { } result) return;
    if (result.Problem != null) Log.Warning($"The sky's light reaches every room, whether it has windows or not: {result.Problem}.");
    _setLight(result.Light);
  }
}
