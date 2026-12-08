using System;
using System.Collections.Generic;
using System.Linq;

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

  /// <summary>UI scale value meaning "follow Windows' display scale of the monitor the window is on".</summary>
  public const int AutoUiScale = 0;

  /// <summary>Largest UI scale, in percent: at 200 % the level information overlay's top panel overlaps its buttons.</summary>
  public const int MaxUiScalePercent = 175;

  /// <summary>UI scale values offered, in percent; <see cref="AutoUiScale"/> first, up to <see cref="MaxUiScalePercent"/>.</summary>
  public static IReadOnlyList<int> UiScaleChoices { get; } = [AutoUiScale, 100, 125, 150, MaxUiScalePercent];

  /// <summary>Default graphics options.</summary>
  public static DatGraphicsOptions Default { get; } = new();

  /// <summary>How the window is shown.</summary>
  public EnWindowMode WindowMode { get; init; } = EnWindowMode.Windowed;

  /// <summary>Client width of the window in <see cref="EnWindowMode.Windowed"/> mode, in pixels.</summary>
  public int WindowedWidth { get; init; } = DefaultWindowedWidth;

  /// <summary>Client height of the window in <see cref="EnWindowMode.Windowed"/> mode, in pixels.</summary>
  public int WindowedHeight { get; init; } = DefaultWindowedHeight;

  /// <summary>Scale of the user interface in percent, one of <see cref="UiScaleChoices"/>; <see cref="AutoUiScale"/> follows Windows.</summary>
  public int UiScalePercent { get; init; } = AutoUiScale;

  /// <summary>
  /// Returns a copy with every value in its allowed range: an unknown window mode becomes
  /// <see cref="EnWindowMode.Windowed"/>, sizes are clamped, and a UI scale that is not offered becomes the nearest
  /// offered one (zero or less: <see cref="AutoUiScale"/>).
  /// </summary>
  /// <returns>Valid options.</returns>
  public DatGraphicsOptions Sanitized() => this with
  {
    WindowMode = Enum.IsDefined(WindowMode) ? WindowMode : EnWindowMode.Windowed,
    WindowedWidth = Math.Clamp(WindowedWidth, MinWindowWidth, MaxWindowSize),
    WindowedHeight = Math.Clamp(WindowedHeight, MinWindowHeight, MaxWindowSize),
    UiScalePercent = SanitizeUiScale(UiScalePercent),
  };

  /// <summary>
  /// Brings a UI scale to an offered value.
  /// </summary>
  /// <param name="percent">Value to check.</param>
  /// <returns><paramref name="percent"/> when offered; <see cref="AutoUiScale"/> for zero or less; otherwise the nearest offered percentage.</returns>
  private static int SanitizeUiScale(int percent)
  {
    if (percent <= AutoUiScale) return AutoUiScale;
    if (UiScaleChoices.Contains(percent)) return percent;
    return UiScaleChoices.Where(choice => choice != AutoUiScale).MinBy(choice => Math.Abs(choice - percent));
  }
}
