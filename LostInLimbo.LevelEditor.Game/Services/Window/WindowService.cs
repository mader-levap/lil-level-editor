using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Options.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using Stride.Core.Mathematics;
using Stride.Games;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Interface for the window service: applies the graphics options to the editor window and answers what the Graphics
/// tab needs to know about the monitor.
/// </summary>
public interface IWindowService
{
  /// <summary>
  /// Windowed sizes offered for the monitor the window is on, smallest first (see
  /// <see cref="WindowSizeMath.BuildSizeChoices"/>). Read again on every call: monitors can change while the app runs.
  /// </summary>
  /// <returns>Offered sizes; empty before the service is attached to the window.</returns>
  IReadOnlyList<WindowSize> GetSizeChoices();

  /// <summary>
  /// Desktop size of the monitor the window is on: the size of the window in borderless mode.
  /// </summary>
  /// <returns>Monitor size; null before the service is attached to the window.</returns>
  WindowSize? GetMonitorSize();

  /// <summary>
  /// Captures where the framed window is, for saving: the window position (client area), or while borderless the
  /// position the framed window had before. Once the window closed or while it is minimized, the last trustworthy
  /// placement is returned instead.
  /// </summary>
  /// <returns>Placement; <see cref="DatWindowPlacement.Default"/> before the service is attached to the window.</returns>
  DatWindowPlacement CapturePlacement();

  /// <summary>
  /// Whether the window is watched for moves to another monitor (<see cref="MonitorChanged"/>). Off by default; turned
  /// on only while something shows monitor-dependent values (the Options panel). Turning it on records the current
  /// monitor without raising the event.
  /// </summary>
  bool IsMonitorTrackingEnabled { get; set; }

  /// <summary>
  /// Windows' display scale of the monitor the window is on (1 = 100 %, 1.5 = 150 %); read on every access. 1 before
  /// the service is attached to the window.
  /// </summary>
  float DisplayScale { get; }

  /// <summary>
  /// Raised, while <see cref="IsMonitorTrackingEnabled"/>, when the window has moved to another monitor, so
  /// monitor-dependent values (<see cref="GetSizeChoices"/>, <see cref="GetMonitorSize"/>) changed. Seen once the user
  /// releases the window: the game loop does not run while Windows moves a window by its title bar.
  /// </summary>
  event EventHandler? MonitorChanged;
}

/// <summary>
/// Applies <see cref="DatOptions.Graphics"/> to the editor window whenever options are applied (Options panel and
/// startup both go through <see cref="IOptionsService.Apply"/>), and restores the saved window position at startup.
/// </summary>
/// <remarks>
/// Borderless fullscreen is done by hand (frame off, window moved to the monitor's top-left and sized to its desktop),
/// because Stride's own fullscreen does not work on Direct3D 12 in 4.4.3: never set
/// <c>GraphicsDeviceManager.IsFullScreen</c> or call <c>FindClosestMatchingDisplayMode</c> here (both throw). See
/// Docs/STRIDE-OPT-GRAPHICS.md §5.
/// </remarks>
public sealed class WindowService : GameServiceBase, IWindowService, IDisposable
{
  /// <summary>Editor window; null until <see cref="Attach"/>.</summary>
  private GameWindow? _window;

  /// <summary>Graphics device, for the monitor list; null until <see cref="Attach"/>.</summary>
  private GraphicsDevice? _graphicsDevice;

  /// <summary>Options service whose changes are applied; null until <see cref="Attach"/>.</summary>
  private IOptionsService? _options;

  /// <summary>Last trustworthy window placement, for saving; created in <see cref="Attach"/>.</summary>
  private WindowPlacementTracker? _placement;

  /// <summary>Tells when the window moved to another monitor.</summary>
  private readonly MonitorChangeDetector _monitorChange = new();

  /// <summary>Window position at the last <see cref="Update"/>; the monitor is looked up only when it changed.</summary>
  private Int2 _lastPosition;

  /// <summary>Window client size at the last <see cref="Update"/>.</summary>
  private Int2 _lastClientSize;

  /// <summary>Keeps the window at the wanted size and the back buffer equal to the window.</summary>
  private readonly WindowSizeGuard _sizeGuard = new();

