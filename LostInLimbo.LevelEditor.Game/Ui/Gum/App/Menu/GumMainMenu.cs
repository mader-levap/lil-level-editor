using System;
using Gum;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Maps;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu;

/// <summary>
/// Gum main menu: a solid panel centered in the window over a dimmed full-window backdrop.
/// Modal: while open, it sits in Gum's <c>ModalRoot</c> (so no other Gum UI receives events) and
/// sets <see cref="UiModalState.IsOpen"/> (so the camera and hotkeys ignore input).
/// </summary>
/// <remarks>
/// Buttons are listed top to bottom in the order they are added in <see cref="Build"/>; add new
/// menu options there. The Maps and Options panels are shown inside the menu's modal root (same backdrop),
/// with the menu panel hidden meanwhile. A successful import or export closes the whole menu.
/// </remarks>
public sealed class GumMainMenu : IMainMenu
{
  /// <summary>Title shown at the top of the menu.</summary>
  private const string Title = "Menu";

  /// <summary>Padding between the menu panel edge and its content, in pixels.</summary>
  private const float PanelPadding = 16;

  /// <summary>Corner radius of the menu panel, in pixels.</summary>
  private const float PanelCornerRadius = 8;

  /// <summary>Vertical spacing between the title and the buttons, in pixels.</summary>
  private const float ItemSpacing = 8;

  /// <summary>Width of the menu buttons, in pixels.</summary>
  private const float ButtonWidth = 200;

  /// <summary>Shared modal flag, set while the menu is open.</summary>
  private readonly UiModalState _modalState;

  /// <summary>Quits the application.</summary>
  private readonly Action _quit;

  /// <summary>Options panel opened by the Options button.</summary>
  private readonly GumOptionsPanel _optionsPanel;

  /// <summary>Maps panel opened by the Maps button.</summary>
  private readonly GumMapsPanel _mapsPanel;

  /// <summary>Menu panel (title and buttons); null until <see cref="Build"/>. Hidden while the Options or Maps panel is open.</summary>
  private ContainerRuntime? _menuPanel;

  /// <summary>
  /// Creates the menu. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="modalState">Shared modal flag, set while the menu is open.</param>
  /// <param name="options">Options shown and applied by the Options panel.</param>
  /// <param name="window">Monitor information for the Options panel's Graphics tab.</param>
  /// <param name="maps">State of the Maps panel; a successful import or export closes the menu.</param>
  /// <param name="quit">Quits the application (the Quit button).</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumMainMenu(UiModalState modalState, IOptionsService options, IWindowService window, MapsPanelModel maps, Action quit)
  {
    _modalState = modalState ?? throw new ArgumentNullException(nameof(modalState));
    ArgumentNullException.ThrowIfNull(options);
    ArgumentNullException.ThrowIfNull(window);
    _quit = quit ?? throw new ArgumentNullException(nameof(quit));
    _optionsPanel = new GumOptionsPanel(options, window, OnSubPanelClosed);
    _mapsPanel = new GumMapsPanel(maps ?? throw new ArgumentNullException(nameof(maps)), OnSubPanelClosed);
    maps.Completed += (_, _) => Close();
  }

  /// <summary>
  /// Root visual (full-window backdrop holding the menu panel); null until <see cref="Build"/>
  /// is called. Attached to Gum's modal root only while the menu is open.
  /// </summary>
  public ContainerRuntime? Root { get; private set; }

  /// <summary>Whether the menu is open.</summary>
  public bool IsOpen { get; private set; }

  /// <inheritdoc />
  public EnMenuPage Page => (IsOpen, _optionsPanel.IsOpen, _mapsPanel.IsOpen) switch
  {
    (false, _, _) => EnMenuPage.Closed,
    (_, true, _) => EnMenuPage.Options,
    (_, _, true) => EnMenuPage.Maps,
    _ => EnMenuPage.Main,
  };

  /// <inheritdoc />
  public bool IsBusy => _mapsPanel.IsBusy;

