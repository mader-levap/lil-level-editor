using System;
using System.Collections;
using System.Linq;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using Orientation = Gum.Forms.Controls.Orientation;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Dropdown that sets how damaged the level is shown: whether as the level says, and whether a test picture is shown instead; below a
/// line a slider each for wear, corruption, the sizes of the pattern and its unevenness, and what corruption looks like. Moving one of the
/// first two sliders ends following the level.
/// </summary>
public sealed class GumWearPanel : GumDropDownPanel
{
  /// <summary>Corner radius of the panel, in pixels.</summary>
  private const float PanelCornerRadius = 6;

  /// <summary>Space between the panel's edge and its content, in pixels.</summary>
  private const float PanelPadding = 10;

  /// <summary>Vertical space between rows, in pixels.</summary>
  private const float ItemSpacing = 6;

  /// <summary>Step of the sliders for wear and corruption.</summary>
  private const float Step = 0.01f;

  /// <summary>Step of the slider for the size of the pattern.</summary>
  private const float ScaleStep = 0.25f;

  /// <summary>Width of the combo boxes, in pixels.</summary>
  private const float ComboBoxWidth = 220;

  /// <summary>Names of the looks of corruption, in the order of the combo box.</summary>
  private static readonly string[] SetNames = [.. WearSets.Corruptions.Select(set => set.Name)];

  /// <summary>Choices of the test picture with their texts, in the order of the combo box.</summary>
  private static readonly (EnDebugUv Value, string Text)[] DebugUvs = [(EnDebugUv.None, "None"), (EnDebugUv.Wear, "Wear UV"), (EnDebugUv.Corruption, "Corruption UV")];

  /// <summary>Level realization that holds the values.</summary>
  private readonly ILevelRealService _levelReal;

  /// <summary>Combo box with the looks of corruption; null until built.</summary>
  private ComboBox? _set;

  /// <summary>Combo box for the test picture; null until built.</summary>
  private ComboBox? _debugUv;

  /// <summary>Box for following the level; null until built.</summary>
  private CheckBox? _fromLevel;

  /// <summary>Slider of wear; null until built.</summary>
  private GumOptionSliderRow? _wear;

  /// <summary>Slider of corruption; null until built.</summary>
  private GumOptionSliderRow? _corruption;

  /// <summary>Slider of the size of the pattern on walls; null until built.</summary>
  private GumOptionSliderRow? _wallScale;

  /// <summary>Slider of the size of the pattern on models; null until built.</summary>
  private GumOptionSliderRow? _modelScale;

  /// <summary>Slider of the unevenness; null until built.</summary>
  private GumOptionSliderRow? _unevenness;

  /// <summary>Values the controls show; null before the first time.</summary>
  private LevelWear? _shown;

  /// <summary>Whether the controls are being set from code, so that it isn't taken for the user.</summary>
  private bool _isShowing;

  /// <summary>
  /// Creates the panel. Call <see cref="GumDropDownPanel.Build"/> to create its visuals.
  /// </summary>
  /// <param name="levelReal">Level realization that holds the values.</param>
  /// <exception cref="ArgumentNullException"><paramref name="levelReal"/> is null.</exception>
  public GumWearPanel(ILevelRealService levelReal)
  {
    _levelReal = levelReal ?? throw new ArgumentNullException(nameof(levelReal));
  }

  /// <inheritdoc />
  protected override GraphicalUiElement CreateRoot()
  {
    ContainerRuntime card = GumUiFactory.CreateRoundedPanel(PanelCornerRadius, solid: true);
    card.Width = PanelPadding; // right padding added to the children's extent
    card.WidthUnits = DimensionUnitType.RelativeToChildren;
    card.Height = PanelPadding; // bottom padding added to the children's extent
    card.HeightUnits = DimensionUnitType.RelativeToChildren;

    var stack = new StackPanel
    {
      Orientation = Orientation.Vertical,
      X = PanelPadding,
      Y = PanelPadding,
      Spacing = ItemSpacing,
    };

    _fromLevel = new CheckBox { Text = "From level", Width = GumOptionSliderRow.LabelWidth };
    _fromLevel.Checked += (_, _) => Follow(true);
    _fromLevel.Unchecked += (_, _) => Follow(false);
    stack.AddChild(_fromLevel);
    _debugUv = AddComboBox(stack, "Debug UV", [.. DebugUvs.Select(choice => choice.Text)], index => _levelReal.Wear with { DebugUv = DebugUvs[index].Value });
    stack.AddChild(GumUiFactory.CreateHorizontalSeparator(EditorTheme.Palette.Separator, GumUiFactory.SeparatorThickness));
    _wear = AddSlider(stack, "Wear", 0.0f, 1.0f, Step, value => _levelReal.Wear with { Wear = value, IsFromLevel = false });
    _corruption = AddSlider(stack, "Corruption", 0.0f, 1.0f, Step, value => _levelReal.Wear with { Corruption = value, IsFromLevel = false });
    _unevenness = AddSlider(stack, "Unevenness", 0.0f, 1.0f, Step, value => _levelReal.Wear with { Unevenness = value });
    _wallScale = AddSlider(stack, "Pattern size: walls", LevelWear.MinPatternScale, LevelWear.MaxPatternScale, ScaleStep,
                           value => _levelReal.Wear with { WallPatternScale = value });
    _modelScale = AddSlider(stack, "Pattern size: models", LevelWear.MinPatternScale, LevelWear.MaxPatternScale, ScaleStep,
                            value => _levelReal.Wear with { ModelPatternScale = value });
    _set = AddComboBox(stack, "Corruption look", SetNames, index => _levelReal.Wear with { CorruptionSet = SetNames[index] });

    card.AddChild(stack.Visual);
    return card;
  }