  /// <summary>Windowed size from the last applied graphics options (before fitting to a monitor).</summary>
  private WindowSize _requestedWindowedSize = new(DatGraphicsOptions.DefaultWindowedWidth, DatGraphicsOptions.DefaultWindowedHeight);

  /// <summary>Size the window should have now; recomputed when the window moved or changed size.</summary>
  private WindowSize? _wantedSize;

  /// <summary>Window position when <see cref="_wantedSize"/> was computed.</summary>
  private Int2 _wantedForPosition;

  /// <summary>Window client size when <see cref="_wantedSize"/> was computed.</summary>
  private Int2 _wantedForClientSize;

  /// <summary>Position of the framed window before it went borderless; null while windowed.</summary>
  private Int2? _framedPosition;

  /// <summary>Backing field of <see cref="IsMonitorTrackingEnabled"/>.</summary>
  private bool _isMonitorTrackingEnabled;

  /// <inheritdoc />
  public event EventHandler? MonitorChanged;

  /// <summary>DPI of a 100 % display scale.</summary>
  private const float DefaultDpi = 96f;

  /// <inheritdoc />
  public float DisplayScale =>
    NativeWindowMethods.GetDpi(_window?.NativeWindow?.Handle ?? IntPtr.Zero) is { } dpi ? dpi / DefaultDpi : 1f;

  /// <inheritdoc />
  public bool IsMonitorTrackingEnabled
  {
    get => _isMonitorTrackingEnabled;
    set
    {
      if (_isMonitorTrackingEnabled == value) return;

      _isMonitorTrackingEnabled = value;
      if (value) StartMonitorTracking();
    }
  }

  /// <summary>Whether the window is currently in manual borderless mode.</summary>
  private bool IsBorderless => _framedPosition.HasValue;

  /// <summary>
  /// Attaches the service to the window: restores the saved position (when it is still on a monitor) and window mode,
  /// then starts applying graphics options. Call once, when the window and the graphics device exist, while the window
  /// is still hidden (<c>Game.BeginRun</c>), so it never shows at the wrong place or mode.
  /// </summary>
  /// <param name="window">Editor window.</param>
  /// <param name="graphicsDevice">Graphics device, for the monitor list.</param>
  /// <param name="options">Options service whose changes are applied.</param>
  /// <param name="savedPlacement">Window placement saved by the last session.</param>
  /// <param name="savedGraphics">
  /// Graphics options saved by the last session. Applied here already; applying them again later through
  /// <see cref="IOptionsService.Apply"/> changes nothing.
  /// </param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="InvalidOperationException">The service is already attached.</exception>
  public void Attach(
    GameWindow window,
    GraphicsDevice graphicsDevice,
    IOptionsService options,
    DatWindowPlacement savedPlacement,
    DatGraphicsOptions savedGraphics)
  {
    ArgumentNullException.ThrowIfNull(window);
    ArgumentNullException.ThrowIfNull(graphicsDevice);
    ArgumentNullException.ThrowIfNull(options);
    ArgumentNullException.ThrowIfNull(savedPlacement);
    ArgumentNullException.ThrowIfNull(savedGraphics);
    if (_window != null) throw new InvalidOperationException("Window service is already attached.");

    _window = window;
    _graphicsDevice = graphicsDevice;
    _options = options;
    _placement = new WindowPlacementTracker(savedPlacement);

    RestorePlacement(savedPlacement);
    ApplyGraphics(savedGraphics);
    if (_isMonitorTrackingEnabled) StartMonitorTracking(); // turned on before attaching
    options.Changed += OnOptionsChanged;
    // Stride destroys the window before the settings are saved on exit; capture the placement while it still exists.
    window.Closing += OnWindowClosing;
  }

  /// <inheritdoc />
  public IReadOnlyList<WindowSize> GetSizeChoices()
  {
    GraphicsOutput? output = FindCurrentOutput();
    if (output == null) return [];

    WindowSize[] modeSizes = output.SupportedDisplayModes.ToArray()
      .Select(mode => new WindowSize(mode.Width, mode.Height))
      .ToArray();
    return WindowSizeMath.BuildSizeChoices(modeSizes, UsableClientSize(ToScreenRect(output.DesktopBounds).Size));
  }

