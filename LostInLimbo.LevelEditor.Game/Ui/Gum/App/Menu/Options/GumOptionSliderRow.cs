using System;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// One option row: a label, a slider and the slider's current value on its right. Values snap to
/// the step (see <see cref="OptionSliderMath"/>).
/// </summary>
public sealed class GumOptionSliderRow
{
  /// <summary>Width of the row's label column, in pixels.</summary>
  public const float LabelWidth = 180;

  /// <summary>Width of the slider, in pixels.</summary>
  private const float SliderWidth = 220;

  /// <summary>Width reserved for the value label, in pixels.</summary>
  private const float ValueLabelWidth = 48;

  /// <summary>Gap between the slider and the value label, in pixels.</summary>
  private const float ValueGap = 8;

  /// <summary>
  /// Gum's <c>LargeChange</c>, in steps. Clicks on the track do not use it: they set the value under the pointer.
  /// </summary>
  private const float LargeStepFactor = 5;

  /// <summary>Lowest value.</summary>
  private readonly float _minimum;

  /// <summary>Highest value.</summary>
  private readonly float _maximum;

  /// <summary>Step the value snaps to.</summary>
  private readonly float _step;

  /// <summary>Slider.</summary>
  private readonly Slider _slider;

  /// <summary>Label showing the current value.</summary>
  private readonly Label _valueLabel;

  /// <summary>
  /// Creates the row and its visuals.
  /// </summary>
  /// <param name="labelText">Text of the row's label.</param>
  /// <param name="minimum">Lowest value.</param>
  /// <param name="maximum">Highest value; not below <paramref name="minimum"/>.</param>
  /// <param name="step">Step the value snaps to; positive.</param>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="ArgumentNullException"><paramref name="labelText"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The range or step is invalid.</exception>
  public GumOptionSliderRow(string labelText, float minimum, float maximum, float step)
  {
    ArgumentNullException.ThrowIfNull(labelText);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(step);
    ArgumentOutOfRangeException.ThrowIfLessThan(maximum, minimum);
    _minimum = minimum;
    _maximum = maximum;
    _step = step;

    _slider = new Slider
    {
      Minimum = minimum,
      Maximum = maximum,
      // A click on the track sets the value where the mouse is; Gum's default steps by LargeChange.
      IsMoveToPointEnabled = true,
      IsSnapToTickEnabled = true,
      TicksFrequency = step,
      SmallChange = step,
      LargeChange = step * LargeStepFactor,
      Width = SliderWidth,
      WidthUnits = DimensionUnitType.Absolute,
    };
    _slider.Anchor(Anchor.CenterVertically);
    _slider.ValueChanged += (_, _) =>
    {
      ShowValue();
      ValueChanged?.Invoke(this, EventArgs.Empty);
    };

    _valueLabel = GumUiFactory.CreateLabel(string.Empty, EditorTheme.Palette.TextPrimary);
    _valueLabel.Width = ValueLabelWidth;
    _valueLabel.WidthUnits = DimensionUnitType.Absolute;
    _valueLabel.Anchor(Anchor.CenterVertically);

    var control = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      Spacing = ValueGap,
    };
    control.AddChild(_slider);
    control.AddChild(_valueLabel);

    Root = GumUiFactory.CreateFormRow(labelText, control, LabelWidth);
    ShowValue();
  }

  /// <summary>Raised when the value changed, by the user or by setting <see cref="Value"/>.</summary>
  public event EventHandler? ValueChanged;

  /// <summary>Root of the row; add it to a parent.</summary>
  public StackPanel Root { get; }

  /// <summary>Current value, snapped to the step. Setting it moves the slider and updates the value label.</summary>
  public float Value
  {
    get => OptionSliderMath.Snap(_slider.Value, _minimum, _maximum, _step);
    set
    {
      _slider.Value = OptionSliderMath.Snap(value, _minimum, _maximum, _step);
      ShowValue(); // also when the value did not change (no ValueChanged)
    }
  }

  /// <summary>
  /// Releases keyboard focus held by the slider.
  /// </summary>
  public void ReleaseInput()
  {
    _slider.IsFocused = false;
  }

  /// <summary>
  /// Shows the current value in the value label.
  /// </summary>
  private void ShowValue()
  {
    _valueLabel.Text = OptionSliderMath.Format(Value);
  }
}
