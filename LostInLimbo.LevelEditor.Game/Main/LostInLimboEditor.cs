using System;
using System.IO;
using System.Threading.Tasks;
using Gum;
using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Extra.Screenshot;
using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.FrameRate;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelEditor.Services.Lighting.Sun;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Settings;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Services.SystemInfo;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using LostInLimbo.LevelEditor.Ui.Main;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Games;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Main;

/// <summary>
/// Level editor entry point and composition root of the application: registers global
/// services, initializes Gum and applies the editor theme.
/// </summary>
/// <remarks>The Gum UI itself is built later by the <c>UiMain</c> script.</remarks>
public sealed class LostInLimboEditor : Game
{
  /// <summary>How often an open tooltip asks for its text again, if that can change (<see cref="GumUiFactory.SetLiveToolTip"/>).</summary>
  private static readonly TimeSpan LiveToolTipInterval = TimeSpan.FromMilliseconds(100);

  /// <summary>Folder of the editor's per-user data, under the user's local application data.</summary>
  private static readonly string[] UserDataFolders = ["LostInLimbo", "LevelEditor"];

  /// <summary>File name of the editor settings.</summary>
  private const string SettingsFileName = "editor-settings.json";

  /// <summary>Folder of the machinima animation files, next to the settings file.</summary>
  private const string MachinimaFolderName = "Machinima";

  /// <summary>Default folder of the map files, next to the settings file.</summary>
  private const string MapsFolderName = "Maps";

  /// <summary>Percent of a scale of 1.</summary>
  private const float PercentPerUnit = 100f;

  /// <summary>Whether Gum has been initialized against the live compositor.</summary>
  private bool _gumInitialized;

  /// <summary>Ambient occlusion of the 3D view; null until the compositor is loaded, which also releases it.</summary>
  private OcclusionFeature? _occlusion;

  /// <summary>Shares out the room for the shadows of lamps and holds their light profiles; null until the compositor is loaded.</summary>
  private LampLighting? _lamps;

  /// <summary>Dims the sky's light indoors; null until the compositor is loaded, which also releases it.</summary>
  private SkyLightRenderer? _skyLight;

  /// <summary>Level realization service; holds GPU resources, disposed in <see cref="Destroy"/>.</summary>
  private LevelRealService? _levelRealService;

  /// <summary>Window service; attached to the window in <see cref="BeginRun"/>, disposed in <see cref="Destroy"/>.</summary>
  private WindowService? _windowService;

  /// <summary>Applies the frame rate options; created in <see cref="BeginRun"/>, disposed in <see cref="Destroy"/>.</summary>
  private FrameRateLimiter? _frameRateLimiter;

  /// <summary>
  /// Local HTTP endpoint for inspecting the generated world and operating the editor (Extra/Inspect); created in Debug
  /// builds only, disposed in <see cref="Destroy"/>.
  /// </summary>
  private WorldInspectServer? _inspectServer;

  /// <summary>Takes pictures for the world inspection; null in Release builds and before Gum is initialized.</summary>
  private ScreenshotService? _screenshots;

  /// <summary>Applies the UI scale option to Gum; created once Gum is initialized.</summary>
  private GumUiScaler? _uiScaler;

  /// <summary>Ends a press of the left mouse button when the window loses focus; created once Gum is initialized.</summary>
  private LostPressGuard? _lostPressGuard;

  /// <summary>
  /// Settings read at startup for the window (size before the window is created, position and mode once it exists) and
  /// the frame rate. The rest of the settings is loaded and applied by <c>UiMain</c>.
  /// </summary>
  private DatEditorSettings _startupSettings = DatEditorSettings.Default;

  /// <summary>
  /// Creates the editor. The window stays hidden until <see cref="BeginRun"/> has placed it.
  /// </summary>
  public LostInLimboEditor()
  {
    // Stride shows the window as soon as it is created, before Initialize and BeginRun, so restoring the saved
    // position and window mode there made the window jump. It is shown at the end of BeginRun instead.
    MakeWindowVisibleOnRun = false;
  }

