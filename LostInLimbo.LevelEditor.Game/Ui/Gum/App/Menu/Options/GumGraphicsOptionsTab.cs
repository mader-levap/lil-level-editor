using System;
using System.Collections;
using System.Collections.Generic;
using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// Options panel tab "Graphics": edits <see cref="DatOptions.Graphics"/> (window mode, windowed resolution, frame rate and UI scale).
/// </summary>
/// <remarks>
/// The resolution list comes from the monitor the window is on and is rebuilt every time the panel opens, because
/// monitors can change while the app runs, and again when the window moves to another monitor or its monitor changes. In borderless mode
/// the window always has the monitor's size, so the resolution box is disabled and shows that size; the windowed
/// choice is kept for switching back.
/// </remarks>
public sealed class GumGraphicsOptionsTab : IOptionsTab
{
  /// <summary>Vertical spacing between rows and sections, in pixels.</summary>
  private const float RowSpacing = 6;

  /// <summary>Left indent of section headers relative to the option rows, in pixels (as in the Controls tab).</summary>
  private const float SectionHeaderIndent = 16;

  /// <summary>Width of the combo boxes, in pixels.</summary>
  private const float ComboBoxWidth = 220;

  /// <summary>Window modes in the order of the window mode box.</summary>
  private static readonly EnWindowMode[] WindowModes = [EnWindowMode.Windowed, EnWindowMode.Borderless];

  /// <summary>Monitor information (resolution list, monitor size).</summary>
  private readonly IWindowService _window;

  /// <summary>Window mode box; null until <see cref="Build"/>.</summary>
  private ComboBox? _modeBox;

  /// <summary>Resolution box; null until <see cref="Build"/>.</summary>
  private ComboBox? _resolutionBox;

  /// <summary>Sizes listed in the resolution box while windowed, in item order.</summary>
  private IReadOnlyList<WindowSize> _sizes = [];

  /// <summary>Chosen windowed size; kept while borderless is selected.</summary>
  private WindowSize _windowedSize = new(DatGraphicsOptions.DefaultWindowedWidth, DatGraphicsOptions.DefaultWindowedHeight);

  /// <summary>FPS cap box; null until <see cref="Build"/>. Items follow <see cref="DatGraphicsOptions.FpsCapChoices"/>.</summary>
  private ComboBox? _fpsCapBox;

  /// <summary>Checkbox limiting the frame rate without focus; null until <see cref="Build"/>.</summary>
  private CheckBox? _limitOnDefocusBox;

  /// <summary>VSync checkbox; null until <see cref="Build"/>.</summary>
  private CheckBox? _vSyncBox;

  /// <summary>UI scale box; null until <see cref="Build"/>. Items follow <see cref="DatGraphicsOptions.UiScaleChoices"/>.</summary>
  private ComboBox? _uiScaleBox;

  /// <summary>Set while the tab fills its boxes, so the boxes' selection events do not count as user choices.</summary>
  private bool _isFilling;

  /// <summary>
  /// Creates the tab.
  /// </summary>
  /// <param name="window">Monitor information (resolution list, monitor size).</param>
  /// <exception cref="ArgumentNullException"><paramref name="window"/> is null.</exception>
  public GumGraphicsOptionsTab(IWindowService window)
  {
    _window = window ?? throw new ArgumentNullException(nameof(window));
  }

  /// <inheritdoc />
  public string Header => "Graphics";

  /// <summary>Window mode selected in the mode box.</summary>
  private EnWindowMode SelectedMode =>
    _modeBox is { SelectedIndex: >= 0 } box && box.SelectedIndex < WindowModes.Length
      ? WindowModes[box.SelectedIndex]
      : EnWindowMode.Windowed;

