using Gum;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Ui.Gum.Common;

/// <summary>
/// Applies the UI scale option to Gum: zooms the whole UI by the chosen percentage, or by Windows' display scale for
/// Auto, through Gum's expand-to-window mode (canvas = window size ÷ zoom, everything drawn × zoom). Checks every frame
/// and calls Gum only when the zoom changes (option applied, window moved to a monitor with another display scale,
/// window resized).
/// </summary>
public sealed class GumUiScaler
{
  /// <summary>Options in effect (UI scale option).</summary>
  private readonly IOptionsService _options;

  /// <summary>Window service (display scale of the window's monitor).</summary>
  private readonly IWindowService _window;

  /// <summary>Zoom last handed to Gum; null before the first call.</summary>
  private float? _appliedZoom;

  /// <summary>
  /// Creates the scaler.
  /// </summary>
  /// <param name="options">Options in effect.</param>
  /// <param name="window">Window service.</param>
  public GumUiScaler(IOptionsService options, IWindowService window)
  {
    _options = options;
    _window = window;
  }

  /// <summary>Zoom in effect (1 = no scaling); 1 before the first update.</summary>
  public float Zoom => _appliedZoom ?? 1f;

  /// <summary>
  /// Recomputes the zoom and hands it to Gum when it changed. Cheap; call every frame after Gum is initialized.
  /// </summary>
  /// <param name="clientSize">Window client size in pixels.</param>
  public void Update(WindowSize clientSize)
  {
    if (clientSize.Width <= 0 || clientSize.Height <= 0) return; // minimized

    float zoom = UiScaleMath.Effective(_options.Current.Graphics.UiScalePercent, _window.DisplayScale, clientSize);
    if (_appliedZoom == zoom) return;

    _appliedZoom = zoom;
    GumService.Default.EnableExpandToWindow(zoom);
  }
}
