using System;
using Gum;
using LostInLimbo.LevelEditor.Extra.Machinima;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Settings;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Services.SystemInfo;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.Info;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;
using LostInLimbo.LevelEditor.Ui.Gum.App.Machinima;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Maps;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;
using Stride.Engine;
using Stride.Games;

namespace LostInLimbo.LevelEditor.Ui.Main;

/// <summary>
/// Script hosting the editor's Gum UI: app bar, view and editor toolbars, overlays and the main menu.
/// </summary>
/// <remarks>
/// Builds the Gum UI lazily, as soon as Gum reports it is initialized (initialization itself
/// happens in <c>LostInLimboEditor</c>), and ticks panels that poll generation state. Gum
/// panels receive their services through constructors. Gum handles outside-click blur of
/// text boxes itself (<c>LosesFocusWhenClickedOff</c>); overlays release focus when hidden.
/// </remarks>
public sealed class UiMain : SyncScript
{
  /// <summary>
  /// Whether the Gum UI was built. The toolbars are not kept in fields: the Gum root
  /// holds their visuals, and their button handlers keep them alive.
  /// </summary>
  private bool _uiBuilt;

  /// <summary>App bar (frame rate display); null until the Gum UI is built.</summary>
  private GumAppBar? _appBar;

  /// <summary>Keeps at most one overlay visible; driven by the Gum toolbar.</summary>
  private readonly OverlaySwitcher _overlaySwitcher = new();

  /// <summary>Gum level generation overlay; null until the Gum UI is built.</summary>
  private GumLevelGenPanel? _gumLevelGenPanel;

  /// <summary>Gum level information overlay; null until the Gum UI is built.</summary>
  private GumLevelInfoPanel? _gumLevelInfoPanel;

  /// <summary>Gum machinima overlay; null until the Gum UI is built.</summary>
  private GumMachinimaPanel? _gumMachinimaPanel;

  /// <summary>View toolbar (debug overlay, rendering effects, realizer and scene lighting buttons); null until the Gum UI is built.</summary>
  private GumViewToolbar? _viewToolbar;

  /// <summary>Notice about a theme catalog that can't be used; null until the Gum UI is built.</summary>
  private GumCatalogNotice? _catalogNotice;

  /// <summary>Slider that hides the level above a height; null until the Gum UI is built.</summary>
  private GumHeightSlider? _heightSlider;

  /// <summary>Keyboard shortcuts (Esc, Enter, F5, Ctrl+D, height slider); null until the Gum UI is built.</summary>
  private UiKeyboardHandler? _keyboard;

  /// <summary>Modal main menu; null until the Gum UI is built.</summary>
  private GumMainMenu? _mainMenu;

  /// <summary>Debug overlay labels pinned to 3D points; null until the Gum UI is built.</summary>
  private GumWorldLabels? _worldLabels;

  /// <summary>Machinima selection (saved) and UI hiding during playback; null until the Gum UI is built.</summary>
  private UiMachinimaHandler? _machinimaHandler;

  /// <summary>Editor settings service; null until the Gum UI is built. The only writer of the settings file.</summary>
  private ISettingsService? _settingsService;

  /// <summary>Level realization (debug overlay, choice of realizer); null until the Gum UI is built.</summary>
  private ILevelRealService? _levelRealService;

  /// <summary>Rendering effects of the 3D view; null until the Gum UI is built.</summary>
  private IRenderingEffectsService? _renderingEffectsService;

  /// <summary>Scene lighting; null until the UI is built.</summary>
  private ISceneLightingService? _sceneLightingService;

  /// <summary>User options; null until the Gum UI is built. Restored from the settings file at startup, saved on Apply.</summary>
  private IOptionsService? _optionsService;

  /// <summary>Window service (window placement for saving, monitor info for the Graphics tab); null until the UI is built.</summary>
  private IWindowService? _windowService;

  /// <summary>Main camera pose restore and capture; null until the Gum UI is built (the settings are loaded then).</summary>
  private UiCameraHandling? _camera;

  /// <summary>Maps panel state (tab, directory and the map imported last are saved); null until the Gum UI is built.</summary>
  private MapsPanelModel? _maps;

  /// <summary>Settings loaded when the UI was built; sections are replaced with the current state on shutdown.</summary>
  private DatEditorSettings _loadedSettings = DatEditorSettings.Default;

