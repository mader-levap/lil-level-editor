using System;
using System.Collections.Generic;
using System.Linq;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// Gum Options panel: a solid centered panel with one tab per <see cref="IOptionsTab"/> and Apply /
/// Cancel buttons below the tabs. Shown by the main menu, inside its modal root.
/// </summary>
/// <remarks>
/// Edits stay in the tabs' controls until Apply hands them to <see cref="IOptionsService.Apply"/>;
/// Cancel discards them, so the options in effect never change before Apply. Both close the panel.
/// </remarks>
public sealed class GumOptionsPanel
{
  /// <summary>Title shown at the top of the panel.</summary>
  private const string Title = "Options";

  /// <summary>Padding between the panel edge and its content, in pixels.</summary>
  private const float PanelPadding = 16;

  /// <summary>Corner radius of the panel, in pixels.</summary>
  private const float PanelCornerRadius = 8;

  /// <summary>Vertical spacing between title, tabs and buttons, in pixels.</summary>
  private const float ItemSpacing = 8;

  /// <summary>Width of the tab control, in pixels.</summary>
  private const float TabsWidth = 560;

  /// <summary>Height of the tab control (headers and page), in pixels.</summary>
  private const float TabsHeight = 350;

  /// <summary>Padding between a tab page's edge and its content, in pixels.</summary>
  private const float TabPagePadding = 12;

  /// <summary>Width of the Apply and Cancel buttons, in pixels.</summary>
  private const float ButtonWidth = 120;

  /// <summary>Horizontal spacing between the Apply and Cancel buttons, in pixels.</summary>
  private const float ButtonSpacing = 8;

  /// <summary>Options shown and applied.</summary>
  private readonly IOptionsService _options;

  /// <summary>Called after the panel closed (Apply or Cancel).</summary>
  private readonly Action _closed;

  /// <summary>Window service; watches for monitor changes only while the panel is open.</summary>
  private readonly IWindowService _window;

  /// <summary>Tabs, in header order. Add new tabs in the constructor.</summary>
  private readonly IReadOnlyList<IOptionsTab> _tabs;

  /// <summary>Tab control; null until <see cref="Build"/>.</summary>
  private TabControl? _tabControl;

  /// <summary>
  /// Creates the panel. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="options">Options shown and applied.</param>
  /// <param name="window">Monitor information for the Graphics tab.</param>
  /// <param name="closed">Called after the panel closed (Apply or Cancel).</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumOptionsPanel(IOptionsService options, IWindowService window, Action closed)
  {
    _options = options ?? throw new ArgumentNullException(nameof(options));
    _window = window ?? throw new ArgumentNullException(nameof(window));
    _closed = closed ?? throw new ArgumentNullException(nameof(closed));
    _tabs = [new GumControlsOptionsTab(), new GumGraphicsOptionsTab(window)];
  }

  /// <summary>Root visual of the panel (hidden while closed); null until <see cref="Build"/>.</summary>
  public ContainerRuntime? Root { get; private set; }

  /// <summary>Whether the panel is open.</summary>
  public bool IsOpen { get; private set; }

  /// <summary>
  /// Builds the panel visuals, hidden. The caller adds <see cref="Root"/> to its parent.
  /// </summary>
  /// <returns>Root visual.</returns>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The panel was already built.</exception>
  public ContainerRuntime Build()
  {
    if (Root != null) throw new InvalidOperationException("Options panel was already built.");

    ContainerRuntime panel = GumUiFactory.CreateRoundedPanel(PanelCornerRadius, solid: true);
    panel.Anchor(Anchor.Center);
    panel.Width = PanelPadding; // right padding added to the children's extent
    panel.WidthUnits = DimensionUnitType.RelativeToChildren;
    panel.Height = PanelPadding; // bottom padding added to the children's extent
    panel.HeightUnits = DimensionUnitType.RelativeToChildren;
    panel.Visible = false;

    var stack = new StackPanel
    {
      Orientation = Orientation.Vertical,
      X = PanelPadding,
      Y = PanelPadding,
      Spacing = ItemSpacing,
    };

    stack.AddChild(GumUiFactory.CreateTitleLabel(Title));
    stack.AddChild(CreateTabControl());
    stack.AddChild(CreateButtonRow());

    panel.AddChild(stack);
    Root = panel;
    return panel;
  }