  /// <summary>
  /// Builds the menu visuals. The menu starts closed; nothing is added to Gum yet.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The menu was already built.</exception>
  public void Build()
  {
    if (Root != null) throw new InvalidOperationException("Main menu was already built.");

    // Full-window backdrop: dims the UI behind the menu, and with HasEvents the Gum cursor reports
    // it as the element under the pointer everywhere (so camera look stays blocked too).
    var root = new ContainerRuntime
    {
      HasEvents = true,
    };
    root.Dock(Dock.Fill);

    var backdrop = new RectangleRuntime();
    backdrop.Dock(Dock.Fill);
    GumUiFactory.ApplyColor(backdrop, EditorTheme.Palette.ModalBackdrop);
    root.AddChild(backdrop);

    ContainerRuntime panel = GumUiFactory.CreateRoundedPanel(PanelCornerRadius, solid: true);
    panel.Anchor(Anchor.Center);
    panel.Width = PanelPadding; // right padding added to the children's extent
    panel.WidthUnits = DimensionUnitType.RelativeToChildren;
    panel.Height = PanelPadding; // bottom padding added to the children's extent
    panel.HeightUnits = DimensionUnitType.RelativeToChildren;

    var stack = new StackPanel
    {
      Orientation = Orientation.Vertical,
      X = PanelPadding,
      Y = PanelPadding,
      Spacing = ItemSpacing,
    };

    stack.AddChild(GumUiFactory.CreateTitleLabel(Title));
    stack.AddChild(CreateMenuButton("Resume", Close)); // always at top
    // here insert any new buttons
    stack.AddChild(CreateMenuButton("Maps", OpenMaps));
    stack.AddChild(CreateMenuButton("Options", OpenOptions));
    stack.AddChild(CreateMenuButton("Quit", _quit)); // always at bottom

    panel.AddChild(stack);
    root.AddChild(panel);
    root.AddChild(_optionsPanel.Build()); // after the menu panel, so it is drawn and hit-tested on top
    root.AddChild(_mapsPanel.Build());
    _menuPanel = panel;
    Root = root;
  }

  /// <summary>
  /// Opens the menu: adds it to Gum's modal root and marks the UI as modal. Does nothing when
  /// already open or not built.
  /// </summary>
  public void Open()
  {
    if (IsOpen || Root == null) return;

    GumService.Default.ModalRoot.AddChild(Root);
    IsOpen = true;
    _modalState.Set(this, true);
  }

  /// <inheritdoc />
  public void Open(EnMenuPage page)
  {
    if (page == EnMenuPage.Closed) throw new ArgumentOutOfRangeException(nameof(page), page, "Not a page to open.");
    if (IsOpen) return;

    Open();
    if (!IsOpen) return; // not built yet
    if (page == EnMenuPage.Maps) OpenMaps();
    else if (page == EnMenuPage.Options) OpenOptions();
  }

  /// <summary>
  /// Closes the menu: removes it from Gum's modal root and releases the modal state. Does
  /// nothing when already closed.
  /// </summary>
  public void Close()
  {
    if (!IsOpen || Root == null) return;

    _optionsPanel.Cancel(); // never leave the Options panel open (or its edits pending) behind a closed menu
    _mapsPanel.Cancel();

    Root.RemoveFromRoot();
    IsOpen = false;
    _modalState.Set(this, false);
  }

  /// <summary>
  /// Goes back one level (Esc): cancels the open Options or Maps panel, otherwise closes the menu.
  /// </summary>
  public void Back()
  {
    if (_mapsPanel.IsOpen)
    {
      _mapsPanel.Cancel(); // ignored while an import or export runs
      return;
    }

    if (_optionsPanel.IsOpen)
    {
      _optionsPanel.Cancel();
      return;
    }

    Close();
  }

  /// <summary>
  /// Updates the Maps panel (polls a running import or export). Call every frame.
  /// </summary>
  public void Update() => _mapsPanel.Update();

  /// <summary>
  /// Opens the Maps panel in place of the menu panel.
  /// </summary>
  private void OpenMaps()
  {
    if (_menuPanel != null) _menuPanel.Visible = false;
    _mapsPanel.Open();
  }

  /// <summary>
  /// Opens the Options panel in place of the menu panel.
  /// </summary>
  private void OpenOptions()
  {
    if (_menuPanel != null) _menuPanel.Visible = false;
    _optionsPanel.Open();
  }

  /// <summary>
  /// Shows the menu panel again after the Options or Maps panel closed.
  /// </summary>
  private void OnSubPanelClosed()
  {
    if (_menuPanel != null) _menuPanel.Visible = true;
  }

  /// <summary>
  /// Creates one menu button with the standard Gum look and a fixed width.
  /// </summary>
  /// <param name="text">Button text.</param>
  /// <param name="onClick">Action run on click.</param>
  /// <returns>Button.</returns>
  private static Button CreateMenuButton(string text, Action onClick)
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
