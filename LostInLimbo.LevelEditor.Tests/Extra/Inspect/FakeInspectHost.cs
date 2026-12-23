using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Extra.Screenshot;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Window;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Services.SystemInfo.Data;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Main;
using LostInLimbo.LevelGen.Data.Result;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Scriptable editor for the inspection areas, with a queue the test pumps itself.
/// </summary>
internal sealed class FakeInspectHost
{
  /// <summary>Longest wait for the test to pump; long, so that a slow computer does not fail a test.</summary>
  private static readonly TimeSpan GameThreadTimeout = TimeSpan.FromSeconds(30);

  /// <summary>Whether the UI exists.</summary>
  public bool HasUi { get; set; } = true;

  /// <summary>Whether the main menu or a dialog is open.</summary>
  public bool IsModalOpen { get; set; }

  /// <summary>Whether a machinima plays.</summary>
  public bool IsPlaying
  {
    get => Playback.IsPlaying;
    set => Playback.SetPlaying(value);
  }

  /// <summary>Machinima playback.</summary>
  public MchPlaybackState Playback { get; } = new();

  /// <summary>Whether there is a player that follows requests.</summary>
  public bool HasPlayer { get; set; } = true;

  /// <summary>Frames the player lets pass before it follows a request.</summary>
  public int PlayerDelay { get; set; }

  /// <summary>Frames the current request has waited for the player.</summary>
  private int _playerWaited;

  /// <summary>Machinima animations; the folder does not exist unless a test creates it.</summary>
  public MchLibrary Machinima { get; } = new(Path.Combine(Path.GetTempPath(), "lil-inspect-tests-" + Guid.NewGuid().ToString("N")));

  /// <summary>Control of level generation.</summary>
  public FakeLevelGenControl LevelGen { get; } = new();

  /// <summary>Control of menu and dialogs.</summary>
  public FakeEditorUiControl Ui { get; } = new();

  /// <summary>Source of pictures.</summary>
  public FakeScreenshotSource Screenshots { get; } = new();

  /// <summary>What draws the level.</summary>
  public FakeLevelRealService LevelReal { get; } = new();

  /// <summary>Pose of the main camera; null when there is none.</summary>
  public InspectCamera? Camera { get; set; } = new(new Vector3(1, 2, 3), Quaternion.Identity);

  /// <summary>Rendering effects.</summary>
  public FakeRenderingEffects RenderingEffects { get; } = new();

  /// <summary>Daylight or dark void.</summary>
  public FakeSceneLighting SceneLighting { get; } = new();

  /// <summary>Options; the real service, which needs no engine.</summary>
  public OptionsService Options { get; } = new();

  /// <summary>Editor window.</summary>
  public FakeWindowService Window { get; } = new();

  /// <summary>Reads a map file.</summary>
  public Func<string, ImportedMap> ReadMap { get; set; } = path => new ImportedMap(path, new LilWorld(), [], null);

  /// <summary>Writes a map file; writes a real one by default.</summary>
  public Func<string, LilWorld, bool, long> WriteMap { get; set; } = WorldFileWriter.Write;

