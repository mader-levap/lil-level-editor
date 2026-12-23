using System;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Options.Data;
using Stride.Core;

namespace LostInLimbo.LevelEditor.Services.FrameRate;

/// <summary>
/// Applies the frame rate options (<see cref="DatGraphicsOptions.FpsCap"/>, <see cref="DatGraphicsOptions.LimitOnDefocus"/>,
/// <see cref="DatGraphicsOptions.VSync"/>) to Stride's own limiters, at once and whenever options are applied.
/// </summary>
/// <remarks>Game thread only. While it exists, Windows' timer is set to its precise mode (<see cref="PreciseSystemTimer"/>).</remarks>
public sealed class FrameRateLimiter : IDisposable
{
  /// <summary>Frames per second while the window has no focus (if limited) or is minimized (always).</summary>
  public const int BackgroundFpsCap = 15;

  /// <summary>Options service whose changes are applied.</summary>
  private readonly IOptionsService _options;

  /// <summary>Limits the frame rate of the window in use.</summary>
  private readonly ThreadThrottler _foreground;

  /// <summary>Sets whether a window without focus is limited like a minimized one.</summary>
  private readonly Action<bool> _setLimitOnDefocus;

  /// <summary>Sets whether each frame waits for the monitor.</summary>
  private readonly Action<bool> _setVSync;

  /// <summary>Makes the limiters' waiting precise.</summary>
  private readonly PreciseSystemTimer _timer;

  /// <summary>
  /// Creates the limiter, applies the given options and starts following the options service.
  /// </summary>
  /// <param name="options">Options service whose changes are applied.</param>
  /// <param name="savedGraphics">Graphics options to start with, saved by the last session.</param>
  /// <param name="foreground">Limits the window in use (<c>GameBase.WindowMinimumUpdateRate</c>).</param>
  /// <param name="background">Limits a minimized window (<c>GameBase.MinimizedMinimumUpdateRate</c>).</param>
  /// <param name="setLimitOnDefocus">
  /// Sets whether a window without focus is limited like a minimized one (<c>GameBase.TreatNotFocusedLikeMinimized</c>).
  /// </param>
  /// <param name="setVSync">Sets whether each frame waits for the monitor.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public FrameRateLimiter(
    IOptionsService options,
    DatGraphicsOptions savedGraphics,
    ThreadThrottler foreground,
    ThreadThrottler background,
    Action<bool> setLimitOnDefocus,
    Action<bool> setVSync)
  {
    ArgumentNullException.ThrowIfNull(savedGraphics);
    ArgumentNullException.ThrowIfNull(background);
    _options = options ?? throw new ArgumentNullException(nameof(options));
    _foreground = foreground ?? throw new ArgumentNullException(nameof(foreground));
    _setLimitOnDefocus = setLimitOnDefocus ?? throw new ArgumentNullException(nameof(setLimitOnDefocus));
    _setVSync = setVSync ?? throw new ArgumentNullException(nameof(setVSync));

    background.SetMaxFrequency(BackgroundFpsCap);
    Apply(savedGraphics);
    _timer = new PreciseSystemTimer();
    options.Changed += OnOptionsChanged;
  }

  /// <summary>
  /// Stops following the options and gives the precise timer back.
  /// </summary>
  public void Dispose()
  {
    _options.Changed -= OnOptionsChanged;
    _timer.Dispose();
  }

  /// <summary>
  /// Applies changed options.
  /// </summary>
  /// <param name="sender">Options service.</param>
  /// <param name="options">Applied options.</param>
  private void OnOptionsChanged(object? sender, DatOptions options) => Apply(options.Graphics);

  /// <summary>
  /// Applies the frame rate options.
  /// </summary>
  /// <param name="graphics">Graphics options.</param>
  private void Apply(DatGraphicsOptions graphics)
  {
    if (graphics.FpsCap == DatGraphicsOptions.NoFpsCap) _foreground.MinimumElapsedTime = TimeSpan.Zero;
    else _foreground.SetMaxFrequency(graphics.FpsCap);
    _setLimitOnDefocus(graphics.LimitOnDefocus);
    _setVSync(graphics.VSync);
  }
}
