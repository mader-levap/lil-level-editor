using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.Lighting.Sky;

/// <summary>
/// What a calculation found.
/// </summary>
/// <param name="Light">The light; null when there is none, for the reason in <paramref name="Problem"/>, if any.</param>
/// <param name="Problem">Why it couldn't be calculated; null when nothing is wrong.</param>
public sealed record SkyLightResult(LilSkyLight? Light, string? Problem = null);

/// <summary>
/// Calculates how much of the sky's light reaches each place of a level, on a pool thread. Only the level given last counts.
/// Engine-free. Use it from one thread.
/// </summary>
/// <param name="run">Runs work somewhere else; null for the thread pool.</param>
public sealed class SkyLightCalculation(Func<Func<SkyLightResult>, Task<SkyLightResult>>? run = null)
{
  /// <summary>Most cells within the bounds of a level: 32 MB of values.</summary>
  public const long MaxCells = 4_000_000;

  /// <summary>Most cells along one axis: a texture has at most 2048 values there, and each cell has two.</summary>
  public const int MaxCellsPerAxis = 1024;

  /// <summary>Runs the work.</summary>
  private readonly Func<Func<SkyLightResult>, Task<SkyLightResult>> _run = run ?? (work => Task.Run(work));

  /// <summary>Stops the calculation that is going on; null when none is.</summary>
  private CancellationTokenSource? _stop;

  /// <summary>The calculation that is going on; null when none is, or its result was taken.</summary>
  private Task<SkyLightResult>? _running;

  /// <summary>
  /// Starts with a level; one that isn't finished yet is given up.
  /// </summary>
  /// <param name="map">Map of the level. It is read on another thread, so nothing may change it.</param>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public void Start(LilMap map)
  {
    ArgumentNullException.ThrowIfNull(map);
    Cancel();
    // Never disposed: the work may still read its token, and a source without timers holds nothing that needs releasing.
    _stop = new CancellationTokenSource();
    CancellationToken token = _stop.Token;
    _running = _run(() => Calculate(map, token));
  }

  /// <summary>
  /// Gives up the calculation that is going on, if any.
  /// </summary>
  public void Cancel()
  {
    _stop?.Cancel();
    _stop = null;
    _running = null;
  }

  /// <summary>
  /// Takes the result once it is there. Never waits.
  /// </summary>
  /// <returns>The result; null when there is no new one.</returns>
  public SkyLightResult? TryTake()
  {
    if (_running is not { IsCompleted: true } done) return null;
    _stop = null;
    _running = null;
    return done.GetAwaiter().GetResult();
  }

  /// <summary>
  /// Calculates the light of a level: that of its first space, as all levels have only one so far.
  /// </summary>
  /// <param name="map">Map of the level.</param>
  /// <param name="cancellationToken">Stops the calculation.</param>
  /// <returns>The light, or why there is none. When stopped, neither.</returns>
  public static SkyLightResult Calculate(LilMap map, CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (map.Spaces.FirstOrDefault(space => !space.Removed) is not { } space) return new SkyLightResult(null);
    return Calculate(map, space, cancellationToken);
  }

  /// <summary>
  /// Calculates the light of one space.
  /// </summary>
  /// <param name="map">Map of the level.</param>
  /// <param name="space">One of its spaces, not removed.</param>
  /// <param name="cancellationToken">Stops the calculation.</param>
  /// <returns>The light, or why there is none. When stopped, neither.</returns>
  public static SkyLightResult Calculate(LilMap map, LilSpace space, CancellationToken cancellationToken = default)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(space);
    if (space.Bounds is { } bounds && TooLarge(bounds) is { } problem) return new SkyLightResult(null, problem);
    try
    {
      return new SkyLightResult(SkyLight.Calculate(map, space.Id, cancellationToken));
    }
    catch (OperationCanceledException)
    {
      return new SkyLightResult(null);
    }
    catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
    {
      // An imported map may be broken; it is shown nevertheless.
      return new SkyLightResult(null, exception.Message);
    }
  }

  /// <summary>
  /// Tells why a level is too large.
  /// </summary>
  /// <param name="bounds">Bounds of the level.</param>
  /// <returns>The reason; null when it isn't.</returns>
  private static string? TooLarge(LilBox bounds) =>
    Math.Max(bounds.Size.X, Math.Max(bounds.Size.Y, bounds.Size.Z)) > MaxCellsPerAxis || bounds.Volume > MaxCells
      ? $"the level is too large ({bounds.Size.X} x {bounds.Size.Y} x {bounds.Size.Z} cells; at most {MaxCells} cells, and {MaxCellsPerAxis} along each axis)"
      : null;
}