  /// <inheritdoc />
  public override void Start()
  {
    EnsureGumUiBuilt();
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    // Shutdown: keep the state of the editor for the next start.
    if (_optionsService != null) _optionsService.Changed -= OnOptionsChanged;
    SaveSettings();
    _machinimaHandler?.Dispose();
    _machinimaHandler = null;

    // Tools must not operate the UI anymore once it is gone.
    if (_gumLevelGenPanel != null) Game.Services.RemoveService<ILevelGenControl>();
    if (_mainMenu != null) Game.Services.RemoveService<IEditorUiControl>();

    // Panels release their resources (drawing resources, log subscriptions) with the script.
    _gumLevelGenPanel?.Dispose();
    _gumLevelGenPanel = null;
    _gumLevelInfoPanel?.Dispose();
    _gumLevelInfoPanel = null;
    _gumMachinimaPanel?.Dispose();
    _gumMachinimaPanel = null;
    _worldLabels?.Dispose();
    _worldLabels = null;
  }

  /// <inheritdoc />
  public override void Update()
  {
    EnsureGumUiBuilt();

    // Camera where the last session left it, as soon as the camera exists.
    _camera?.Update();

    _keyboard?.Update(); // before the panels' Update: F5 starts a run they poll this frame
    _viewToolbar?.Update();
    _catalogNotice?.Update();
    _heightSlider?.Update();
    _mainMenu?.Update(); // finishes a running map import or export

    float deltaSeconds = (float)Game.UpdateTime.Elapsed.TotalSeconds;
    _gumLevelGenPanel?.Update(deltaSeconds);
    _gumLevelInfoPanel?.Update(deltaSeconds);

    // Rendered frames, not update ticks. Stride averages them and recalculates about once per second.
    GameTime drawTime = Game.DrawTime;
    if (drawTime.FramePerSecondUpdated) _appBar?.UpdateFps(drawTime.FramePerSecond, drawTime.TimePerFrame);
  }

  /// <summary>
  /// Saves the settings right after options were applied (Options panel), so applied options survive a crash.
  /// </summary>
  /// <param name="sender">Options service.</param>
  /// <param name="options">Applied options.</param>
  private void OnOptionsChanged(object? sender, DatOptions options)
  {
    SaveSettings();
  }

  /// <summary>
  /// Saves the editor settings once, with every section taken from the current state: the level generation forms,
  /// the basic UI state (open overlay, view toggles), the options in effect, the window placement, the camera pose,
  /// the selected machinima animation and the Maps panel's tab, directory and map imported last.
  /// Does nothing when the UI was never built.
  /// </summary>
  private void SaveSettings()
  {
    if (_settingsService == null || _levelRealService == null || _renderingEffectsService == null || _sceneLightingService == null)
      return; // UI never built: nothing to save

    DatEditorSettings settings = _loadedSettings with
    {
      LevelGen = _gumLevelGenPanel?.CaptureSettings() ?? _loadedSettings.LevelGen,
      Ui = UiStateSettings.Capture(_overlaySwitcher.Current, _levelRealService.DebugOverlayVisible,
                                   _levelRealService.DebugOverlayParts, _levelRealService.RealizerChoices,
                                   _renderingEffectsService.Effects, _sceneLightingService.Lighting, _levelRealService.HeightLimit,
                                   _levelRealService.Wear),
      Options = _optionsService?.Current ?? _loadedSettings.Options,
      Window = _windowService?.CapturePlacement() ?? _loadedSettings.Window,
      Camera = _camera?.CapturePose(_loadedSettings.Camera) ?? _loadedSettings.Camera,
      Machinima = _machinimaHandler?.CaptureSettings() ?? _loadedSettings.Machinima,
      Maps = _maps?.Capture() ?? _loadedSettings.Maps,
    };
    if (_settingsService.Save(settings)) _loadedSettings = settings;
  }

