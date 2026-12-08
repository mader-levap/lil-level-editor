using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// Options panel tab "Controls": edits <see cref="DatOptions.Controls"/> (mouse sensitivity).
/// </summary>
public sealed class GumControlsOptionsTab : IOptionsTab
{
  /// <summary>Vertical spacing between rows and sections, in pixels.</summary>
  private const float RowSpacing = 6;

  /// <summary>Left indent of section headers relative to the option rows, in pixels, so headers do not line up with option labels.</summary>
  private const float SectionHeaderIndent = 16;

  /// <summary>Horizontal sensitivity slider; null until <see cref="Build"/>.</summary>
  private GumOptionSliderRow? _mouseSensitivityX;

  /// <summary>Vertical sensitivity slider; null until <see cref="Build"/>.</summary>
  private GumOptionSliderRow? _mouseSensitivityY;

  /// <inheritdoc />
  public string Header => "Controls";

  /// <inheritdoc />
  public FrameworkElement Build()
  {
    var content = new StackPanel
    {
      Orientation = Orientation.Vertical,
      Spacing = RowSpacing,
    };

    // Mouse section.
    Label mouseHeader = GumUiFactory.CreateSectionLabel("Mouse");
    mouseHeader.X = SectionHeaderIndent;
    content.AddChild(mouseHeader);

    _mouseSensitivityX = CreateMouseSensitivityRow("Mouse sensitivity X");
    content.AddChild(_mouseSensitivityX.Root);

    _mouseSensitivityY = CreateMouseSensitivityRow("Mouse sensitivity Y");
    content.AddChild(_mouseSensitivityY.Root);

    return content;
  }

  /// <inheritdoc />
  public void Load(DatOptions options)
  {
    DatControlsOptions controls = options.Controls;
    if (_mouseSensitivityX != null) _mouseSensitivityX.Value = controls.MouseSensitivityX;
    if (_mouseSensitivityY != null) _mouseSensitivityY.Value = controls.MouseSensitivityY;
  }

  /// <inheritdoc />
  public DatOptions Store(DatOptions options)
  {
    DatControlsOptions controls = options.Controls;
    return options with
    {
      Controls = controls with
      {
        MouseSensitivityX = _mouseSensitivityX?.Value ?? controls.MouseSensitivityX,
        MouseSensitivityY = _mouseSensitivityY?.Value ?? controls.MouseSensitivityY,
      },
    };
  }

  /// <inheritdoc />
  public void ReleaseInput()
  {
    _mouseSensitivityX?.ReleaseInput();
    _mouseSensitivityY?.ReleaseInput();
  }

  /// <summary>
  /// Creates a mouse sensitivity slider row with the range and step of <see cref="DatControlsOptions"/>.
  /// </summary>
  /// <param name="labelText">Row label.</param>
  /// <returns>Slider row.</returns>
  private static GumOptionSliderRow CreateMouseSensitivityRow(string labelText) => new(
    labelText,
    DatControlsOptions.MinMouseSensitivity,
    DatControlsOptions.MaxMouseSensitivity,
    DatControlsOptions.MouseSensitivityStep);
}