  /// <inheritdoc />
  public FrameworkElement Build()
  {
    var content = new StackPanel
    {
      Orientation = Orientation.Vertical,
      Spacing = RowSpacing,
    };

    // Window section.
    Label windowHeader = GumUiFactory.CreateSectionLabel("Window");
    windowHeader.X = SectionHeaderIndent;
    content.AddChild(windowHeader);

    _modeBox = GumUiFactory.CreateComboBox(ComboBoxWidth);
    ItemsOf(_modeBox).Add("Windowed");
    ItemsOf(_modeBox).Add("Borderless fullscreen");
    _modeBox.SelectedIndex = 0;
    _modeBox.SelectionChanged += (_, _) => OnModeChanged();
    content.AddChild(GumUiFactory.CreateFormRow("Window mode", _modeBox, GumOptionSliderRow.LabelWidth));

    _resolutionBox = GumUiFactory.CreateComboBox(ComboBoxWidth);
    _resolutionBox.SelectionChanged += (_, _) => OnResolutionChanged();
    content.AddChild(GumUiFactory.CreateFormRow("Resolution", _resolutionBox, GumOptionSliderRow.LabelWidth));

    _fpsCapBox = GumUiFactory.CreateComboBox(ComboBoxWidth);
    foreach (int fpsCap in DatGraphicsOptions.FpsCapChoices) ItemsOf(_fpsCapBox).Add(FpsCapText.Label(fpsCap));
    content.AddChild(GumUiFactory.CreateFormRow("FPS cap", _fpsCapBox, GumOptionSliderRow.LabelWidth));

    _limitOnDefocusBox = new CheckBox { Text = string.Empty };
    content.AddChild(GumUiFactory.CreateFormRow("Limit on defocus", _limitOnDefocusBox, GumOptionSliderRow.LabelWidth));

    _vSyncBox = new CheckBox { Text = string.Empty };
    content.AddChild(GumUiFactory.CreateFormRow("VSync", _vSyncBox, GumOptionSliderRow.LabelWidth));
    ShowFrameRate(DatGraphicsOptions.Default);

    // User interface section.
    Label interfaceHeader = GumUiFactory.CreateSectionLabel("User interface");
    interfaceHeader.X = SectionHeaderIndent;
    content.AddChild(interfaceHeader);

    _uiScaleBox = GumUiFactory.CreateComboBox(ComboBoxWidth);
    FillUiScaleLabels();
    _uiScaleBox.SelectedIndex = 0;
    content.AddChild(GumUiFactory.CreateFormRow("UI scale", _uiScaleBox, GumOptionSliderRow.LabelWidth));

    // The tab and the service live until the app exits; no unsubscribe needed.
    _window.MonitorChanged += (_, _) => OnMonitorChanged();

    return content;
  }

  /// <inheritdoc />
  public void Load(DatOptions options)
  {
    DatGraphicsOptions graphics = options.Graphics;
    _windowedSize = new WindowSize(graphics.WindowedWidth, graphics.WindowedHeight);
    // Monitor list read now (panel opening); the saved size is listed even when the monitor does not offer it.
    _sizes = WindowSizeMath.IncludeSize(_window.GetSizeChoices(), _windowedSize);

    _isFilling = true;
    try
    {
      if (_modeBox != null) _modeBox.SelectedIndex = Math.Max(0, Array.IndexOf(WindowModes, graphics.WindowMode));
      FillUiScaleLabels();
      if (_uiScaleBox != null)
        _uiScaleBox.SelectedIndex = Math.Max(0, IndexOf(DatGraphicsOptions.UiScaleChoices, graphics.UiScalePercent));
    }
    finally
    {
      _isFilling = false;
    }

    ShowFrameRate(graphics);
    ShowResolution();
  }

  /// <inheritdoc />
  public DatOptions Store(DatOptions options) => options with
  {
    Graphics = options.Graphics with
    {
      WindowMode = SelectedMode,
      WindowedWidth = _windowedSize.Width,
      WindowedHeight = _windowedSize.Height,
      FpsCap = SelectedFpsCap,
      LimitOnDefocus = _limitOnDefocusBox?.IsChecked ?? options.Graphics.LimitOnDefocus,
      VSync = _vSyncBox?.IsChecked ?? options.Graphics.VSync,
      UiScalePercent = SelectedUiScale,
    },
  };

  /// <inheritdoc />
  public void ReleaseInput()
  {
    if (_modeBox != null) _modeBox.IsDropDownOpen = false;
    if (_resolutionBox != null) _resolutionBox.IsDropDownOpen = false;
    if (_fpsCapBox != null) _fpsCapBox.IsDropDownOpen = false;
    if (_uiScaleBox != null) _uiScaleBox.IsDropDownOpen = false;
  }

  /// <summary>
  /// Updates the resolution box after the user picked a window mode.
  /// </summary>
  private void OnModeChanged()
  {
    if (_isFilling) return;
    ShowResolution();
  }

  /// <summary>
  /// Re-reads the monitor after the window moved to another one or the monitor changed: new size list and monitor size. The selected mode and
  /// windowed size are kept.
  /// </summary>
  private void OnMonitorChanged()
  {
    _sizes = WindowSizeMath.IncludeSize(_window.GetSizeChoices(), _windowedSize);
    ShowResolution();
    FillUiScaleLabels(); // the Auto label shows the new monitor's display scale
  }