  /// <summary>
  /// Builds the Gum UI once, as soon as Gum is initialized (by <c>LostInLimboEditor</c>).
  /// </summary>
  /// <exception cref="InvalidOperationException">A required service is not registered.</exception>
  private void EnsureGumUiBuilt()
  {
    if (_uiBuilt) return; // already built
    if (!GumService.Default.IsInitialized) return; // Gum not ready yet; retry next frame

    ISystemInfoService systemInfo = Game.Services.GetService<ISystemInfoService>()
      ?? throw new InvalidOperationException("ISystemInfoService was not registered.");
    ILevelGenService levelGenService = Game.Services.GetService<ILevelGenService>()
      ?? throw new InvalidOperationException("ILevelGenService was not registered.");
    ISettingsService settingsService = Game.Services.GetService<ISettingsService>()
      ?? throw new InvalidOperationException("ISettingsService was not registered.");
    ILevelRealService levelRealService = Game.Services.GetService<ILevelRealService>()
      ?? throw new InvalidOperationException("ILevelRealService was not registered.");
    IRenderingEffectsService renderingEffectsService = Game.Services.GetService<IRenderingEffectsService>()
      ?? throw new InvalidOperationException("IRenderingEffectsService was not registered.");
    ISceneLightingService sceneLightingService = Game.Services.GetService<ISceneLightingService>()
      ?? throw new InvalidOperationException("ISceneLightingService was not registered.");
    UiModalState modalState = Game.Services.GetService<UiModalState>()
      ?? throw new InvalidOperationException("UiModalState was not registered.");
    IOptionsService optionsService = Game.Services.GetService<IOptionsService>()
      ?? throw new InvalidOperationException("IOptionsService was not registered.");
    IWindowService windowService = Game.Services.GetService<IWindowService>()
      ?? throw new InvalidOperationException("IWindowService was not registered.");
    MchPlaybackState machinima = Game.Services.GetService<MchPlaybackState>()
      ?? throw new InvalidOperationException("MchPlaybackState was not registered.");
    MchLibrary machinimaLibrary = Game.Services.GetService<MchLibrary>()
      ?? throw new InvalidOperationException("MchLibrary was not registered.");
    GameInput gameInput = Game.Services.GetService<GameInput>()
      ?? throw new InvalidOperationException("GameInput was not registered.");
    IMapFileService mapFiles = Game.Services.GetService<IMapFileService>()
      ?? throw new InvalidOperationException("IMapFileService was not registered.");

    // Set before building: a build that fails part-way must not run again and add duplicates.
    _uiBuilt = true;
    _settingsService = settingsService;
    _levelRealService = levelRealService;
    _renderingEffectsService = renderingEffectsService;
    _sceneLightingService = sceneLightingService;
    _optionsService = optionsService;
    _windowService = windowService;

    // Basic UI state of the last session. The view toggles go first: the view toolbar reads them when built.
    _loadedSettings = settingsService.Load();
    levelRealService.DebugOverlayVisible = _loadedSettings.Ui.DebugOverlayVisible;
    levelRealService.DebugOverlayParts = UiStateSettings.RestoreDebugOverlayParts(_loadedSettings.Ui);
    levelRealService.HeightLimit = _loadedSettings.Ui.HeightLimit;
    levelRealService.Wear = UiStateSettings.RestoreWear(_loadedSettings.Ui);
    levelRealService.RestoreRealizerChoices(_loadedSettings.Ui.Realizers);
    renderingEffectsService.Effects = UiStateSettings.RestoreRenderingEffects(_loadedSettings.Ui);
    sceneLightingService.Lighting = UiStateSettings.RestoreSceneLighting(_loadedSettings.Ui);

    // Camera pose of the last session, applied as soon as the camera exists (see Update).
    _camera = new UiCameraHandling(SceneSystem, machinima, _loadedSettings.Camera);

    // Options of the last session, through the same entry point as the Options panel's Apply. Before subscribing to
    // Changed, so restoring them does not rewrite the file; before the main menu, so its panel shows them.
    optionsService.Apply(_loadedSettings.Options);
    optionsService.Changed += OnOptionsChanged;

    // Machinima animations and the selection of the last session (F12 plays it even before the panel is opened).
    // The UI is hidden during playback once the parts it handles exist (see AttachUi below).
    var machinimaHandler = new UiMachinimaHandler(machinima, machinimaLibrary);
    _machinimaHandler = machinimaHandler;
    machinimaHandler.RestoreSelection(_loadedSettings.Machinima);

    // World labels first, so the app bar, overlays and toolbars are drawn over them. Their script is added in code
    // (not in the scene) with a priority that runs it after the camera controller.
    var worldLabels = new GumWorldLabels();
    worldLabels.Build();
    _worldLabels = worldLabels;
    var worldLabelsScript = new WorldLabelsScript { Priority = WorldLabelsScript.AfterCameraPriority };
    worldLabelsScript.Initialize(levelRealService, worldLabels);
    Entity.Add(worldLabelsScript);

    // Then the notice about a theme catalog that can't be used, in the middle of the 3D view.
    var catalogNotice = new GumCatalogNotice(levelGenService);
    catalogNotice.Build();
    _catalogNotice = catalogNotice;

    // The height slider at the right edge, which shows only while nothing lies over the level.
    var heightSliderModel = new HeightSliderModel(levelRealService, _overlaySwitcher, modalState, machinima);
    var heightSlider = new GumHeightSlider(heightSliderModel);
    heightSlider.Build();
    _heightSlider = heightSlider;

    var appBar = new GumAppBar(systemInfo);
    appBar.Build();
    _appBar = appBar;

    var levelGenPanel = new GumLevelGenPanel(levelGenService, settingsService, levelRealService);
    levelGenPanel.Build();
    _gumLevelGenPanel = levelGenPanel;
    _overlaySwitcher.Register(EnOverlay.LevelGen, levelGenPanel);
    // Lets tools (world inspection) operate generation through the panel.
    Game.Services.AddService<ILevelGenControl>(levelGenPanel.Control);

    // Raw keys: the graph pans with WASD only while the pointer is over it, and claims the
    // keyboard from gameplay meanwhile (see IClaimsKeyboardWhileHovered).
    var levelInfoPanel = new GumLevelInfoPanel(levelGenService, key => Input.IsKeyDown(key));
    levelInfoPanel.Build();
    _gumLevelInfoPanel = levelInfoPanel;
    _overlaySwitcher.Register(EnOverlay.LevelInfo, levelInfoPanel);

    // Asks before deleting an animation or overwriting a map file, and shows problems of map files and settings; modal
    // (Gum's modal root) while open.
    var confirmDialog = new GumConfirmDialog(modalState);
    confirmDialog.Build();

    var machinimaPanel = new GumMachinimaPanel(machinimaLibrary, machinima, confirmDialog);
    machinimaPanel.Build();
    _gumMachinimaPanel = machinimaPanel;
    _overlaySwitcher.Register(EnOverlay.Machinima, machinimaPanel);

    // Toolbars last, so they are drawn over the overlays' full-window roots. The view toolbar after the editor
    // toolbar: its dropdown opens over the editor toolbar.
    // The menu button reads _mainMenu when clicked: the menu is built below.
    new GumEditorToolbar(_overlaySwitcher, () => _mainMenu?.Open()).Build();
    _viewToolbar = new GumViewToolbar(levelRealService, renderingEffectsService, sceneLightingService);
    _viewToolbar.Build();
    machinimaHandler.AttachUi(_viewToolbar, worldLabels);

    // Main menu: closed until Esc or the menu button; while open it lives in Gum's modal root, above everything else.
    // Scripts see the game as IGame; Exit lives on GameBase.
    GameBase game = Game as GameBase
      ?? throw new InvalidOperationException("The running game does not derive from GameBase; cannot quit from the main menu.");
    // Maps panel state: imports go through the level generation panel (it knows about runs and loops); the confirm
    // dialog asks before overwriting and shows problems.
    var maps = new MapsPanelModel(mapFiles, levelGenService.World, levelGenPanel, confirmDialog.State);
    maps.Restore(_loadedSettings.Maps);
    maps.LastImportedForgotten += (_, _) => SaveSettings();
    _maps = maps;
    var mainMenu = new GumMainMenu(modalState, optionsService, windowService, maps, game.Exit);
    mainMenu.Build();
    _mainMenu = mainMenu;
    // Lets tools (world inspection) see and answer what is open.
    Game.Services.AddService<IEditorUiControl>(new EditorUiControl(
      mainMenu, confirmDialog.State, _overlaySwitcher, machinima, levelInfoPanel.FindGraphView, () => maps.LastImportedFile));

    // Keyboard shortcuts, once everything they drive exists.
    _keyboard = new UiKeyboardHandler(Input, gameInput, _overlaySwitcher, mainMenu, confirmDialog, levelGenPanel,
                                      _viewToolbar, heightSliderModel, machinima, levelRealService);

    // Reopen the overlay of the last session; the editor toolbar follows through CurrentChanged.
    _overlaySwitcher.Show(UiStateSettings.RestoreOverlay(_loadedSettings.Ui));

    // Last, over the finished UI: tell the user when the settings file could not be read completely.
    if (settingsService.LoadIssues is { } issues) SettingsIssuesNotice.Show(confirmDialog.State, issues);

    // The level of the last session: read on a worker, shown by the Maps panel state in a later update.
    maps.LoadLastImported();
  }
}