  /// <inheritdoc />
  public WindowSize? GetMonitorSize()
  {
    GraphicsOutput? output = FindCurrentOutput();
    return output == null ? null : ToScreenRect(output.DesktopBounds).Size;
  }

  /// <inheritdoc />
  public DatWindowPlacement CapturePlacement()
  {
    if (_window == null || _placement == null) return DatWindowPlacement.Default;
    if (_placement.IsClosed) return _placement.Last; // the window is gone (or going); don't read it

    Int2 position = _framedPosition ?? _window.Position;
    return _placement.Capture(_window.IsMinimized, position.X, position.Y);
  }

  /// <summary>
  /// Called once per frame. Always keeps the window at the wanted size and the back buffer equal to the window (see
  /// <see cref="WindowSizeGuard"/>). While <see cref="IsMonitorTrackingEnabled"/>, also checks whether the window moved
  /// to another monitor and raises <see cref="MonitorChanged"/> if so. Cheap: two size comparisons per frame; the monitor
  /// is looked up only when the window's position or size changed.
  /// </summary>
  public void Update()
  {
    if (_window == null || _placement is { IsClosed: true } || _window.IsMinimized) return;

    Int2 position = _window.Position;
    Rectangle client = _window.ClientBounds;
    var clientSize = new Int2(client.Width, client.Height);

    GuardWindowSize(position, clientSize);

    if (!_isMonitorTrackingEnabled) return;
    if (position == _lastPosition && clientSize == _lastClientSize) return;

    _lastPosition = position;
    _lastClientSize = clientSize;
    if (_monitorChange.Update(FindCurrentScreenIndex())) MonitorChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// Restores the wanted window size after Windows changed it (DPI change), and makes Stride resize a back buffer that
  /// no longer matches the window.
  /// </summary>
  /// <param name="position">Current window position.</param>
  /// <param name="clientSize">Current client size.</param>
  private void GuardWindowSize(Int2 position, Int2 clientSize)
  {
    if (_window == null || _graphicsDevice?.Presenter?.BackBuffer is not { } backBuffer) return;
    if (clientSize.X <= 0 || clientSize.Y <= 0) return; // minimized or not shown yet

    // The real size comes from Windows: WinForms (ClientBounds) can keep a stale size after a display scale change.
    IntPtr handle = _window.NativeWindow?.Handle ?? IntPtr.Zero;
    if (NativeWindowMethods.GetClientSize(handle) is not { } real || real.Width <= 0 || real.Height <= 0) return;
    var realClientSize = new Int2(real.Width, real.Height);

    if (_wantedSize == null || position != _wantedForPosition || realClientSize != _wantedForClientSize)
    {
      _wantedSize = ComputeWantedSize();
      _wantedForPosition = position;
      _wantedForClientSize = realClientSize;
    }

    if (_wantedSize is not { } wanted) return;

    var reported = new WindowSize(clientSize.X, clientSize.Y);
    switch (_sizeGuard.Decide(real, reported, new WindowSize(backBuffer.Width, backBuffer.Height), wanted))
    {
      case EnWindowSizeAction.RestoreSize:
        Log.Debug($"Window client is {real} (reported {reported}), changed from outside (display scale change?); restoring {wanted}.");
        // Through Windows, not SetSize: WinForms ignores a request for the size it (wrongly) believes it already has.
        // When the real size is already right, nudge by a pixel first so Windows sends resize messages that refresh
        // WinForms' and Stride's sizes.
        if (real == wanted) NativeWindowMethods.SetClientSize(handle, wanted with { Height = wanted.Height + 1 });
        if (!NativeWindowMethods.SetClientSize(handle, wanted)) Log.Warning($"Windows refused to resize the window to {wanted}.");
        break;

      case EnWindowSizeAction.ResyncBackBuffer:
        Log.Debug($"Back buffer {backBuffer.Width} × {backBuffer.Height} does not match the window {real}; resizing it.");
        // Setting the current size again raises ClientSizeChanged, on which Stride resizes the back buffer.
        _window.SetSize(clientSize);
        break;
    }
  }

  /// <summary>
  /// Size the window should have now: the monitor's size in borderless mode, otherwise the windowed size from the
  /// options fitted to the monitor the window is on.
  /// </summary>
  /// <returns>Wanted size; null when no monitor is known.</returns>
  private WindowSize? ComputeWantedSize()
  {
    GraphicsOutput? output = FindCurrentOutput();
    if (output == null) return null;

    WindowSize desktop = ToScreenRect(output.DesktopBounds).Size;
    return IsBorderless ? desktop : WindowSizeMath.FitToDesktop(_requestedWindowedSize, UsableClientSize(desktop), GetSizeChoices());
  }

  /// <summary>
  /// Largest client size a framed window can have on the window's monitor: its work area minus the window frame. Falls
  /// back to the whole monitor and a standard frame when Windows cannot tell.
  /// </summary>
  /// <param name="desktop">Size of the monitor's desktop.</param>
  /// <returns>Usable client size.</returns>
  private WindowSize UsableClientSize(WindowSize desktop)
  {
    IntPtr handle = _window?.NativeWindow?.Handle ?? IntPtr.Zero;
    WindowSize workArea = NativeWindowMethods.GetWorkArea(handle)?.Size ?? desktop;
    WindowSize frame = NativeWindowMethods.GetFrameSize(handle) ?? WindowSizeMath.FallbackFrameSize;
    return WindowSizeMath.UsableClientSize(workArea, frame);
  }

  /// <summary>
  /// Starts watching from the current state: records the window's position, size and monitor without reporting a change.
  /// </summary>
  private void StartMonitorTracking()
  {
    if (_window == null) return; // Attach starts it

    Rectangle client = _window.ClientBounds;
    _lastPosition = _window.Position;
    _lastClientSize = new Int2(client.Width, client.Height);
    _monitorChange.Reset();
    _monitorChange.Update(FindCurrentScreenIndex());
  }

  /// <summary>
  /// Stops applying graphics options.
  /// </summary>
  public void Dispose()
  {
    if (_options != null) _options.Changed -= OnOptionsChanged;
    _options = null;
    if (_window != null) _window.Closing -= OnWindowClosing;
  }

  /// <summary>
  /// Captures the placement one last time while the window still exists, then stops reading it.
  /// </summary>
  /// <param name="sender">Window.</param>
  /// <param name="e">Event arguments.</param>
  private void OnWindowClosing(object? sender, EventArgs e)
  {
    CapturePlacement();
    _placement?.MarkClosed();
  }

  /// <summary>
  /// Applies the graphics section of newly applied options.
  /// </summary>
  /// <param name="sender">Options service.</param>
  /// <param name="options">Applied options.</param>
  private void OnOptionsChanged(object? sender, DatOptions options)
  {
    ApplyGraphics(options.Graphics);
  }

  /// <summary>
  /// Brings the window to the given mode and size. Does nothing that is already true, because options are applied
  /// for every change (also of unrelated options such as mouse sensitivity).
  /// </summary>
  /// <param name="graphics">Graphics options to apply.</param>
  private void ApplyGraphics(DatGraphicsOptions graphics)
  {
    if (_window == null) return;

    _requestedWindowedSize = new WindowSize(graphics.WindowedWidth, graphics.WindowedHeight);
    _wantedSize = null; // recomputed on the next Update

    switch (graphics.WindowMode)
    {
      case EnWindowMode.Borderless:
        if (!IsBorderless) EnterBorderless(_window);
        break;

      case EnWindowMode.Windowed:
        ApplyWindowed(_window, new WindowSize(graphics.WindowedWidth, graphics.WindowedHeight));
        break;

      default:
        Log.Warning($"Unknown window mode {graphics.WindowMode}; window left as it is.");
        break;
    }
  }

  /// <summary>
  /// Manual borderless fullscreen: remembers the framed position, turns the frame off and covers the monitor the
  /// window is on.
  /// </summary>
  /// <param name="window">Editor window.</param>
  private void EnterBorderless(GameWindow window)
  {
    GraphicsOutput? output = FindCurrentOutput();
    if (output == null)
    {
      Log.Warning("No monitor found for borderless mode; window left as it is.");
      return;
    }

    ScreenRect desktop = ToScreenRect(output.DesktopBounds);
    _framedPosition = window.Position;
    window.IsBorderLess = true;
    window.Position = new Int2(desktop.X, desktop.Y);
    window.SetSize(new Int2(desktop.Width, desktop.Height));
  }

  /// <summary>
  /// Framed window of the given size, fitted to the monitor. Leaving borderless mode also puts the frame back and
  /// returns the window to its framed position.
  /// </summary>
  /// <param name="window">Editor window.</param>
  /// <param name="requested">Requested client size.</param>
  private void ApplyWindowed(GameWindow window, WindowSize requested)
  {
    GraphicsOutput? output = FindCurrentOutput();
    WindowSize size = output == null
      ? requested
      : WindowSizeMath.FitToDesktop(requested, ToScreenRect(output.DesktopBounds).Size, GetSizeChoices());
    if (size != requested) Log.Debug($"Window size {requested} does not fit the monitor; using {size}.");

    if (_framedPosition is { } framedPosition)
    {
      window.IsBorderLess = false;
      window.SetSize(new Int2(size.Width, size.Height));
      window.Position = framedPosition;
      _framedPosition = null;
      return;
    }

    Rectangle client = window.ClientBounds;
    if (client.Width != size.Width || client.Height != size.Height) window.SetSize(new Int2(size.Width, size.Height));
  }

  /// <summary>
  /// Moves the window to the saved position when the window would still be on a monitor there (a monitor may have
  /// been unplugged); otherwise leaves Stride's placement.
  /// </summary>
  /// <param name="savedPlacement">Saved placement.</param>
  private void RestorePlacement(DatWindowPlacement savedPlacement)
  {
    if (_window == null || savedPlacement is not { X: { } x, Y: { } y }) return;

    Rectangle client = _window.ClientBounds;
    int screenIndex = WindowSizeMath.FindWindowScreenIndex(GetScreens(), x, y, new WindowSize(client.Width, client.Height));
    if (screenIndex < 0)
    {
      Log.Debug($"Saved window position ({x}, {y}) is on no monitor; using the default position.");
      return;
    }

    _window.Position = new Int2(x, y);
  }

  /// <summary>
  /// Finds the monitor the window is on (the one containing its centre); the first monitor when the centre is on none.
  /// </summary>
  /// <returns>Monitor; null before <see cref="Attach"/> or when the adapter has no monitors.</returns>
  private GraphicsOutput? FindCurrentOutput()
  {
    if (_window == null || _graphicsDevice == null) return null;

    GraphicsOutput[] outputs = _graphicsDevice.Adapter.Outputs.ToArray();
    if (outputs.Length == 0) return null;

    int index = FindCurrentScreenIndex();
    return outputs[index >= 0 && index < outputs.Length ? index : 0];
  }

  /// <summary>
  /// Index of the monitor containing the window's centre.
  /// </summary>
  /// <returns>Monitor index; -1 before <see cref="Attach"/> or when the centre is on no monitor.</returns>
  private int FindCurrentScreenIndex()
  {
    if (_window == null) return -1;

    Rectangle client = _window.ClientBounds;
    Int2 position = _window.Position;
    return WindowSizeMath.FindWindowScreenIndex(GetScreens(), position.X, position.Y, new WindowSize(client.Width, client.Height));
  }

  /// <summary>
  /// Rectangles of all monitors of the adapter in use.
  /// </summary>
  /// <returns>Monitor rectangles; empty before <see cref="Attach"/>.</returns>
  private ScreenRect[] GetScreens() => _graphicsDevice == null
    ? []
    : _graphicsDevice.Adapter.Outputs.ToArray().Select(output => ToScreenRect(output.DesktopBounds)).ToArray();

  /// <summary>
  /// Converts a Stride rectangle to an engine-free screen rectangle.
  /// </summary>
  /// <param name="bounds">Stride rectangle.</param>
  /// <returns>Screen rectangle.</returns>
  private static ScreenRect ToScreenRect(Rectangle bounds) => new(bounds.X, bounds.Y, bounds.Width, bounds.Height);
}