  /// <summary>Cap selected in the FPS cap box.</summary>
  private int SelectedFpsCap =>
    _fpsCapBox is { SelectedIndex: >= 0 } box && box.SelectedIndex < DatGraphicsOptions.FpsCapChoices.Count
      ? DatGraphicsOptions.FpsCapChoices[box.SelectedIndex]
      : DatGraphicsOptions.DefaultFpsCap;

  /// <summary>
  /// Shows the frame rate options in their controls.
  /// </summary>
  /// <param name="graphics">Options to show.</param>
  private void ShowFrameRate(DatGraphicsOptions graphics)
  {
    if (_fpsCapBox != null) _fpsCapBox.SelectedIndex = Math.Max(0, IndexOf(DatGraphicsOptions.FpsCapChoices, graphics.FpsCap));
    if (_limitOnDefocusBox != null) _limitOnDefocusBox.IsChecked = graphics.LimitOnDefocus;
    if (_vSyncBox != null) _vSyncBox.IsChecked = graphics.VSync;
  }

  /// <summary>UI scale selected in the UI scale box.</summary>
  private int SelectedUiScale =>
    _uiScaleBox is { SelectedIndex: >= 0 } box && box.SelectedIndex < DatGraphicsOptions.UiScaleChoices.Count
      ? DatGraphicsOptions.UiScaleChoices[box.SelectedIndex]
      : DatGraphicsOptions.AutoUiScale;

  /// <summary>
  /// Fills (or refreshes) the UI scale labels; the Auto label shows the current display scale. The selection is kept.
  /// </summary>
  private void FillUiScaleLabels()
  {
    if (_uiScaleBox == null) return;

    bool wasFilling = _isFilling;
    _isFilling = true;
    try
    {
      int selected = _uiScaleBox.SelectedIndex;
      _uiScaleBox.IsDropDownOpen = false;
      var items = ItemsOf(_uiScaleBox);
      items.Clear();
      float displayScale = _window.DisplayScale;
      foreach (int percent in DatGraphicsOptions.UiScaleChoices) items.Add(UiScaleMath.Label(percent, displayScale));
      _uiScaleBox.SelectedIndex = Math.Max(0, selected);
    }
    finally
    {
      _isFilling = wasFilling;
    }
  }

  /// <summary>
  /// Remembers the windowed size the user picked.
  /// </summary>
  private void OnResolutionChanged()
  {
    if (_isFilling || SelectedMode != EnWindowMode.Windowed || _resolutionBox == null) return;

    int index = _resolutionBox.SelectedIndex;
    if (index >= 0 && index < _sizes.Count) _windowedSize = _sizes[index];
  }

  /// <summary>
  /// Fills the resolution box for the selected mode: the windowed sizes with the chosen one selected, or, in borderless
  /// mode, only the monitor size, disabled.
  /// </summary>
  private void ShowResolution()
  {
    if (_resolutionBox == null) return;

    _isFilling = true;
    try
    {
      _resolutionBox.IsDropDownOpen = false;
      var items = ItemsOf(_resolutionBox);
      items.Clear();

      if (SelectedMode == EnWindowMode.Borderless)
      {
        WindowSize? monitor = _window.GetMonitorSize();
        items.Add(monitor is { } size ? $"{size} (monitor)" : "Monitor size");
        _resolutionBox.SelectedIndex = 0;
        _resolutionBox.IsEnabled = false;
        return;
      }

      foreach (WindowSize size in _sizes) items.Add(size.ToString());
      _resolutionBox.SelectedIndex = IndexOf(_sizes, _windowedSize);
      _resolutionBox.IsEnabled = true;
    }
    finally
    {
      _isFilling = false;
    }
  }

  /// <summary>
  /// Index of a value in a list.
  /// </summary>
  /// <typeparam name="T">Type of the values.</typeparam>
  /// <param name="values">List to search.</param>
  /// <param name="value">Value to find.</param>
  /// <returns>Index; -1 when not listed.</returns>
  private static int IndexOf<T>(IReadOnlyList<T> values, T value) where T : IEquatable<T>
  {
    for (int index = 0; index < values.Count; index++)
    {
      if (values[index].Equals(value)) return index;
    }

    return -1;
  }

  /// <summary>
  /// Item list of a combo box.
  /// </summary>
  /// <param name="comboBox">Combo box.</param>
  /// <returns>Its items.</returns>
  /// <exception cref="InvalidOperationException">Gum created the combo box without an item list.</exception>
  private static IList ItemsOf(ComboBox comboBox) =>
    comboBox.Items ?? throw new InvalidOperationException("Gum ComboBox has no item list.");
}