  /// <summary>
  /// Opens the panel on its first tab, showing the options in effect. Does nothing when already open or not built.
  /// </summary>
  public void Open()
  {
    if (IsOpen || Root == null) return;

    LoadTabs();
    if (_tabControl != null) _tabControl.SelectedIndex = 0;
    Root.Visible = true;
    _window.IsMonitorTrackingEnabled = true; // the Graphics tab follows the window to another monitor
    IsOpen = true;
  }

  /// <summary>
  /// Applies what the tabs show and closes the panel. Does nothing when closed.
  /// </summary>
  public void Apply()
  {
    if (!IsOpen) return;

    DatOptions edited = _tabs.Aggregate(_options.Current, (options, tab) => tab.Store(options));
    _options.Apply(edited);
    Hide();
  }

  /// <summary>
  /// Discards the edits and closes the panel; the options in effect stay as they were. Does nothing when closed.
  /// </summary>
  public void Cancel()
  {
    if (!IsOpen) return;

    LoadTabs(); // drop the edits now, so no stale values linger in the hidden controls
    Hide();
  }

  /// <summary>
  /// Shows the options in effect in every tab.
  /// </summary>
  private void LoadTabs()
  {
    DatOptions current = _options.Current;
    foreach (IOptionsTab tab in _tabs) tab.Load(current);
  }

  /// <summary>
  /// Hides the panel, releases input held by its controls and reports the close.
  /// </summary>
  private void Hide()
  {
    foreach (IOptionsTab tab in _tabs) tab.ReleaseInput();
    if (Root != null) Root.Visible = false;
    IsOpen = false;
    _window.IsMonitorTrackingEnabled = false;
    _closed();
  }

  /// <summary>
  /// Creates the tab control with one tab per entry of <see cref="_tabs"/>.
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

    // Recolor Gum's own background of the tab area (headers excluded), so the lighter color
    // covers the whole tab area instead of leaving Gum's dark frame around a smaller page.
    if (tabControl.Visual is TabControlVisual tabVisual)
    {
      GumUiFactory.ApplyColor(tabVisual.ContentBackground, EditorTheme.Palette.TabPageBackground);
    }

    foreach (IOptionsTab tab in _tabs)
    {
      // Content must be set before the tab is added to Items.
      var tabItem = new TabItem
      {
        Header = tab.Header,
        Content = CreateTabPage(tab.Build()),
      };
      tabControl.Items.Add(tabItem);
    }

    tabControl.SelectedIndex = 0;
    _tabControl = tabControl;
    return tabControl;
  }

  /// <summary>
  /// Wraps a tab's content in a page that fills the tab area and keeps the content off its edges.
  /// The page draws no background: the tab area's background is recolored in <see cref="CreateTabControl"/>.
  /// </summary>
  /// <param name="content">Tab content.</param>
  /// <returns>Page container.</returns>
  private static ContainerRuntime CreateTabPage(FrameworkElement content)
  {
    var page = new ContainerRuntime();
    page.Dock(Dock.Fill);

    content.X = TabPagePadding;
    content.Y = TabPagePadding;
    page.AddChild(content);
    return page;
  }

  /// <summary>
  /// Creates the row with the Apply and Cancel buttons.
  /// </summary>
  /// <returns>Horizontal stack panel.</returns>
  private StackPanel CreateButtonRow()
  {
    var row = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      Spacing = ButtonSpacing,
    };
    row.Anchor(Anchor.Right); // right-aligned under the tabs
    row.AddChild(CreateButton("Apply", Apply));
    row.AddChild(CreateButton("Cancel", Cancel));
    return row;
  }

  /// <summary>
  /// Creates a button with the standard Gum look and a fixed width.
  /// </summary>
  /// <param name="text">Button text.</param>
  /// <param name="onClick">Action run on click.</param>
  /// <returns>Button.</returns>
  private static Button CreateButton(string text, Action onClick)
  {
    var button = new Button
    {
      Text = text,
      Width = ButtonWidth,
      WidthUnits = DimensionUnitType.Absolute,
    };
    button.Click += (_, _) => onClick();
    return button;
  }
}
