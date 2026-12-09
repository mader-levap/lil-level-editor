using System;
using System.Runtime.InteropServices;

namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Win32 calls for the window size, used where WinForms (and so Stride's <c>GameWindow.ClientBounds</c>) is wrong: after a
/// display scale change, WinForms can keep reporting the old client size and ignore a request for that size.
/// See Docs/STRIDE-OPT-GRAPHICS.md §6b.
/// </summary>
/// <remarks><c>DllImport</c>, not <c>LibraryImport</c>: the project does not allow unsafe code.</remarks>
internal static class NativeWindowMethods
{
  /// <summary>SetWindowPos: keep the position.</summary>
  private const uint SwpNoMove = 0x0002;

  /// <summary>SetWindowPos: keep the Z order.</summary>
  private const uint SwpNoZOrder = 0x0004;

  /// <summary>SetWindowPos: do not activate the window.</summary>
  private const uint SwpNoActivate = 0x0010;

  /// <summary>MONITOR_DEFAULTTONEAREST: the monitor nearest to the window when it is on none.</summary>
  private const uint MonitorDefaultToNearest = 0x00000002;

  /// <summary>WS_OVERLAPPEDWINDOW: the style of a standard resizable window with a title bar.</summary>
  private const uint WsOverlappedWindow = 0x00CF0000;

  /// <summary>
  /// Reads the real client size of a window from Windows.
  /// </summary>
  /// <param name="handle">Window handle.</param>
  /// <returns>Client size in pixels; null when the handle is zero or the call failed.</returns>
  public static WindowSize? GetClientSize(IntPtr handle)
  {
    if (handle == IntPtr.Zero || !GetClientRect(handle, out Rect client)) return null;
    return new WindowSize(client.Right - client.Left, client.Bottom - client.Top);
  }

  /// <summary>
  /// Resizes a window through Windows so its client area gets the given size; the top-left corner stays. Windows sends
  /// its normal resize messages, so WinForms and Stride update their sizes too.
  /// </summary>
  /// <param name="handle">Window handle.</param>
  /// <param name="size">Wanted client size.</param>
  /// <returns>True when Windows accepted the call.</returns>
  public static bool SetClientSize(IntPtr handle, WindowSize size)
  {
    if (handle == IntPtr.Zero || !GetWindowRect(handle, out Rect outer) || !GetClientRect(handle, out Rect client)) return false;

    // Frame size = outer minus client; keep it and change only the client part.
    int width = (outer.Right - outer.Left) + size.Width - (client.Right - client.Left);
    int height = (outer.Bottom - outer.Top) + size.Height - (client.Bottom - client.Top);
    return SetWindowPos(handle, IntPtr.Zero, 0, 0, width, height, SwpNoMove | SwpNoZOrder | SwpNoActivate);
  }

  /// <summary>
  /// Reads the DPI of the monitor a window is on (96 = 100 % display scale).
  /// </summary>
  /// <param name="handle">Window handle.</param>
  /// <returns>DPI; null when the handle is zero or the call failed.</returns>
  public static int? GetDpi(IntPtr handle)
  {
    if (handle == IntPtr.Zero) return null;
    uint dpi = GetDpiForWindow(handle);
    return dpi == 0 ? null : (int)dpi;
  }

  /// <summary>
  /// Gets the work area (monitor minus taskbar and docked bars) of the monitor the window is on, in physical pixels.
  /// </summary>
  /// <param name="handle">Native window handle.</param>
  /// <returns>Work area; null when it cannot be read.</returns>
  public static ScreenRect? GetWorkArea(IntPtr handle)
  {
    if (handle == IntPtr.Zero) return null;
    IntPtr monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
    if (monitor == IntPtr.Zero) return null;

    var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
    if (!GetMonitorInfo(monitor, ref info)) return null;
    Rect work = info.Work;
    return new ScreenRect(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top);
  }

  /// <summary>
  /// Gets the size a standard (resizable, titled) window frame adds to the client area at the window's DPI. Computed
  /// from the style, so it is right even while the window is borderless.
  /// </summary>
  /// <param name="handle">Native window handle.</param>
  /// <returns>Frame size (outer minus client); null when it cannot be computed.</returns>
  public static WindowSize? GetFrameSize(IntPtr handle)
  {
    if (GetDpi(handle) is not { } dpi) return null;
    var rect = new Rect();
    if (!AdjustWindowRectExForDpi(ref rect, WsOverlappedWindow, false, 0, (uint)dpi)) return null;
    return new WindowSize(rect.Right - rect.Left, rect.Bottom - rect.Top);
  }

  /// <summary>DPI of a window's monitor (per-monitor DPI aware process).</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <returns>DPI, or 0 for an invalid handle.</returns>
  [DllImport("user32.dll")]
  private static extern uint GetDpiForWindow(IntPtr hwnd);

  /// <summary>Gets the monitor a window is on.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="flags">What to return when the window is on no monitor.</param>
  /// <returns>Monitor handle, or zero.</returns>
  [DllImport("user32.dll")]
  private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

  /// <summary>Reads a monitor's bounds and work area.</summary>
  /// <param name="monitor">Monitor handle.</param>
  /// <param name="info">Receives the data; <see cref="MonitorInfo.Size"/> must be set.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

  /// <summary>Grows a client rectangle to the window rectangle for a style at a DPI.</summary>
  /// <param name="rect">Client rectangle in, window rectangle out.</param>
  /// <param name="style">Window style.</param>
  /// <param name="hasMenu">Whether the window has a menu bar.</param>
  /// <param name="extendedStyle">Extended window style.</param>
  /// <param name="dpi">DPI to compute for.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool AdjustWindowRectExForDpi(
    ref Rect rect, uint style, [MarshalAs(UnmanagedType.Bool)] bool hasMenu, uint extendedStyle, uint dpi);

  /// <summary>Native MONITORINFO.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct MonitorInfo
  {
    /// <summary>Size of the structure in bytes (cbSize).</summary>
    public uint Size;

    /// <summary>Monitor bounds (rcMonitor).</summary>
    public Rect Monitor;

    /// <summary>Work area (rcWork).</summary>
    public Rect Work;

    /// <summary>Flags (dwFlags).</summary>
    public uint Flags;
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

  /// <summary>Client rectangle of a window.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="rect">Client rectangle (left and top are 0).</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool GetClientRect(IntPtr hwnd, out Rect rect);

  /// <summary>Outer rectangle of a window, in screen coordinates.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="rect">Outer rectangle.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

  /// <summary>Changes a window's size, position or Z order.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="insertAfter">Z order reference (unused with SWP_NOZORDER).</param>
  /// <param name="x">Left (unused with SWP_NOMOVE).</param>
  /// <param name="y">Top (unused with SWP_NOMOVE).</param>
  /// <param name="width">Outer width.</param>
  /// <param name="height">Outer height.</param>
  /// <param name="flags">SWP_* flags.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}