  /// <inheritdoc />
  public override void Refresh()
  {
    LevelWear wear = _levelReal.Wear;
    if (_fromLevel == null || _wear == null || _corruption == null || _wallScale == null || _modelScale == null || _unevenness == null || _set == null ||
        _debugUv == null || wear == _shown) return;
    _shown = wear;
    _isShowing = true;
    _fromLevel.IsChecked = wear.IsFromLevel;
    _wear.Value = wear.Wear;
    _corruption.Value = wear.Corruption;
    _unevenness.Value = wear.Unevenness;
    _wallScale.Value = wear.WallPatternScale;
    _modelScale.Value = wear.ModelPatternScale;
    _set.SelectedIndex = Array.FindIndex(SetNames, name => string.Equals(name, wear.CorruptionSet, StringComparison.OrdinalIgnoreCase));
    _debugUv.SelectedIndex = Array.FindIndex(DebugUvs, choice => choice.Value == wear.DebugUv);
    _isShowing = false;
  }

  /// <inheritdoc />
  public override bool Contains(GraphicalUiElement? element) =>
    base.Contains(element) || IsInList(_set, element) || IsInList(_debugUv, element);

  /// <inheritdoc />
  protected override void OnClosed()
  {
    // A focused control would take the keyboard from the camera.
    if (_fromLevel != null) _fromLevel.IsFocused = false;
    _wear?.ReleaseInput();
    _corruption?.ReleaseInput();
    _unevenness?.ReleaseInput();
    _wallScale?.ReleaseInput();
    _modelScale?.ReleaseInput();
    // Their lists aren't parts of the panel and would stay.
    if (_set != null) _set.IsDropDownOpen = false;
    if (_debugUv != null) _debugUv.IsDropDownOpen = false;
  }

  /// <summary>
  /// Adds the slider of a number.
  /// </summary>
  /// <param name="stack">Where to add it.</param>
  /// <param name="text">Its label.</param>
  /// <param name="minimum">Lowest number.</param>
  /// <param name="maximum">Highest number.</param>
  /// <param name="step">Step the number snaps to.</param>
  /// <param name="changed">Gives the values with a new number.</param>
  /// <returns>The slider.</returns>
  private GumOptionSliderRow AddSlider(StackPanel stack, string text, float minimum, float maximum, float step, Func<float, LevelWear> changed)
  {
    var row = new GumOptionSliderRow(text, minimum, maximum, step);
    row.ValueChanged += (_, _) => Change(changed(row.Value));
    stack.AddChild(row.Root);
    return row;
  }

  /// <summary>
  /// Adds a combo box.
  /// </summary>
  /// <param name="stack">Where to add it.</param>
  /// <param name="text">Its label.</param>
  /// <param name="entries">Its entries.</param>
  /// <param name="picked">Gives the values with the entry of a number.</param>
  /// <returns>The combo box.</returns>
  private ComboBox AddComboBox(StackPanel stack, string text, string[] entries, Func<int, LevelWear> picked)
  {
    ComboBox box = GumUiFactory.CreateComboBox(ComboBoxWidth);
    IList items = box.Items ?? throw new InvalidOperationException("Gum ComboBox has no item list.");
    foreach (string entry in entries) items.Add(entry);
    box.SelectionChanged += (_, _) =>
    {
      if (box.SelectedIndex >= 0 && box.SelectedIndex < entries.Length) Change(picked(box.SelectedIndex));
    };
    stack.AddChild(GumUiFactory.CreateFormRow(text, box, GumOptionSliderRow.LabelWidth));
    return box;
  }

  /// <summary>Whether an element is in the open list of a combo box, which isn't a part of the panel.</summary>
  /// <param name="box">Combo box; null when it isn't built.</param>
  /// <param name="element">Element; null for none.</param>
  private static bool IsInList(ComboBox? box, GraphicalUiElement? element) => box?.ListBox?.Visual is { } list && GumViewToolbar.IsInside(element, list);

  /// <summary>Starts or ends following the level; its values stay when it ends.</summary>
  /// <param name="isFromLevel">Whether to follow it.</param>
  private void Follow(bool isFromLevel)
  {
    if (!_isShowing) _levelReal.Wear = _levelReal.Wear with { IsFromLevel = isFromLevel }; // Refresh shows the values that come of it
  }

  /// <summary>Passes a change by the user on.</summary>
  /// <param name="wear">New values.</param>
  private void Change(LevelWear wear)
  {
    if (_isShowing) return;
    if (wear.IsFromLevel == _shown?.IsFromLevel) _shown = wear; // the controls show it already; otherwise the box has to follow
    _levelReal.Wear = wear;
  }
}
