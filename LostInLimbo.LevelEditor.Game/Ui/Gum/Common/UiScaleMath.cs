using System;
using System.Globalization;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Ui.Gum.Common;

/// <summary>
/// Engine-free rules of the UI scale option: which Gum zoom to use and how the choices are labeled.
/// </summary>
public static class UiScaleMath
{
  /// <summary>Smallest Gum canvas (window size divided by the zoom) the UI is allowed to shrink to, in canvas units.</summary>
  public static readonly WindowSize MinCanvasSize = new(960, 540);

  /// <summary>Smallest scale that can be requested: a smaller percentage, or a smaller display scale for Auto, counts as this.</summary>
  private const float MinAutoScale = 1f;


  /// <summary>Percent per unit of scale.</summary>
  private const float PercentPerUnit = 100f;

  /// <summary>Largest zoom, from <see cref="DatGraphicsOptions.MaxUiScalePercent"/>.</summary>
  private const float MaxZoom = DatGraphicsOptions.MaxUiScalePercent / PercentPerUnit;

  /// <summary>
  /// Computes the Gum zoom: the chosen percentage, or Windows' display scale for Auto, at most
  /// <see cref="DatGraphicsOptions.MaxUiScalePercent"/>, limited so the canvas stays at least <see cref="MinCanvasSize"/>,
  /// and never below 1.
  /// </summary>
  /// <param name="optionPercent">UI scale option (<see cref="DatGraphicsOptions.UiScalePercent"/>).</param>
  /// <param name="displayScale">Windows' display scale of the window's monitor (1 = 100 %).</param>
  /// <param name="window">Window client size.</param>
  /// <returns>Zoom (1 = no scaling).</returns>
  public static float Effective(int optionPercent, float displayScale, WindowSize window)
  {
    float requested = optionPercent == DatGraphicsOptions.AutoUiScale
      ? AutoScale(displayScale)
      : Math.Clamp(optionPercent / PercentPerUnit, MinAutoScale, MaxZoom);

    float limit = Math.Min(window.Width / (float)MinCanvasSize.Width, window.Height / (float)MinCanvasSize.Height);
    return Math.Max(1f, Math.Min(requested, limit));
  }

  /// <summary>
  /// Text of a UI scale choice: "Auto (150%)" with the current display scale, or "125%".
  /// </summary>
  /// <param name="optionPercent">UI scale choice.</param>
  /// <param name="displayScale">Windows' display scale of the window's monitor (1 = 100 %).</param>
  /// <returns>Label text.</returns>
  public static string Label(int optionPercent, float displayScale) => optionPercent == DatGraphicsOptions.AutoUiScale
    ? $"Auto ({Percent(AutoScale(displayScale) * PercentPerUnit)})"
    : Percent(optionPercent);

  /// <summary>
  /// Gets the scale the Auto option requests: the display scale, 1 when it is not finite, clamped to the supported
  /// range.
  /// </summary>
  /// <param name="displayScale">Display scale reported by the system.</param>
  /// <returns>Requested scale.</returns>
  private static float AutoScale(float displayScale) =>
    Math.Clamp(float.IsFinite(displayScale) ? displayScale : MinAutoScale, MinAutoScale, MaxZoom);

  /// <summary>
  /// Formats a percentage without decimals.
  /// </summary>
  /// <param name="percent">Percentage.</param>
  /// <returns>Text such as "150%".</returns>
  private static string Percent(float percent) =>
    MathF.Round(percent).ToString("0", CultureInfo.InvariantCulture) + "%";
}