  /// <summary>
  /// Sets up the threads that work on frames, and the window once the game runs, while it is still hidden: title from <see cref="ISystemInfoService"/>,
  /// fixed size (only the Graphics options change it), saved position and window mode. Then shows it; from now on the
  /// window service and the frame rate limiter apply graphics options.
  /// </summary>
  protected override void BeginRun()
  {
    base.BeginRun();
    FrameThreads.Apply();
    try
    {
      Window.Title = Services.GetService<ISystemInfoService>()?.GetName() ?? SystemInfoService.UnknownValue;
      // Only the Graphics options size the window; dragging its edges would bypass them.
      Window.AllowUserResizing = false;

      IOptionsService options = Services.GetService<IOptionsService>()
        ?? throw new InvalidOperationException("IOptionsService was not registered.");
      _windowService?.Attach(Window, GraphicsDevice, options, _startupSettings.Window, _startupSettings.Options.Graphics);
      _frameRateLimiter = new FrameRateLimiter(
        options,
        _startupSettings.Options.Graphics,
        WindowMinimumUpdateRate,
        MinimizedMinimumUpdateRate,
        setLimitOnDefocus: limit => TreatNotFocusedLikeMinimized = limit,
        setVSync: vSync => GraphicsDeviceManager.SynchronizeWithVerticalRetrace = vSync);
    }
    finally
    {
      // Shown even when setting up failed, so the app never runs invisibly.
      Window.Visible = true;
    }
  }

  /// <summary>
  /// Resolves the settings file path: the only place that knows the machine location.
  /// </summary>
  /// <returns>Full path of the settings file in the user's local application data.</returns>
  private static string ResolveSettingsPath()
  {
    string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    return Path.Combine([localAppData, .. UserDataFolders, SettingsFileName]);
  }

  /// <summary>
  /// Resolves the machinima folder: the <see cref="MachinimaFolderName"/> folder next to the settings file.
  /// </summary>
  /// <returns>Full path of the folder holding the animation files.</returns>
  private static string ResolveMachinimaFolder() => ResolveUserFolder(MachinimaFolderName);

  /// <summary>
  /// Resolves a folder next to the settings file.
  /// </summary>
  /// <param name="name">Folder name.</param>
  /// <returns>Full path of the folder.</returns>
  private static string ResolveUserFolder(string name)
  {
    string settingsFolder = Path.GetDirectoryName(ResolveSettingsPath())
      ?? throw new InvalidOperationException("The settings file path has no folder.");
    return Path.Combine(settingsFolder, name);
  }