  /// <summary>Lists a folder; an empty map folder by default.</summary>
  public Func<string?, MapDirectoryListing> ListMaps { get; set; } = folder => new MapDirectoryListing(folder ?? @"C:\Maps", @"C:\", [], []);

  /// <summary>Description of the application.</summary>
  public DatInspectApp App { get; } = new("Editor", "1.2.3", EnBuildType.Debug, 60f, 16.5f, 1600, 900, false, true, 150f);

  /// <summary>How often the editor was told to close.</summary>
  public int Quits { get; private set; }

  /// <summary>What happens when the editor closes; null for nothing.</summary>
  public Action? OnQuit { get; set; }

  /// <summary>Queue between the handlers and the "game thread" of the test.</summary>
  public GameThreadQueue Queue { get; } = new();

  /// <summary>Host for the areas.</summary>
  public InspectHost Host { get; }

  /// <summary>Gate for the areas.</summary>
  public InspectGate Gate { get; }

  /// <summary>
  /// Creates the editor.
  /// </summary>
  public FakeInspectHost()
  {
    Host = new InspectHost
    {
      FindLevelGen = () => HasUi ? LevelGen : null,
      FindUi = () => HasUi ? Ui : null,
      FindScreenshots = () => HasUi ? Screenshots : null,
      LevelReal = LevelReal,
      MoveCamera = MoveCamera,
      RenderingEffects = RenderingEffects,
      SceneLighting = SceneLighting,
      Options = Options,
      Window = Window,
      IsModalOpen = () => IsModalOpen,
      MachinimaLibrary = Machinima,
      MachinimaPlayback = Playback,
      ReadMap = path => ReadMap(path),
      ListMaps = folder => ListMaps(folder),
      ReadApp = () => App,
      Quit = Quit,
      WriteMap = (path, world, overwrite) => WriteMap(path, world, overwrite),
    };
    Gate = new InspectGate(Queue, Host, GameThreadTimeout);
  }

  /// <summary>
  /// Closes the editor.
  /// </summary>
  private void Quit()
  {
    Quits++;
    OnQuit?.Invoke();
  }

  /// <summary>
  /// Puts the camera somewhere.
  /// </summary>
  /// <param name="pose">Pose.</param>
  /// <returns>False when there is none.</returns>
  private bool MoveCamera(InspectCamera pose)
  {
    if (Camera == null) return false;
    Camera = pose;
    return true;
  }

  /// <summary>
  /// Pumps frames until a request is answered.
  /// </summary>
  /// <param name="request">Running request.</param>
  /// <param name="onFrame">Called after each frame; null for nothing.</param>
  /// <returns>Answer.</returns>
  public async Task<InspectResponse> Pump(Task<InspectResponse> request, Action? onFrame = null)
  {
    while (!request.IsCompleted)
    {
      Queue.Pump();
      if (HasPlayer) UpdatePlayer();
      onFrame?.Invoke();
      await Task.Delay(1);
    }
    return await request;
  }

  /// <summary>
  /// Follows the requests to play and stop as the real player does.
  /// </summary>
  private void UpdatePlayer()
  {
    if (!Playback.IsPlayRequested && !Playback.IsStopRequested) return;
    if (_playerWaited++ < PlayerDelay) return;
    _playerWaited = 0;
    if (Playback.TryTakePlayRequest(out _)) Playback.SetPlaying(true);
    if (Playback.IsStopRequested) Playback.SetPlaying(false);
  }

  /// <summary>
  /// Sends a request and pumps until it is answered.
  /// </summary>
  /// <param name="actions">Handler.</param>
  /// <param name="route">Route.</param>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Answer.</returns>
  public Task<InspectResponse> Send(InspectActions actions, string route, params (string Name, string Value)[] parameters) =>
    Pump(actions.HandleAsync(
      InspectRequest.Create(route, parameters.Select(pair => new KeyValuePair<string, string>(pair.Name, pair.Value))),
      CancellationToken.None));
}

/// <summary>
/// <see cref="IRenderingEffectsService"/> that only holds the effects.
/// </summary>
internal sealed class FakeRenderingEffects : IRenderingEffectsService
{
  /// <inheritdoc />
  public RenderingEffects Effects { get; set; } = RenderingEffects.Default;
}

/// <summary>
/// <see cref="ISceneLightingService"/> that only holds the choice.
/// </summary>
internal sealed class FakeSceneLighting : ISceneLightingService
{
  /// <inheritdoc />
  public bool IsDaylight { get; set; } = true;
}

/// <summary>
/// <see cref="IWindowService"/> of a window on a full HD monitor.
/// </summary>
internal sealed class FakeWindowService : IWindowService
{
  /// <inheritdoc />
  public bool IsMonitorTrackingEnabled { get; set; }

  /// <inheritdoc />
  public float DisplayScale => 1.5f;

  /// <inheritdoc />
  public event EventHandler? MonitorChanged
  {
    add { }
    remove { }
  }

  /// <inheritdoc />
  public IReadOnlyList<WindowSize> GetSizeChoices() => [new(1280, 720), new(1600, 900)];

  /// <inheritdoc />
  public WindowSize? GetMonitorSize() => new WindowSize(1920, 1080);

  /// <inheritdoc />
  public DatWindowPlacement CapturePlacement() => DatWindowPlacement.Default;
}

/// <summary>
/// Scriptable <see cref="IScreenshotSource"/> with a gray full HD frame.
/// </summary>
internal sealed class FakeScreenshotSource : IScreenshotSource
{
  /// <summary>Width of the frame.</summary>
  private const int Width = 1920;

  /// <summary>Height of the frame.</summary>
  private const int Height = 1080;

  /// <inheritdoc />
  public bool IsMinimized { get; set; }

  /// <summary>Whether frames are drawn at all.</summary>
  public bool Draws { get; set; } = true;

  /// <summary>For each request, whether the UI was asked for.</summary>
  public List<bool> Requests { get; } = [];

  /// <inheritdoc />
  public Task<FramePixels> CaptureAsync(bool withUi, CancellationToken cancellationToken)
  {
    Requests.Add(withUi);
    if (Draws) return Task.FromResult(new FramePixels(Width, Height, Width * 4, EnPixelOrder.Rgba, new byte[Width * Height * 4]));

    var never = new TaskCompletionSource<FramePixels>();
    cancellationToken.Register(() => never.TrySetCanceled(cancellationToken));
    return never.Task;
  }
}

/// <summary>
/// Scriptable <see cref="IEditorUiControl"/>: records what was asked and answers what the test set.
/// </summary>
internal sealed class FakeEditorUiControl : IEditorUiControl
{
  /// <inheritdoc />
  public EditorUiState State { get; set; } = new("Closed", null, "None", false);

  /// <summary>Actions asked for, in order.</summary>
  public List<string> Calls { get; } = [];

  /// <summary>Why actions are refused; null to do them.</summary>
  public string? Refusal { get; set; }

  /// <inheritdoc />
  public string? AnswerDialog(int id, bool confirm)
  {
    Calls.Add($"answer {id} {confirm}");
    return Refusal;
  }

  /// <inheritdoc />
  public string? CloseMenu()
  {
    Calls.Add("close menu");
    return Refusal;
  }

  /// <inheritdoc />
  public void ShowOverlay(EnOverlay overlay)
  {
    Calls.Add($"overlay {overlay}");
    State = State with { Overlay = overlay.ToString() };
  }
}
