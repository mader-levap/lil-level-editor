using System;

namespace LostInLimbo.LevelEditor.Services.Options.Data;

/// <summary>
/// Graphics options (Options panel, Graphics tab): window mode and windowed size.
/// </summary>
/// <remarks>
/// Init properties with defaults (not a positional record), so a member missing from the settings file keeps its
/// default. Whether the windowed size fits the monitor is checked when it is applied, because that needs the engine.
/// </remarks>
public sealed record DatGraphicsOptions
{
  /// <summary>Smallest allowed windowed width, in pixels; smaller sizes are not offered.</summary>
  public const int MinWindowWidth = 1024;

  /// <summary>Smallest allowed windowed height, in pixels (720, not 768, so 1280×720 stays offered).</summary>
  public const int MinWindowHeight = 720;

  /// <summary>Largest allowed windowed width or height, in pixels (Direct3D's largest texture size).</summary>
  public const int MaxWindowSize = 16384;

  /// <summary>Default windowed width, in pixels; matches the GameSettings asset.</summary>
  public const int DefaultWindowedWidth = 1920;

  /// <summary>Default windowed height, in pixels; matches the GameSettings asset.</summary>
  public const int DefaultWindowedHeight = 1080;

  /// <summary>Default graphics options.</summary>
  public static DatGraphicsOptions Default { get; } = new();

  /// <summary>How the window is shown.</summary>
  public EnWindowMode WindowMode { get; init; } = EnWindowMode.Windowed;

  /// <summary>Client width of the window in <see cref="EnWindowMode.Windowed"/> mode, in pixels.</summary>
  public int WindowedWidth { get; init; } = DefaultWindowedWidth;

  /// <summary>Client height of the window in <see cref="EnWindowMode.Windowed"/> mode, in pixels.</summary>
  public int WindowedHeight { get; init; } = DefaultWindowedHeight;

  /// <summary>
  /// Returns a copy with every value in its allowed range: an unknown window mode becomes
  /// <see cref="EnWindowMode.Windowed"/>, sizes are clamped.
  /// </summary>
  /// <returns>Valid options.</returns>
  public DatGraphicsOptions Sanitized() => this with
  {
    WindowMode = Enum.IsDefined(WindowMode) ? WindowMode : EnWindowMode.Windowed,
    WindowedWidth = Math.Clamp(WindowedWidth, MinWindowWidth, MaxWindowSize),
    WindowedHeight = Math.Clamp(WindowedHeight, MinWindowHeight, MaxWindowSize),
  };
}