  /// <summary>
  /// Reads the settings needed for creating the window and registers the global services. Runs before the window, the
  /// graphics device and most engine systems exist.
  /// </summary>
  protected override void PrepareContext()
  {
    base.PrepareContext();

    // Skip the startup splash: an editor should open immediately, and the splash
    // path loads the graphics compositor asynchronously (Gum must register its
    // scene renderer on the real compositor, not the SceneSystem placeholder).
    SceneSystem.SplashScreenUrl = null;

    // Saved windowed size, set here so the window is created at that size (no visible resize; after base.PrepareContext,
    // which copies the GameSettings asset's size). Must not set IsFullScreen: Stride's fullscreen throws on Direct3D 12.
    var settingsService = new SettingsService(ResolveSettingsPath());
    _startupSettings = settingsService.Load();
    DatGraphicsOptions graphics = _startupSettings.Options.Graphics;
    GraphicsDeviceManager.PreferredBackBufferWidth = graphics.WindowedWidth;
    GraphicsDeviceManager.PreferredBackBufferHeight = graphics.WindowedHeight;

    // Register global services here.
    Services.AddService<ISystemInfoService>(new SystemInfoService());
    // Reads the files of a theme catalog when it is first needed, starting with the one picked last. Broken files don't stop the
    // editor; a panel and the status log say what is wrong with them.
    var catalogs = new CatalogLibrary(ThemeCatalogs.All, CatalogFiles.Load, _startupSettings.LevelGen.Catalog);
    var levelGenService = new LevelGenService(catalogs);
    Services.AddService<ILevelGenService>(levelGenService);
    Services.AddService<ISettingsService>(settingsService);
    // User options in effect (mouse sensitivity, ...); applied by UiMain at startup and later from the Options panel.
    var optionsService = new OptionsService();
    Services.AddService<IOptionsService>(optionsService);
    // Applies the graphics options to the window; attached to the window in BeginRun.
    _windowService = new WindowService();
    Services.AddService<IWindowService>(_windowService);
    // Resolves the scene system, graphics device and content manager itself on first use (not registered yet here).
    _levelRealService = new LevelRealService(Services);
    Services.AddService<ILevelRealService>(_levelRealService);
    // Told by the level realization what is shown. The compositor is loaded before the first level is.
    Services.AddService<ISkyLightService>(new SkyLightService(
      light => { if (_skyLight != null) _skyLight.Light = light; }, new SkyLightCalculation()));
    // Effects of the 3D view. The compositor isn't loaded yet; UiMain sets the saved effects once the UI is built.
    var renderingEffects = new RenderingEffectsService(
      () => _occlusion?.Effect, () => PostEffectsFinder.Find(SceneSystem.GraphicsCompositor?.Game)?.LensFlare, () => _lamps, () => _skyLight);
    Services.AddService<IRenderingEffectsService>(renderingEffects);
    // Daylight, darkbox or bloodbox; UiMain sets the saved choice, too.
    var sceneLighting = new SceneLightingService(() => SceneSystem.SceneInstance?.RootScene, () => SceneSystem.GraphicsCompositor?.Game);
    Services.AddService<ISceneLightingService>(sceneLighting);

    // Set while a modal UI (main menu, dialog) is open; gameplay input and hotkeys are ignored meanwhile.
    var modalState = new UiModalState();
    Services.AddService(modalState);

    // Set while a machinima plays (Extra/Machinima): the camera controller ignores input and the UI hides.
    var playbackState = new MchPlaybackState();
    Services.AddService(playbackState);
    // Machinima animation files (JSON) and the selected one; scanned when the UI is built (UiMain).
    var machinimaLibrary = new MchLibrary(ResolveMachinimaFolder());
    Services.AddService(machinimaLibrary);
    // Reads and writes map files (Maps panel).
    var mapFileService = new MapFileService(ResolveUserFolder(MapsFolderName));
    Services.AddService<IMapFileService>(mapFileService);

#if DEBUG
    // Lets tools (and the LostInLimbo.LevelEditor.Mcp server) read the generated world and operate the editor; never in
    // Release builds. The controls are registered by UiMain once the UI is built.
    _inspectServer = new WorldInspectServer(levelGenService, ReadMainCameraPose, new InspectHost
    {
      FindLevelGen = () => Services.GetService<ILevelGenControl>(),
      FindUi = () => Services.GetService<IEditorUiControl>(),
      FindScreenshots = () => _screenshots,
      LevelReal = _levelRealService,
      MoveCamera = MoveMainCamera,
      ReadLens = ReadMainCameraLens,
      RenderingEffects = renderingEffects,
      SceneLighting = sceneLighting,
      Options = optionsService,
      Window = _windowService,
      IsModalOpen = () => modalState.IsOpen,
      MachinimaLibrary = machinimaLibrary,
      MachinimaPlayback = playbackState,
      ReadMap = mapFileService.Read,
      ListMaps = folder => mapFileService.List(folder ?? mapFileService.Resolve(null).Directory),
      ReadApp = DescribeApp,
      Quit = Exit,
    });
    _inspectServer.Start();
#endif

    // Gameplay keyboard input. InputManager does not exist yet during PrepareContext
    // (Game.Initialize creates it later), so it is resolved lazily on every query.
    // The keyboard is captured while a Gum text box or an open dropdown list has it, while the pointer is over an
    // element that uses keys (both null-safe before Gum init), and while a modal UI is open.
    Services.AddService(new GameInput(
      hasKeyboard: () => Services.GetService<InputManager>()?.HasKeyboard ?? false,
      isKeyDown: key => Services.GetService<InputManager>()?.IsKeyDown(key) ?? false,
      isKeyboardCaptured: () => modalState.IsOpen || GumFocus.IsKeyboardCaptured()));
  }

