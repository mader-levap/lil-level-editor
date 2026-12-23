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
  /// Restores the minimized window. The window that has the focus keeps it.
  /// </summary>
  /// <returns>False when the window is not minimized, or the service is not attached to it yet.</returns>
  bool Restore();

  /// <summary>
  /// Whether <see cref="MonitorChanged"/> is raised. Off by default; turned on only while something shows
  /// monitor-dependent values (the Options panel). Turning it on does not raise the event.
  /// </summary>
  bool IsMonitorTrackingEnabled { get; set; }

  /// <summary>
  /// Windows' display scale of the monitor the window is on (1 = 100 %, 1.5 = 150 %); read on every access. 1 before
  /// the service is attached to the window.
  /// </summary>
  float DisplayScale { get; }

  /// <summary>
  /// Raised, while <see cref="IsMonitorTrackingEnabled"/>, when the window has moved to another monitor or its monitor got
  /// another resolution, work area or display scale, so monitor-dependent values (<see cref="GetSizeChoices"/>,
  /// <see cref="GetMonitorSize"/>, <see cref="DisplayScale"/>) changed. A move is seen once the user releases the window:
  /// the game loop does not run while Windows moves a window by its title bar.
  /// </summary>
  event EventHandler? MonitorChanged;
}

/// <summary>
/// Applies <see cref="DatOptions.Graphics"/> to the editor window whenever options are applied (Options panel and
/// startup both go through <see cref="IOptionsService.Apply"/>), and restores the saved window position at startup.
/// </summary>
/// <remarks>
/// <para>
/// Monitors are read from Windows, not from Stride: <c>GraphicsAdapter.Outputs</c> is filled once at startup, so it does not
/// show monitors connected or changed later.
/// </para>
/// <para>
/// Borderless fullscreen is done by hand (frame off, window moved to the monitor's top-left and sized to its desktop),
/// because Stride's own fullscreen does not work on Direct3D 12 in 4.4.3: never set
/// <c>GraphicsDeviceManager.IsFullScreen</c> or call <c>FindClosestMatchingDisplayMode</c> here (both throw). See
/// <c>Docs/Stride/STRIDE-OPT-GRAPHICS.md</c>, section 5.
/// </para>
/// </remarks>
public sealed class WindowService : GameServiceBase, IWindowService, IDisposable
{
  /// <summary>Editor window; null until <see cref="Attach"/>.</summary>
  private GameWindow? _window;

  /// <summary>Graphics device, for the back buffer size; null until <see cref="Attach"/>.</summary>
  private GraphicsDevice? _graphicsDevice;

  /// <summary>Options service whose changes are applied; null until <see cref="Attach"/>.</summary>
  private IOptionsService? _options;

  /// <summary>Last trustworthy window placement, for saving; created in <see cref="Attach"/>.</summary>
  private WindowPlacementTracker? _placement;

  /// <summary>Tells when the monitor must be read again; null until <see cref="Attach"/>.</summary>
  private MonitorMessageListener? _monitorMessages;

  /// <summary>Monitor the window is on, as last read; tells when it changed.</summary>
  private readonly MonitorChangeDetector _monitorChange = new();

  /// <summary>Keeps the window at the wanted size and the back buffer equal to the window.</summary>
  private readonly WindowSizeGuard _sizeGuard = new();

  /// <summary>Windowed size from the last applied graphics options (before fitting to a monitor).</summary>
  private WindowSize _requestedWindowedSize = new(DatGraphicsOptions.DefaultWindowedWidth, DatGraphicsOptions.DefaultWindowedHeight);

  /// <summary>Size the window should have now; null when it must be computed again (options applied, monitor changed).</summary>
  private WindowSize? _wantedSize;

  /// <summary>Position of the framed window before it went borderless; null while windowed.</summary>
  private Int2? _framedPosition;

  /// <summary>Monitor the borderless window covers; only valid while <see cref="IsBorderless"/>.</summary>
  private MonitorArea _coveredMonitor;

  /// <summary>Device name of <see cref="_coveredMonitor"/>, in case Windows gives the monitor a new handle.</summary>
  private string? _coveredDeviceName;

