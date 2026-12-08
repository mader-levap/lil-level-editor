using System;
using System.Runtime.InteropServices;
using System.Text;
using Gum;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY diagnostic spike: why clicks land wrong after the window moves to a monitor with another display scale.
/// Shows a bottom-left readout of window, back buffer, Gum canvas and three mouse positions (Windows, Stride, Gum),
/// and two markers: red at Gum's cursor, green at Stride's mouse position. Logs a line whenever a size or the DPI changes.
/// </summary>
/// <remarks>Added in code by <c>UiMain</c> (one marked line). Delete this file and that line when done.</remarks>
public sealed class DpiSpike : SyncScript
{
  /// <summary>Margin of the panel from the window edges, in pixels.</summary>
  private const float PanelMargin = 5;

  /// <summary>Padding inside the panel, in pixels.</summary>
  private const float PanelPadding = 8;

  /// <summary>Size of a marker square, in pixels.</summary>
  private const float MarkerSize = 8;

  /// <summary>Gum cursor marker color.</summary>
  private static readonly UiRgba GumMarkerColor = new(255, 40, 40);

  /// <summary>Stride mouse marker color.</summary>
  private static readonly UiRgba StrideMarkerColor = new(40, 255, 40);

  /// <summary>Panel root; null until <see cref="Start"/>.</summary>
  private ContainerRuntime? _panel;

  /// <summary>Readout label; null until <see cref="Start"/>.</summary>
  private Label? _readout;

  /// <summary>Marker at Gum's cursor; null until <see cref="Start"/>.</summary>
  private RectangleRuntime? _gumMarker;

  /// <summary>Marker at Stride's mouse position; null until <see cref="Start"/>.</summary>
  private RectangleRuntime? _strideMarker;

  /// <summary>Readout text shown last.</summary>
  private string _shownReadout = string.Empty;

  /// <summary>Size and DPI summary at the last log line, to log only on changes.</summary>
  private string _loggedSizes = string.Empty;

  /// <inheritdoc />
  public override void Start()
  {
    ContainerRuntime panel = GumUiFactory.CreatePanel();
    panel.Anchor(Anchor.BottomLeft);
    panel.X = PanelMargin;
    panel.Y = -PanelMargin;
    panel.Width = 2 * PanelPadding;
    panel.WidthUnits = DimensionUnitType.RelativeToChildren;
    panel.Height = 2 * PanelPadding;
    panel.HeightUnits = DimensionUnitType.RelativeToChildren;

    var stack = new StackPanel { Orientation = Orientation.Vertical, X = PanelPadding, Y = PanelPadding };
    stack.AddChild(GumUiFactory.CreateSectionLabel("DPI spike (TEMPORARY)"));
    _readout = GumUiFactory.CreateLabel(string.Empty, EditorTheme.Palette.TextPrimary);
    stack.AddChild(_readout);
    panel.AddChild(stack);
    panel.AddToRoot();
    _panel = panel;

    _gumMarker = CreateMarker(GumMarkerColor);
    _strideMarker = CreateMarker(StrideMarkerColor);
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    _panel?.RemoveFromRoot();
    _gumMarker?.RemoveFromRoot();
    _strideMarker?.RemoveFromRoot();
    _panel = null;
    _gumMarker = null;
    _strideMarker = null;
  }

  /// <inheritdoc />
  public override void Update()
  {
    Rectangle client = Game.Window.ClientBounds;
    Int2 position = Game.Window.Position;
    var backBuffer = GraphicsDevice.Presenter.BackBuffer;
    float canvasWidth = GraphicalUiElement.CanvasWidth;
    float canvasHeight = GraphicalUiElement.CanvasHeight;
    IntPtr handle = GetWindowHandle();
    uint dpi = handle == IntPtr.Zero ? 0 : GetDpiForWindow(handle);

    // Mouse three ways: Windows (truth, client pixels), Stride (normalized; scaled to the back buffer), Gum.
    Point windowsMouse = default;
    bool hasWindowsMouse = handle != IntPtr.Zero && GetCursorPos(out windowsMouse) && ScreenToClient(handle, ref windowsMouse);
    Vector2 strideNormalized = Input.MousePosition;
    var strideBackBuffer = new Vector2(strideNormalized.X * backBuffer.Width, strideNormalized.Y * backBuffer.Height);
    Vector2 strideAbsolute = Input.AbsoluteMousePosition;
    var cursor = GumService.Default.Cursor;
    float gumX = cursor?.XRespectingGumZoomAndBounds() ?? float.NaN;
    float gumY = cursor?.YRespectingGumZoomAndBounds() ?? float.NaN;

    // Win32 truth for the client size, Stride's mouse surface size, and the DPI awareness of window and this thread.
    Rect win32Client = default;
    bool hasWin32Client = handle != IntPtr.Zero && GetClientRect(handle, out win32Client);
    Vector2 surface = Input.Mouse?.SurfaceSize ?? Vector2.Zero;
    int threadAwareness = GetAwarenessFromDpiAwarenessContext(GetThreadDpiAwarenessContext());
    int windowAwareness = handle == IntPtr.Zero ? -1 : GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(handle));

