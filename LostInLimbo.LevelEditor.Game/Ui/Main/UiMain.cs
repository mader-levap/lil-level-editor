using System;
using Gum;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal;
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
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;
using LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Games;
using Stride.Input;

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
  /// <summary>Key that generates one map with the next seed (see <see cref="GumLevelGenPanel.QuickGenerate"/>).</summary>
  private const Keys QuickGenerateKey = Keys.F5;

  /// <summary>Key that, with Ctrl (and without Alt), toggles the 3D debug overlay (see <see cref="GumViewToolbar.ToggleDebugOverlay"/>).</summary>
  private const Keys DebugOverlayKey = Keys.D;

  /// <summary>Key that closes the main menu or the open overlay, or opens the main menu (see <see cref="EscapeKeyRouter"/>).</summary>
  private const Keys EscapeKey = Keys.Escape;

  /// <summary>Key that confirms the open confirmation dialog.</summary>
  private const Keys ConfirmKey = Keys.Enter;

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

  /// <summary>View toolbar (debug overlay button); null until the Gum UI is built.</summary>
  private GumViewToolbar? _viewToolbar;

  /// <summary>Capture-gated keyboard reads for shortcuts; null until the Gum UI is built.</summary>
  private GameInput? _gameInput;

  /// <summary>Modal main menu; null until the Gum UI is built.</summary>
  private GumMainMenu? _mainMenu;

  /// <summary>Modal confirmation dialog (asked before deleting an animation); null until the Gum UI is built.</summary>
  private GumConfirmDialog? _confirmDialog;

  /// <summary>Debug overlay labels pinned to 3D points; null until the Gum UI is built.</summary>
  private GumWorldLabels? _worldLabels;

  /// <summary>Machinima animation files and selection; null until the Gum UI is built. Its selection is saved.</summary>
  private MchLibrary? _machinimaLibrary;

  /// <summary>Hides the UI during machinima playback, except the world labels.</summary>
  private readonly PlaybackUiHider<GraphicalUiElement> _playbackHider = new();

  /// <summary>Editor settings service; null until the Gum UI is built. The only writer of the settings file.</summary>
  private ISettingsService? _settingsService;

  /// <summary>Level realization (debug overlay toggle); null until the Gum UI is built.</summary>
  private ILevelRealService? _levelRealService;

  /// <summary>User options; null until the Gum UI is built. Restored from the settings file at startup, saved on Apply.</summary>
  private IOptionsService? _optionsService;

  /// <summary>Window service (window placement for saving, monitor info for the Graphics tab); null until the UI is built.</summary>
  private IWindowService? _windowService;

  /// <summary>Machinima playback flag; null until the Gum UI is built. The UI hides while a machinima plays.</summary>
  private MchPlaybackState? _machinima;

  /// <summary>
  /// Main camera transform, found once it is available (see <see cref="EnsureMainCameraResolved"/>); null until then.
  /// Kept so the pose can be saved on shutdown, when the compositor's camera slot may already be empty.
  /// </summary>
  private TransformComponent? _mainCamera;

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
    // Shutdown: keep the level generation forms, the basic UI state, the options and the camera pose for the next start.
    if (_optionsService != null) _optionsService.Changed -= OnOptionsChanged;
    if (_machinima != null) _machinima.IsPlayingChanged -= OnMachinimaPlayingChanged;
    SaveSettings();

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

    // Camera where the last session left it, as soon as the camera exists. Generation frames the camera only when the
    // user starts a run, so nothing moves it away again at startup.
    EnsureMainCameraResolved();

    UpdateKeys();
    _viewToolbar?.Update();

    float deltaSeconds = (float)Game.UpdateTime.Elapsed.TotalSeconds;
    _gumLevelGenPanel?.Update(deltaSeconds);
    _gumLevelInfoPanel?.Update(deltaSeconds);

    // Rendered frames, not update ticks. Stride averages them and recalculates about once per second.
    GameTime drawTime = Game.DrawTime;
    if (drawTime.FramePerSecondUpdated) _appBar?.UpdateFps(drawTime.FramePerSecond, drawTime.TimePerFrame);
  }

  /// <summary>
  /// Check keys.
  /// </summary>
  private void UpdateKeys()
  {
    // Raw key, not gated by keyboard capture: Esc closes the open overlay even while one of its
    // text boxes or dropdowns has the keyboard (hiding an overlay releases its focus and popups).
    // Before F5, so a menu opened this frame already blocks it. During machinima playback it stops the playback.
    if (Input.IsKeyPressed(EscapeKey)) HandleEscapeKey();

    // Raw key: Enter confirms the open confirmation dialog (it holds no text box that could want the key).
    if (Input.IsKeyPressed(ConfirmKey) && _confirmDialog?.IsOpen == true) _confirmDialog.Confirm();

    // Raw key, not gated by keyboard capture: F5 types nothing, and the capture would also
    // block it while the pointer is over the level graph. Before the panels' Update, so the
    // new run is polled this frame already. Ignored while the modal main menu is open.
    // Also ignored during machinima playback: regenerating would move the level out from under the camera path.
    if (Input.IsKeyPressed(QuickGenerateKey) && _mainMenu?.IsOpen != true && _confirmDialog?.IsOpen != true
        && _machinima?.IsPlaying != true)
      _gumLevelGenPanel?.QuickGenerate();

    // Ctrl+D toggles the 3D debug overlay. Read through GameInput, so it is ignored while typing in a text box, while a
    // modal (menu, dialog) is open, or while the pointer is over an element that uses keys (the level graph pans on D).
    // Ctrl+Alt+D is not taken: on some keyboard layouts Ctrl+Alt is AltGr, which types characters.
    if (Input.IsKeyPressed(DebugOverlayKey) && _gameInput?.IsKeyDown(DebugOverlayKey) == true
        && _gameInput.IsCtrlDown() && !_gameInput.IsAltDown())
      _viewToolbar?.ToggleDebugOverlay();
  }

  /// <summary>
  /// Handles an Esc press: stops a playing machinima, else cancels the confirmation dialog, else closes the main menu,
  /// else closes the open toolbar dropdown, else closes the open overlay, else opens the main menu.
  /// </summary>
  private void HandleEscapeKey()
  {
    EnEscapeAction action = EscapeKeyRouter.Decide(
      _mainMenu?.IsOpen == true, _overlaySwitcher.Current != EnOverlay.None, _machinima?.IsPlaying == true,
      _confirmDialog?.IsOpen == true, _viewToolbar?.IsDropDownOpen == true);
    switch (action)
    {
      case EnEscapeAction.StopMachinima: _machinima?.RequestStop(); break;
      case EnEscapeAction.CancelDialog: _confirmDialog?.Cancel(); break;
      case EnEscapeAction.MenuBack: _mainMenu?.Back(); break;
      case EnEscapeAction.CloseDropDown: _viewToolbar?.CloseDropDown(); break;
      case EnEscapeAction.CloseOverlay: _overlaySwitcher.CloseCurrent(); break;
      case EnEscapeAction.OpenMenu: _mainMenu?.Open(); break;
    }
  }

  /// <summary>
  /// Saves the editor settings once, with every section taken from the current state: the level generation forms,
  /// the basic UI state (open overlay, view toggles), the options in effect, the window placement, the camera pose and
  /// the selected machinima animation.
  /// Does nothing when the UI was never built.
  /// </summary>
  private void SaveSettings()
  {
    if (_settingsService == null || _levelRealService == null) return; // UI never built: nothing to save

    DatEditorSettings settings = _loadedSettings with
    {
      LevelGen = _gumLevelGenPanel?.CaptureSettings() ?? _loadedSettings.LevelGen,
      Ui = UiStateSettings.Capture(_overlaySwitcher.Current, _levelRealService.DebugOverlayVisible,
                                   _levelRealService.DebugOverlayParts),
      Options = _optionsService?.Current ?? _loadedSettings.Options,
      Window = _windowService?.CapturePlacement() ?? _loadedSettings.Window,
      Camera = CaptureCameraPose(),
      Machinima = _machinimaLibrary == null
        ? _loadedSettings.Machinima
        : new DatMachinimaSettings { SelectedAnimation = _machinimaLibrary.SelectedFileName },
    };
    if (_settingsService.Save(settings)) _loadedSettings = settings;
  }

  #region Camera pose

  /// <summary>
  /// Captures the main camera pose for saving.
  /// </summary>
  /// <returns>
  /// The current pose; the previously saved one while a machinima plays (a scripted shot is not the user's view) or
  /// when there is no camera.
  /// </returns>
  private DatCameraPose CaptureCameraPose()
  {
    if (_machinima?.IsPlaying == true) return _loadedSettings.Camera;

    // The transform found while running: on shutdown the compositor's camera slot may already be empty.
    TransformComponent? camera = _mainCamera ?? FindMainCamera();
    if (camera == null)
    {
      Log.Warning("Settings: No main camera was found; the camera pose of the last session is kept.");
      return _loadedSettings.Camera;
    }
    return CameraPoseSettings.Capture(camera.Position, camera.Rotation);
  }

  /// <summary>
  /// Finds the main camera once it is available (it may not be in the compositor's slot yet when the UI is built),
  /// remembers it for saving, and then moves it to the pose saved by the last session.
  /// </summary>
  private void EnsureMainCameraResolved()
  {
    if (_mainCamera != null || !_uiBuilt) return; // already resolved, or settings not loaded yet
    TransformComponent? camera = FindMainCamera();
    if (camera == null) return; // retry next frame
    _mainCamera = camera;
    RestoreCameraPose(camera, _loadedSettings.Camera);
  }

  /// <summary>
  /// Moves the main camera to the saved pose; does nothing when none was saved or it is unusable.
  /// </summary>
  /// <param name="camera">Main camera transform.</param>
  /// <param name="pose">Saved pose.</param>
  private void RestoreCameraPose(TransformComponent camera, DatCameraPose pose)
  {
    if (!CameraPoseSettings.TryRestore(pose, out Vector3 position, out Quaternion rotation))
    {
      if (pose.HasPose) Log.Warning("Settings: The saved camera pose is not usable; the camera keeps its scene pose.");
      return;
    }

    camera.Position = position;
    camera.Rotation = rotation;
  }

  /// <summary>
  /// Finds the transform of the main camera.
  /// </summary>
  /// <returns>The transform, or null when the compositor has no camera.</returns>
  private TransformComponent? FindMainCamera()
  {
    // Same lookup as LevelRealService.FrameCamera, WorldLabelsScript and MchPlayerScript: the compositor's first camera slot.
    var compositor = SceneSystem.GraphicsCompositor;
    CameraComponent? camera = compositor?.Cameras.Count > 0 ? compositor.Cameras[0].Camera : null;
    return camera?.Entity?.Transform;
  }

  #endregion

  /// <summary>
  /// Scans the machinima folder and selects the animation saved by the last session; a file that is gone is reported
  /// and leaves nothing selected.
  /// </summary>
  /// <param name="library">Machinima library.</param>
  /// <param name="settings">Saved machinima section.</param>
  private void RestoreMachinimaSelection(MchLibrary library, DatMachinimaSettings settings)
  {
    library.Rescan();
    if (string.IsNullOrWhiteSpace(settings.SelectedAnimation)) return;
    if (!library.Select(settings.SelectedAnimation))
      Log.Warning($"Settings: The selected machinima animation \"{settings.SelectedAnimation}\" was not found in \"{library.FolderPath}\".");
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
  /// Hides the Gum UI while a machinima plays (clean frames for recording) and shows it again afterwards. The debug
  /// overlay's world labels are kept: they follow the overlay as usual (Ctrl+D), like its 3D geometry.
  /// </summary>
  /// <param name="sender">Playback state.</param>
  /// <param name="isPlaying">Whether a machinima plays now.</param>
  private void OnMachinimaPlayingChanged(object? sender, bool isPlaying)
  {
    // Per element, not the whole root: hiding the root would hide the world labels too (they are one of its children).
    if (isPlaying)
    {
      _viewToolbar?.CloseDropDown();
      GraphicalUiElement? labels = _worldLabels?.Container;
      _playbackHider.Hide(GumService.Default.Root.Children, element => element.Visible,
        (element, visible) => element.Visible = visible, element => ReferenceEquals(element, labels));
    }
    else
    {
      _playbackHider.Restore((element, visible) => element.Visible = visible);
    }

    GumService.Default.PopupRoot.Visible = !isPlaying;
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

    // Set before building: a build that fails part-way must not run again and add duplicates.
    _uiBuilt = true;
    _settingsService = settingsService;
    _levelRealService = levelRealService;
    _optionsService = optionsService;
    _windowService = windowService;
    _machinima = machinima;
    machinima.IsPlayingChanged += OnMachinimaPlayingChanged;
    _machinimaLibrary = machinimaLibrary;
    _gameInput = gameInput;

    // Basic UI state of the last session. The debug overlay flag and parts go first: the view toolbar reads them when built.
    _loadedSettings = settingsService.Load();
    levelRealService.DebugOverlayVisible = _loadedSettings.Ui.DebugOverlayVisible;
    levelRealService.DebugOverlayParts = UiStateSettings.RestoreDebugOverlayParts(_loadedSettings.Ui);

    // Options of the last session, through the same entry point as the Options panel's Apply. Before subscribing to
    // Changed, so restoring them does not rewrite the file; before the main menu, so its panel shows them.
    optionsService.Apply(_loadedSettings.Options);
    optionsService.Changed += OnOptionsChanged;

    // Machinima animations and the selection of the last session (F12 plays it even before the panel is opened).
    RestoreMachinimaSelection(machinimaLibrary, _loadedSettings.Machinima);

    // World labels first, so the app bar, overlays and toolbars are drawn over them. Their script is added in code
    // (not in the scene) with a priority that runs it after the camera controller.
    var worldLabels = new GumWorldLabels();
    worldLabels.Build();
    _worldLabels = worldLabels;
    var worldLabelsScript = new WorldLabelsScript { Priority = WorldLabelsScript.AfterCameraPriority };
    worldLabelsScript.Initialize(levelRealService, worldLabels);
    Entity.Add(worldLabelsScript);

    var appBar = new GumAppBar(systemInfo);
    appBar.Build();
    _appBar = appBar;

    var levelGenPanel = new GumLevelGenPanel(levelGenService, settingsService, levelRealService);
    levelGenPanel.Build();
    _gumLevelGenPanel = levelGenPanel;
    _overlaySwitcher.Register(EnOverlay.LevelGen, levelGenPanel);

    // Raw keys: the graph pans with WASD only while the pointer is over it, and claims the
    // keyboard from gameplay meanwhile (see IClaimsKeyboardWhileHovered).
    var levelInfoPanel = new GumLevelInfoPanel(levelGenService, key => Input.IsKeyDown(key));
    levelInfoPanel.Build();
    _gumLevelInfoPanel = levelInfoPanel;
    _overlaySwitcher.Register(EnOverlay.LevelInfo, levelInfoPanel);

    // Asked before deleting an animation; modal (Gum's modal root) while open.
    var confirmDialog = new GumConfirmDialog(modalState);
    confirmDialog.Build();
    _confirmDialog = confirmDialog;

    var machinimaPanel = new GumMachinimaPanel(machinimaLibrary, machinima, confirmDialog);
    machinimaPanel.Build();
    _gumMachinimaPanel = machinimaPanel;
    _overlaySwitcher.Register(EnOverlay.Machinima, machinimaPanel);

    // Toolbars last, so they are drawn over the overlays' full-window roots. The view toolbar after the editor
    // toolbar: its dropdown opens over the editor toolbar.
    // The menu button reads _mainMenu when clicked: the menu is built below.
    new GumEditorToolbar(_overlaySwitcher, () => _mainMenu?.Open()).Build();
    _viewToolbar = new GumViewToolbar(levelRealService);
    _viewToolbar.Build();

    // Main menu: closed until Esc; while open it lives in Gum's modal root, above everything else.
    // Scripts see the game as IGame; Exit lives on GameBase.
    GameBase game = Game as GameBase
      ?? throw new InvalidOperationException("The running game does not derive from GameBase; cannot quit from the main menu.");
    var mainMenu = new GumMainMenu(modalState, optionsService, windowService, game.Exit);
    mainMenu.Build();
    _mainMenu = mainMenu;

    // Reopen the overlay of the last session; the editor toolbar follows through CurrentChanged.
    _overlaySwitcher.Show(UiStateSettings.RestoreOverlay(_loadedSettings.Ui));
  }
}
