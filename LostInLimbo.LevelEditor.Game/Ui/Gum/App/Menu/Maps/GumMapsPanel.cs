using System;
using System.Collections.Generic;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Maps;

/// <summary>
/// Gum Maps panel: a solid centered panel with an Import and an Export tab (see <see cref="GumMapsTab"/>) over the shared
/// <see cref="MapsPanelModel"/>. Shown by the main menu, inside its modal root, like the Options panel.
/// </summary>
public sealed class GumMapsPanel
{
  /// <summary>Title shown at the top of the panel.</summary>
  private const string Title = "Maps";

  /// <summary>Padding between the panel edge and its content, in pixels.</summary>
  private const float PanelPadding = 16;

  /// <summary>Corner radius of the panel, in pixels.</summary>
  private const float PanelCornerRadius = 8;

  /// <summary>Vertical spacing between title and tabs, in pixels.</summary>
  private const float ItemSpacing = 8;

  /// <summary>Padding between a tab page's edge and its content, in pixels.</summary>
  private const float TabPagePadding = 12;

  /// <summary>Width of the tab control, in pixels.</summary>
  private const float TabsWidth = GumMapsTab.ContentWidth + 2 * TabPagePadding;

  /// <summary>Height of the tab control (headers and page), in pixels.</summary>
  private const float TabsHeight = 420;

  /// <summary>Panel state.</summary>
  private readonly MapsPanelModel _model;

  /// <summary>Called after the panel was hidden.</summary>
  private readonly Action _closed;

  /// <summary>Tabs, in <see cref="EnMapsTab"/> order.</summary>
  private readonly IReadOnlyList<GumMapsTab> _tabs;

  /// <summary>Tab control; null until built.</summary>
  private TabControl? _tabControl;

  /// <summary>Whether the tab selection is being set from code.</summary>
  private bool _syncingTab;

  /// <summary>
  /// Creates the panel. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="model">Panel state.</param>
  /// <param name="closed">Called after the panel was hidden (cancelled or completed).</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumMapsPanel(MapsPanelModel model, Action closed)
  {
    _model = model ?? throw new ArgumentNullException(nameof(model));
    _closed = closed ?? throw new ArgumentNullException(nameof(closed));
    _tabs = [new GumMapsTab(model, EnMapsTab.Import, Cancel), new GumMapsTab(model, EnMapsTab.Export, Cancel)];
  }

  /// <summary>Root visual of the panel (hidden while closed); null until <see cref="Build"/>.</summary>
  public ContainerRuntime? Root { get; private set; }

  /// <summary>Whether the panel is shown.</summary>
  public bool IsOpen => Root?.Visible == true;

  /// <summary>Whether an import or export runs.</summary>
  public bool IsBusy => _model.IsBusy;

  /// <summary>
  /// Builds the panel visuals, hidden. The caller adds <see cref="Root"/> to its parent.
  /// </summary>
  /// <returns>Root visual.</returns>
  /// <exception cref="InvalidOperationException">The panel was already built.</exception>
  public ContainerRuntime Build()
  {
    if (Root != null) throw new InvalidOperationException("Maps panel was already built.");

    ContainerRuntime panel = GumUiFactory.CreateRoundedPanel(PanelCornerRadius, solid: true);
    panel.Anchor(Anchor.Center);
    panel.Width = PanelPadding; // right padding added to the children's extent
    panel.WidthUnits = DimensionUnitType.RelativeToChildren;
    panel.Height = PanelPadding; // bottom padding added to the children's extent
    panel.HeightUnits = DimensionUnitType.RelativeToChildren;
    panel.Visible = false;

    var stack = new StackPanel { Orientation = Orientation.Vertical, X = PanelPadding, Y = PanelPadding, Spacing = ItemSpacing };
    stack.AddChild(GumUiFactory.CreateTitleLabel(Title));
    stack.AddChild(CreateTabControl());
    panel.AddChild(stack);

    _model.Completed += (_, _) => Hide();
    Root = panel;
    return panel;
  }

  /// <summary>
  /// Opens the panel on the remembered tab and directory. Does nothing when open or not built.
  /// </summary>
  public void Open()
  {
    if (IsOpen || Root == null) return;
    _model.Open();
    ShowTab(_model.Tab);
    Root.Visible = true;
  }

  /// <summary>
  /// Closes the panel (Cancel, Esc). Ignored while an import or export runs.
  /// </summary>
  public void Cancel()
  {
    if (!IsOpen || !_model.TryClose()) return;
    Hide();
  }

  /// <summary>
  /// Updates the shown tab and finishes running work. Call every frame; cheap while closed.
  /// </summary>
  public void Update()
  {
    _model.Update();
    if (!IsOpen) return;
    _tabs[(int)_model.Tab].Update();
  }

  /// <summary>
  /// Hides the panel and releases input held by its controls.
  /// </summary>
  private void Hide()
  {
    if (Root == null || !Root.Visible) return;
    foreach (GumMapsTab tab in _tabs) tab.ReleaseInput();
    Root.Visible = false;
    _closed();
  }

  /// <summary>
  /// Selects a tab in the tab control and makes it show the model afresh.
  /// </summary>
  /// <param name="tab">Tab.</param>
  private void ShowTab(EnMapsTab tab)
  {
    _tabs[(int)tab].Invalidate();
    if (_tabControl == null || _tabControl.SelectedIndex == (int)tab) return;
    _syncingTab = true;
    try
    {
      _tabControl.SelectedIndex = (int)tab;
    }
    finally
    {
      _syncingTab = false;
    }
  }

  /// <summary>
  /// Forwards a tab chosen by the user; a refused change (busy) selects the model's tab again.
  /// </summary>
  private void OnTabSelectionChanged()
  {
    if (_syncingTab || _tabControl == null) return;
    int index = _tabControl.SelectedIndex;
    if (index >= 0 && index < _tabs.Count)
    {
      _tabs[(int)_model.Tab].ReleaseInput();
      _model.SelectTab((EnMapsTab)index);
    }
    ShowTab(_model.Tab);
  }

  /// <summary>
  /// Creates the tab control with both tabs.
  /// </summary>
  /// <returns>Tab control.</returns>
  private TabControl CreateTabControl()
  {
    var tabControl = new TabControl
    {
      Width = TabsWidth,
      WidthUnits = DimensionUnitType.Absolute,
      Height = TabsHeight,
      HeightUnits = DimensionUnitType.Absolute,
    };
    if (tabControl.Visual is TabControlVisual tabVisual)
      GumUiFactory.ApplyColor(tabVisual.ContentBackground, EditorTheme.Palette.TabPageBackground);

    foreach (GumMapsTab tab in _tabs)
    {
      var page = new ContainerRuntime();
      page.Dock(Dock.Fill);
      StackPanel content = tab.Build();
      content.X = TabPagePadding;
      content.Y = TabPagePadding;
      // As wide as the page minus the padding on both sides; the tab control's content area is narrower than the
      // control, so a fixed width would leave less room on the right than on the left.
      content.Width = -2 * TabPagePadding;
      content.WidthUnits = DimensionUnitType.RelativeToParent;
      content.Height = -2 * TabPagePadding; // same padding at the bottom as at the top
      content.HeightUnits = DimensionUnitType.RelativeToParent;
      page.AddChild(content);
      // Content must be set before the tab is added to Items.
      tabControl.Items.Add(new TabItem { Header = tab.Header, Content = page });
    }

    tabControl.SelectedIndex = 0;
    tabControl.SelectionChanged += (_, _) => OnTabSelectionChanged();
    _tabControl = tabControl;
    return tabControl;
  }
}