    string sizes = $"client {client.Width}x{client.Height} at {position.X},{position.Y} | "
      + $"Win32 client {(hasWin32Client ? $"{win32Client.Right - win32Client.Left}x{win32Client.Bottom - win32Client.Top}" : "n/a")} | "
      + $"mouse surface {surface.X:0}x{surface.Y:0} | DPI awareness thread {threadAwareness} window {windowAwareness} | back buffer {backBuffer.Width}x{backBuffer.Height} | "
      + $"Gum canvas {canvasWidth:0}x{canvasHeight:0} | DPI {dpi} ({dpi * 100 / 96}%)";

    var text = new StringBuilder();
    text.AppendLine(sizes.Replace(" | ", Environment.NewLine));
    text.AppendLine(hasWindowsMouse ? $"Mouse Windows (client px) {windowsMouse.X},{windowsMouse.Y}" : "Mouse Windows: n/a");
    text.AppendLine($"Mouse Stride normalized {strideNormalized.X:0.000},{strideNormalized.Y:0.000} -> back buffer px {strideBackBuffer.X:0},{strideBackBuffer.Y:0}");
    text.AppendLine($"Mouse Stride absolute {strideAbsolute.X:0},{strideAbsolute.Y:0}");
    text.Append($"Mouse Gum {gumX:0},{gumY:0}   (red = Gum, green = Stride)");
    string readout = text.ToString();

    if (_readout != null && readout != _shownReadout)
    {
      _readout.Text = readout;
      _shownReadout = readout;
    }

    if (sizes != _loggedSizes)
    {
      Log.Info($"DpiSpike: {sizes}");
      _loggedSizes = sizes;
    }

    PlaceMarker(_gumMarker, gumX, gumY);
    PlaceMarker(_strideMarker, strideBackBuffer.X, strideBackBuffer.Y);
  }

  /// <summary>
  /// Creates a marker square on top of everything.
  /// </summary>
  /// <param name="color">Marker color.</param>
  /// <returns>Marker.</returns>
  private static RectangleRuntime CreateMarker(UiRgba color)
  {
    var marker = new RectangleRuntime { Width = MarkerSize, Height = MarkerSize };
    GumUiFactory.ApplyColor(marker, color);
    marker.AddToRoot();
    return marker;
  }

  /// <summary>
  /// Centers a marker on a canvas position.
  /// </summary>
  /// <param name="marker">Marker.</param>
  /// <param name="x">Canvas X.</param>
  /// <param name="y">Canvas Y.</param>
  private static void PlaceMarker(RectangleRuntime? marker, float x, float y)
  {
    if (marker == null || float.IsNaN(x) || float.IsNaN(y)) return;
    marker.X = x - MarkerSize / 2;
    marker.Y = y - MarkerSize / 2;
  }

  /// <summary>
  /// Native window handle of the game window.
  /// </summary>
  /// <returns>Handle; zero when not available.</returns>
  private IntPtr GetWindowHandle() => Game.Window.NativeWindow?.Handle ?? IntPtr.Zero;

  /// <summary>Win32 point.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct Point
  {
    /// <summary>X.</summary>
    public int X;

    /// <summary>Y.</summary>
    public int Y;
  }

  /// <summary>Win32 rectangle.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct Rect
  {
    /// <summary>Left.</summary>
    public int Left;

    /// <summary>Top.</summary>
    public int Top;

    /// <summary>Right.</summary>
    public int Right;

    /// <summary>Bottom.</summary>
    public int Bottom;
  }

  /// <summary>Client rectangle of a window, in its own pixels.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="rect">Client rectangle.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")] // DllImport, not LibraryImport: the project does not allow unsafe code
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);

  /// <summary>DPI awareness context of the calling thread.</summary>
  /// <returns>Context handle.</returns>
  [DllImport("user32.dll")] // DllImport, not LibraryImport: the project does not allow unsafe code
  private static extern IntPtr GetThreadDpiAwarenessContext();

  /// <summary>DPI awareness context of a window.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <returns>Context handle.</returns>
  [DllImport("user32.dll")] // DllImport, not LibraryImport: the project does not allow unsafe code
  private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);

  /// <summary>Awareness of a context: 0 unaware, 1 system aware, 2 per-monitor aware; -1 invalid.</summary>
  /// <param name="context">Context handle.</param>
  /// <returns>Awareness value.</returns>
  [DllImport("user32.dll")] // DllImport, not LibraryImport: the project does not allow unsafe code
  private static extern int GetAwarenessFromDpiAwarenessContext(IntPtr context);

  /// <summary>DPI of the monitor the window is on.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <returns>DPI (96 = 100 %).</returns>
  [DllImport("user32.dll")] // DllImport, not LibraryImport: the project does not allow unsafe code
  private static extern uint GetDpiForWindow(IntPtr hwnd);

  /// <summary>Mouse position in screen coordinates.</summary>
  /// <param name="point">Position.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")] // DllImport, not LibraryImport: the project does not allow unsafe code
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool GetCursorPos(out Point point);

  /// <summary>Converts screen to client coordinates.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="point">Position, converted in place.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")] // DllImport, not LibraryImport: the project does not allow unsafe code
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
}
