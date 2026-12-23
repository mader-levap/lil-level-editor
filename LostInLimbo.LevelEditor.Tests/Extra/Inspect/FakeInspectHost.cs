using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Extra.Screenshot;
using LostInLimbo.LevelEditor.Services.Maps;
using LostInLimbo.LevelEditor.Services.Maps.Data;
using LostInLimbo.LevelEditor.Ui.Main;
using LostInLimbo.LevelGen.Data.Result;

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
  public bool IsPlaying { get; set; }

  /// <summary>Control of level generation.</summary>
  public FakeLevelGenControl LevelGen { get; } = new();

  /// <summary>Control of menu and dialogs.</summary>
  public FakeEditorUiControl Ui { get; } = new();

  /// <summary>Source of pictures.</summary>
  public FakeScreenshotSource Screenshots { get; } = new();

  /// <summary>Reads a map file.</summary>
  public Func<string, ImportedMap> ReadMap { get; set; } = path => new ImportedMap(path, new LilWorld(), [], null);

  /// <summary>Writes a map file; writes a real one by default.</summary>
  public Func<string, LilWorld, bool, long> WriteMap { get; set; } = WorldFileWriter.Write;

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
      IsModalOpen = () => IsModalOpen,
      IsMachinimaPlaying = () => IsPlaying,
      ReadMap = path => ReadMap(path),
      WriteMap = (path, world, overwrite) => WriteMap(path, world, overwrite),
    };
    Gate = new InspectGate(Queue, Host, GameThreadTimeout);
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
      onFrame?.Invoke();
      await Task.Delay(1);
    }
    return await request;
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
}
