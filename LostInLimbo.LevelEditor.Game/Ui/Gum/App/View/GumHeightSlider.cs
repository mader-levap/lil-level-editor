using System;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;
using LostInLimbo.LevelEditor.Ui.Gum.Components.VerticalSlider;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Slider at the right edge that hides everything of the level above a height, in cells (see <see cref="HeightSliderModel"/>).
/// </summary>
public sealed class GumHeightSlider
{
  /// <summary>Space around the slider, pixels.</summary>
  private const float Margin = 5;

  /// <summary>When it is there, its positions and what they mean.</summary>
  private readonly HeightSliderModel _model;

  /// <summary>Slider.</summary>
  private readonly GumVerticalSlider _slider;

  /// <summary>Strip at the right edge that the slider may fill; null until built.</summary>
  private ContainerRuntime? _strip;

  /// <summary>
  /// Creates the slider. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="model">What it shows and changes.</param>
  /// <exception cref="ArgumentNullException"><paramref name="model"/> is null.</exception>
  public GumHeightSlider(HeightSliderModel model)
  {
    _model = model ?? throw new ArgumentNullException(nameof(model));
    _slider = new GumVerticalSlider(model.TextOf, model.MoveTo);
  }

  /// <summary>
  /// Builds the hidden slider and adds it to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">Already built.</exception>
  public void Build()
  {
    if (_strip != null) throw new InvalidOperationException("The height slider was already built.");

    // Without events, so that only the slider itself keeps the pointer from the camera.
    var strip = new ContainerRuntime { HasEvents = false };
    strip.Anchor(Anchor.TopRight);
    strip.X = -Margin;
    strip.Y = GumAppBar.Height + Margin;
    strip.Width = GumVerticalSlider.Width;
    strip.WidthUnits = DimensionUnitType.Absolute;
    strip.Height = -(GumAppBar.Height + 2 * Margin);
    strip.HeightUnits = DimensionUnitType.RelativeToParent;

    // Hidden on its own: machinima playback hides and shows the strip.
    ContainerRuntime slider = _slider.Build();
    slider.Anchor(Anchor.Center);
    slider.Visible = false;
    strip.AddChild(slider);
    strip.AddToRoot();
    _strip = strip;
  }

  /// <summary>
  /// Follows the level and handles the pointer. Call every frame; cheap while nothing changes.
  /// </summary>
  public void Update()
  {
    if (_strip == null || _slider.Root == null) return;
    bool isVisible = _model.IsVisible;
    if (isVisible) _slider.Update(_model.Minimum, _model.Maximum, _model.Value, _strip.AbsoluteHeight);
    else _slider.Release();
    if (_slider.Root.Visible != isVisible) _slider.Root.Visible = isVisible;
  }
}