  /// <summary>Display mode sizes of the monitor they were last read for; reading them is slow.</summary>
  private (MonitorArea Monitor, IReadOnlyList<WindowSize> Sizes)? _modeSizes;

  /// <inheritdoc />
  public event EventHandler? MonitorChanged;

  /// <summary>DPI of a 100 % display scale.</summary>
  private const float DefaultDpi = 96f;

  /// <inheritdoc />
  public float DisplayScale =>
    NativeWindowMethods.GetDpi(WindowHandle) is { } dpi ? dpi / DefaultDpi : 1f;

  /// <inheritdoc />
  public bool IsMonitorTrackingEnabled { get; set; }

  /// <summary>Native handle of the window; zero before <see cref="Attach"/>.</summary>
  private IntPtr WindowHandle => _window?.NativeWindow?.Handle ?? IntPtr.Zero;

  /// <summary>Whether the window is currently in manual borderless mode.</summary>
  private bool IsBorderless => _framedPosition.HasValue;

  /// <summary>
  /// Attaches the service to the window: restores the saved position (when it is still on a monitor) and window mode,
  /// then starts applying graphics options. Call once, when the window and the graphics device exist, while the window
  /// is still hidden (<c>Game.BeginRun</c>), so it never shows at the wrong place or mode.
  /// </summary>
  /// <param name="window">Editor window.</param>
  /// <param name="graphicsDevice">Graphics device, for the back buffer size.</param>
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
    _monitorMessages = new MonitorMessageListener(WindowHandle);
    options.Changed += OnOptionsChanged;
    // Stride destroys the window before the settings are saved on exit; capture the placement while it still exists.
    window.Closing += OnWindowClosing;
  }

  /// <inheritdoc />
  public IReadOnlyList<WindowSize> GetSizeChoices()
  {
    return ReadMonitor() is { } monitor
      ? WindowSizeMath.BuildSizeChoices(
        ReadModeSizes(monitor.Area), WindowSizeMath.UsableClientSize(monitor.WorkArea.Size, ReadFrameSize()))
      : [];
  }

  /// <inheritdoc />
  public WindowSize? GetMonitorSize() => ReadMonitor()?.Size;

  /// <inheritdoc />
  public DatWindowPlacement CapturePlacement()
  {
    if (_window == null || _placement == null) return DatWindowPlacement.Default;
    if (_placement.IsClosed) return _placement.Last; // the window is gone (or going); don't read it

    Int2 position = _framedPosition ?? _window.Position;
    return _placement.Capture(_window.IsMinimized, position.X, position.Y);
  }

  /// <inheritdoc />
  public bool Restore()
  {
    if (_window is not { IsMinimized: true }) return false;
    NativeWindowMethods.RestoreWithoutFocus(WindowHandle);
    return true;
  }

  /// <summary>
  /// Called once per frame. Keeps the window at the wanted size and the back buffer equal to the window (see
  /// <see cref="WindowSizeGuard"/>). After a message from Windows (see <see cref="MonitorMessageListener"/>), also follows
  /// changes of the monitor: the window moved to another one, or the monitor got another resolution, work area or display
  /// scale. Raises <see cref="MonitorChanged"/> for these while <see cref="IsMonitorTrackingEnabled"/>. Cheap: without a
  /// message, only two size comparisons.
  /// </summary>
  public void Update()
  {
    if (_window == null || _placement is { IsClosed: true } || _window.IsMinimized) return;

    bool monitorChanged = _monitorMessages is { } messages && messages.TakeChange() && FollowMonitor(_window);

    Rectangle client = _window.ClientBounds;
    GuardWindowSize(new Int2(client.Width, client.Height));

    if (monitorChanged && IsMonitorTrackingEnabled) MonitorChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// Reads the window's monitor again and adapts the window when it changed.
  /// </summary>
  /// <param name="window">Editor window.</param>
  /// <returns>True when the monitor changed.</returns>
  private bool FollowMonitor(GameWindow window)
  {
    bool changed = _monitorChange.Update(ReadMonitor());
    if (changed)
    {
      Log.Info($"Window's monitor changed: {_monitorChange.Current}.");
      _wantedSize = null;
    }

    if (IsBorderless) FollowCoveredMonitor(window);
    return changed;
  }

  /// <summary>
  /// Makes the borderless window cover its monitor again after the monitor got another resolution or place on the desktop,
  /// or the monitor the window is on now after it was moved or its monitor was disconnected.
  /// </summary>
  /// <param name="window">Editor window.</param>
  private void FollowCoveredMonitor(GameWindow window)
  {
    if (_monitorChange.Current is not { } current) return;

    MonitorArea? coveredNow = NativeWindowMethods.FindMonitor(_coveredMonitor.Handle, _coveredDeviceName);
    MonitorArea target = BorderlessMonitorChoice.Choose(_coveredMonitor, coveredNow, current.Area);
    if (target == _coveredMonitor) return;

    Log.Info($"Borderless window covered the monitor {_coveredMonitor}; covering {target} now.");
    CoverMonitor(window, target);
  }

  /// <summary>
  /// Restores the wanted window size after Windows changed it (DPI change), and makes Stride resize a back buffer that
  /// no longer matches the window.
  /// </summary>
  /// <param name="clientSize">Current client size.</param>
  private void GuardWindowSize(Int2 clientSize)
  {
    if (_window == null || _graphicsDevice?.Presenter?.BackBuffer is not { } backBuffer) return;
    if (clientSize.X <= 0 || clientSize.Y <= 0) return; // minimized or not shown yet

    // The real size comes from Windows: WinForms (ClientBounds) can keep a stale size after a display scale change.
    IntPtr handle = WindowHandle;
    if (NativeWindowMethods.GetClientSize(handle) is not { } real || real.Width <= 0 || real.Height <= 0) return;

    _wantedSize ??= ComputeWantedSize();
    if (_wantedSize is not { } wanted) return;

    var reported = new WindowSize(clientSize.X, clientSize.Y);
    switch (_sizeGuard.Decide(real, reported, new WindowSize(backBuffer.Width, backBuffer.Height), wanted))
    {
      case EnWindowSizeAction.RestoreSize:
        Log.Debug($"Window client is {real} (reported {reported}), not the wanted size (display scale or monitor change?); restoring {wanted}.");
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
  /// Size the window should have now: the covered monitor's size in borderless mode, otherwise the windowed size from the
  /// options fitted to the monitor the window is on.
  /// </summary>
  /// <returns>Wanted size; null when no monitor is known.</returns>
  private WindowSize? ComputeWantedSize()
  {
    if (IsBorderless) return _coveredMonitor.Bounds.Size;
    return ReadMonitor() is { } monitor ? FitWindowedSize(monitor) : null;
  }

  /// <summary>
  /// Fits the windowed size from the options to a monitor. The only place that decides the size of the framed window:
  /// applying the options and guarding the size must agree, or the window jumps between two sizes.
  /// </summary>
  /// <param name="monitor">Monitor the window is on.</param>
  /// <returns>Client size of the framed window.</returns>
  private WindowSize FitWindowedSize(MonitorState monitor) => WindowSizeMath.FitToMonitor(
    _requestedWindowedSize, monitor.WorkArea.Size, ReadFrameSize(), () => ReadModeSizes(monitor.Area));

  /// <summary>
  /// Reads the monitor the window is on.
  /// </summary>
  /// <returns>Monitor; null before <see cref="Attach"/> or when Windows cannot tell.</returns>
  private MonitorState? ReadMonitor() => NativeWindowMethods.GetWindowMonitor(WindowHandle);

  /// <summary>
  /// Size the frame of a framed window adds to its client area; a standard frame when Windows cannot tell.
  /// </summary>
  /// <returns>Frame size.</returns>
  private WindowSize ReadFrameSize() => NativeWindowMethods.GetFrameSize(WindowHandle) ?? WindowSizeMath.FallbackFrameSize;

  /// <summary>
  /// Display mode sizes of a monitor; read from Windows only when the monitor differs from the last one asked for.
  /// </summary>
  /// <param name="monitor">Monitor.</param>
  /// <returns>Sizes, with duplicates.</returns>
  private IReadOnlyList<WindowSize> ReadModeSizes(MonitorArea monitor)
  {
    if (_modeSizes is { } known && known.Monitor == monitor) return known.Sizes;

    IReadOnlyList<WindowSize> sizes = NativeWindowMethods.GetDisplayModeSizes(monitor.Handle);
    // An empty list means that the monitor could not be read; it is asked again next time.
    _modeSizes = sizes.Count > 0 ? (monitor, sizes) : null;
    return sizes;
  }

  /// <summary>
  /// Stops applying graphics options and listening to the window's messages.
  /// </summary>
  public void Dispose()
  {
    if (_options != null) _options.Changed -= OnOptionsChanged;
    _options = null;
    if (_window != null) _window.Closing -= OnWindowClosing;
    _monitorMessages?.Dispose();
    _monitorMessages = null;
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
    _wantedSize = null; // computed again on the next Update

    switch (graphics.WindowMode)
    {
      case EnWindowMode.Borderless:
        if (!IsBorderless) EnterBorderless(_window);
        break;

      case EnWindowMode.Windowed:
        ApplyWindowed(_window);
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
    if (ReadMonitor() is not { } monitor)
    {
      Log.Warning("No monitor found for borderless mode; window left as it is.");
      return;
    }

    _framedPosition = window.Position;
    window.IsBorderLess = true;
    CoverMonitor(window, monitor.Area);
  }

  /// <summary>
  /// Moves and sizes the borderless window to a monitor's desktop area, and remembers that monitor.
  /// </summary>
  /// <param name="window">Editor window, already without frame.</param>
  /// <param name="monitor">Monitor to cover.</param>
  private void CoverMonitor(GameWindow window, MonitorArea monitor)
  {
    _coveredMonitor = monitor;
    _coveredDeviceName = NativeWindowMethods.GetDeviceName(monitor.Handle);
    _wantedSize = null;
    window.Position = new Int2(monitor.Bounds.X, monitor.Bounds.Y);
    window.SetSize(new Int2(monitor.Bounds.Width, monitor.Bounds.Height));
  }

  /// <summary>
  /// Framed window of the requested size, fitted to the monitor. Leaving borderless mode also puts the frame back and
  /// returns the window to its framed position, or to the middle of the monitor when that position is on no monitor now.
  /// </summary>
  /// <param name="window">Editor window.</param>
  private void ApplyWindowed(GameWindow window)
  {
    MonitorState? monitor = ReadMonitor();
    WindowSize size = monitor is { } fitTo ? FitWindowedSize(fitTo) : _requestedWindowedSize;
    if (size != _requestedWindowedSize) Log.Debug($"Window size {_requestedWindowedSize} does not fit the monitor; using {size}.");

    if (_framedPosition is { } framedPosition)
    {
      if (monitor is { } current)
      {
        var remembered = new ScreenRect(framedPosition.X, framedPosition.Y, size.Width, size.Height);
        (int x, int y) = WindowSizeMath.PlaceFramedWindow(remembered, GetScreens(), current.WorkArea, ReadFrameSize());
        framedPosition = new Int2(x, y);
      }

      window.IsBorderLess = false;
      window.SetSize(new Int2(size.Width, size.Height));
      MoveFramedWindow(window, framedPosition);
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

    MoveFramedWindow(_window, new Int2(x, y));
  }

  /// <summary>
  /// Moves the framed window so its client area starts exactly at a position, also on a monitor with another display scale.
  /// </summary>
  /// <remarks>
  /// Stride computes the outer position from the frame the window has before the move. When the window lands on a monitor with
  /// another display scale, Windows resizes the frame and keeps the outer corner, so the client area ends up a few pixels off.
  /// The second attempt starts with the right frame. There is no third one, so a window at the border of two monitors cannot
  /// go back and forth.
  /// </remarks>
  /// <param name="window">Editor window, with its frame.</param>
  /// <param name="position">Left and top edge of the client area.</param>
  private static void MoveFramedWindow(GameWindow window, Int2 position)
  {
    window.Position = position;
    if (window.Position != position) window.Position = position;
  }

  /// <summary>
  /// Desktop areas of all monitors.
  /// </summary>
  /// <returns>Monitor rectangles.</returns>
  private static ScreenRect[] GetScreens() => NativeWindowMethods.GetMonitors().Select(monitor => monitor.Bounds).ToArray();
}