  /// <summary>
  /// Loads content (runs as a script task after game systems, including SceneSystem,
  /// have loaded the compositor).
  /// </summary>
  /// <returns>Base load task.</returns>
  protected override Task LoadContent()
  {
    EnsureGumInitialized();
    return base.LoadContent();
  }

  /// <summary>
  /// Called every tick.
  /// </summary>
  /// <param name="gameTime">Game time.</param>
  protected override void Update(GameTime gameTime)
  {
    // Fallback if LoadContent ran before the compositor was ready (e.g. splash
    // re-enabled later): initialize on the first frame that has a real compositor.
    EnsureGumInitialized();

    // Keeps the window size and back buffer right when Windows resizes the window (display scale changes), when it moved to
    // another monitor and when its monitor got another resolution. Also tells the Options panel about these.
    _windowService?.Update();

    // Zooms the Gum UI by the UI scale option (Auto follows the display scale of the window's monitor).
    _uiScaler?.Update(new WindowSize(Window.ClientBounds.Width, Window.ClientBounds.Height));

    // Before the scripts and Gum read the mouse.
    _lostPressGuard?.Update();

    // Handles waiting world inspection requests and commands (Debug builds only); nothing happens when none waits.
    _inspectServer?.Update();

    base.Update(gameTime);
  }

  /// <summary>
  /// Initializes Gum once the SceneSystem holds a real compositor.
  /// </summary>
  /// <remarks>
  /// SceneSystem constructs an empty placeholder compositor (<c>Game</c> is null) and
  /// replaces it with the loaded asset. Gum's default <c>registerSceneRenderer: true</c>
  /// appends a <c>GumSceneRenderer</c> to the end of the compositor's Game collection
  /// (after the 3D pass), so no asset edit is required.
  /// Stride then ticks Gum Update/Draw every frame through that renderer.
  /// </remarks>
  private void EnsureGumInitialized()
  {
    if (_gumInitialized) return;
    if (SceneSystem.GraphicsCompositor?.Game is null) return;

    // Before anything is drawn, so that all shaders are made for it.
    _lamps = LampLightRenderer.AddTo(SceneSystem.GraphicsCompositor);
    SunLightRenderer.AddTo(SceneSystem.GraphicsCompositor);
    SeeThroughShadowFeature.AddTo(SceneSystem.GraphicsCompositor);
    RestPlaceFeature.AddTo(SceneSystem.GraphicsCompositor);
    _skyLight = SkyLightRenderer.AddTo(SceneSystem.GraphicsCompositor);

    // In this order: frosted glass shows a blurred image that has the ambient occlusion already.
    if (PostEffectsFinder.FindTransparentStage(SceneSystem.GraphicsCompositor.Game) is { } transparentStage)
    {
      _occlusion = new OcclusionFeature(transparentStage);
      SceneSystem.GraphicsCompositor.RenderFeatures.Add(_occlusion);
      SceneSystem.GraphicsCompositor.RenderFeatures.Add(new BackdropBlurFeature(transparentStage));
    }

#if DEBUG
    // Pictures for the world inspection, with and without the UI: one copy before Gum's renderer, one after it.
    _screenshots = new ScreenshotService(() => Window.IsMinimized);
    _screenshots.AddBeforeUi(SceneSystem.GraphicsCompositor);
#endif
    GumService.Default.Initialize(this);
#if DEBUG
    _screenshots.AddAfterUi(SceneSystem.GraphicsCompositor);
#endif
    GumService.Default.UseKeyboardDefaults();
    ToolTipService.RefreshInterval = LiveToolTipInterval;
    // Theme must be applied before any Forms control is created (UiMain builds the UI later).
    EditorTheme.Apply(EditorPalette.Default);
    if (Services.GetService<IOptionsService>() is { } options && Services.GetService<IWindowService>() is { } window)
      _uiScaler = new GumUiScaler(options, window);
    // Stride and Gum miss a release in another window, so a drag would go on after the user returns.
    _lostPressGuard = new LostPressGuard(
      isReportedHeld: () => Input.IsMouseButtonDown(MouseButton.Left),
      isWindowFocused: () => Window.Focused,
      releaseInEngine: () => NativeMouseMethods.SendLeftButtonUp(Window.NativeWindow?.Handle ?? IntPtr.Zero),
      forgetInUi: () => GumService.Default.Cursor?.ClearInputValues());
    // Gum UI itself is built by the UiMain script once Gum reports IsInitialized.
    _gumInitialized = true;
  }

  /// <summary>
  /// Reads the main camera pose for world inspection: the compositor's first camera slot, the same lookup as
  /// <c>MchPlayerScript</c> and <c>LevelRealService</c>. Game thread only.
  /// </summary>
  /// <returns>Local position and rotation of the camera entity; null while there is no camera.</returns>
  private InspectCamera? ReadMainCameraPose()
  {
    TransformComponent? camera = FindMainCamera()?.Entity.Transform;
    return camera == null ? null : new InspectCamera(camera.Position, camera.Rotation);
  }

  /// <summary>
  /// Reads what the main camera takes in, for the world inspection. Game thread only.
  /// </summary>
  /// <returns>Lens; null while there is no camera. The aspect ratio isn't usable while the window is minimized.</returns>
  private ViewLens? ReadMainCameraLens() => FindMainCamera() is { } camera
    ? new ViewLens(MathUtil.DegreesToRadians(camera.VerticalFieldOfView), camera.ActuallyUsedAspectRatio, camera.NearClipPlane)
    : null;

  /// <summary>
  /// Describes the application for the world inspection. Game thread only.
  /// </summary>
  /// <returns>Description.</returns>
  private DatInspectApp DescribeApp()
  {
    ISystemInfoService system = Services.GetService<ISystemInfoService>()
      ?? throw new InvalidOperationException("ISystemInfoService was not registered.");
    return new DatInspectApp(
      system.GetName(), system.GetVersion(), system.GetBuild(), DrawTime.FramePerSecond,
      (float)DrawTime.TimePerFrame.TotalMilliseconds, Window.ClientBounds.Width, Window.ClientBounds.Height,
      Window.IsMinimized, Window.Focused, (_uiScaler?.Zoom ?? 1f) * PercentPerUnit);
  }

  /// <summary>
  /// Puts the main camera somewhere for the world inspection. The camera controller leaves it there until the user moves it.
  /// </summary>
  /// <param name="pose">Pose.</param>
  /// <returns>False when there is no main camera (yet).</returns>
  private bool MoveMainCamera(InspectCamera pose)
  {
    TransformComponent? camera = FindMainCamera()?.Entity.Transform;
    if (camera == null) return false;
    camera.Position = pose.Position;
    camera.Rotation = pose.Rotation;
    return true;
  }

  /// <summary>
  /// Finds the main camera: the first camera slot of the compositor.
  /// </summary>
  /// <returns>Camera, which has an entity; null when there is none (yet).</returns>
  private CameraComponent? FindMainCamera()
  {
    var compositor = SceneSystem.GraphicsCompositor;
    return compositor?.Cameras.Count > 0 && compositor.Cameras[0].Camera is { Entity: not null } camera ? camera : null;
  }

  /// <summary>
  /// Releases the game. The level realization service and the screenshot service release their GPU resources, the window
  /// service and the frame rate limiter stop listening to option changes, and the world inspection server stops
  /// listening. The other services hold nothing to release. UI resources are released by the <c>UiMain</c> script.
  /// </summary>
  protected override void Destroy()
  {
    // Before base.Destroy, which tears down the graphics device the buffers belong to.
    _levelRealService?.Dispose();
    _levelRealService = null;
    _windowService?.Dispose();
    _windowService = null;
    _frameRateLimiter?.Dispose();
    _frameRateLimiter = null;
    _inspectServer?.Dispose();
    _inspectServer = null;
    _screenshots?.Dispose();
    _screenshots = null;
    base.Destroy();
  }
}
