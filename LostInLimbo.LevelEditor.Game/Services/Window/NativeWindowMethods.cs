using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Win32 calls for the window size and the monitors, used where WinForms and Stride are wrong. After a display scale change,
/// WinForms (and so Stride's <c>GameWindow.ClientBounds</c>) can keep reporting the old client size and ignore a request for
/// that size; see <c>Docs/Stride/STRIDE-OPT-GRAPHICS.md</c>, section 6b. Stride reads the monitors
/// (<c>GraphicsAdapter.Outputs</c>) only once, when the application starts.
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

  /// <summary>SW_SHOWNOACTIVATE: show the window at its last size and position, also a minimized one, without activating it.</summary>
  private const int SwShowNoActivate = 4;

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
  /// Restores a minimized window without taking the focus from the window that has it.
  /// </summary>
  /// <param name="handle">Window handle; nothing happens for zero.</param>
  public static void RestoreWithoutFocus(IntPtr handle)
  {
    if (handle != IntPtr.Zero) ShowWindow(handle, SwShowNoActivate);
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
  /// Reads the monitor a window is on: the one showing the largest part of it, or the nearest one when it is on none.
  /// </summary>
  /// <param name="handle">Native window handle.</param>
  /// <returns>Monitor; null when it cannot be read.</returns>
  public static MonitorState? GetWindowMonitor(IntPtr handle)
  {
    if (GetDpi(handle) is not { } dpi) return null;
    IntPtr monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
    var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
    if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return null;
    return new MonitorState(new MonitorArea(monitor, ToScreenRect(info.Monitor)), ToScreenRect(info.Work), dpi);
  }

  /// <summary>
  /// Lists all monitors of the desktop.
  /// </summary>
  /// <returns>Monitors; empty when Windows reports none.</returns>
  public static IReadOnlyList<MonitorArea> GetMonitors()
  {
    var monitors = new List<MonitorArea>();
    EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr _, ref Rect bounds, IntPtr _) =>
    {
      monitors.Add(new MonitorArea(monitor, ToScreenRect(bounds)));
      return true; // go on with the next monitor
    }, IntPtr.Zero);
    return monitors;
  }

  /// <summary>
  /// Reads a known monitor again.
  /// </summary>
  /// <param name="monitor">Monitor handle from an earlier reading.</param>
  /// <param name="deviceName">Its device name, by which it is found when Windows gave it a new handle.</param>
  /// <returns>Monitor as it is now; null when it is gone.</returns>
  public static MonitorArea? FindMonitor(IntPtr monitor, string? deviceName)
  {
    var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
    if (GetMonitorInfo(monitor, ref info)) return new MonitorArea(monitor, ToScreenRect(info.Monitor));
    if (deviceName == null) return null;

    foreach (MonitorArea candidate in GetMonitors())
    {
      if (GetDeviceName(candidate.Handle) == deviceName) return candidate;
    }

    return null;
  }

  /// <summary>
  /// Gets Windows' device name of a monitor, such as <c>\\.\DISPLAY1</c>.
  /// </summary>
  /// <param name="monitor">Monitor handle.</param>
  /// <returns>Device name; null when the monitor is gone.</returns>
  public static string? GetDeviceName(IntPtr monitor)
  {
    var info = new MonitorInfoEx { Size = (uint)Marshal.SizeOf<MonitorInfoEx>() };
    return GetMonitorInfoEx(monitor, ref info) ? info.DeviceName : null;
  }

  /// <summary>
  /// Reads the sizes of a monitor's display modes. Slow (about 20 ms): call it only when the monitor changed.
  /// </summary>
  /// <param name="monitor">Monitor handle.</param>
  /// <returns>Sizes with duplicates (one per refresh rate and color depth); empty when the monitor is gone.</returns>
  public static IReadOnlyList<WindowSize> GetDisplayModeSizes(IntPtr monitor)
  {
    if (GetDeviceName(monitor) is not { } deviceName) return [];

    var sizes = new List<WindowSize>();
    var mode = new DisplayModeInfo { Size = (ushort)Marshal.SizeOf<DisplayModeInfo>() };
    // Index 0 makes Windows read the modes again; the other indexes answer from that reading.
    for (uint index = 0; EnumDisplaySettings(deviceName, index, ref mode); index++)
      sizes.Add(new WindowSize((int)mode.Width, (int)mode.Height));
    return sizes;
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

  /// <summary>
  /// Converts a Win32 rectangle.
  /// </summary>
  /// <param name="rect">Win32 rectangle.</param>
  /// <returns>Screen rectangle.</returns>
  private static ScreenRect ToScreenRect(Rect rect) =>
    new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);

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

  /// <summary>Reads a monitor's bounds, work area and device name.</summary>
  /// <param name="monitor">Monitor handle.</param>
  /// <param name="info">Receives the data; <see cref="MonitorInfoEx.Size"/> must be set.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool GetMonitorInfoEx(IntPtr monitor, ref MonitorInfoEx info);

  /// <summary>Called by <see cref="EnumDisplayMonitors"/> for each monitor.</summary>
  /// <param name="monitor">Monitor handle.</param>
  /// <param name="deviceContext">Unused here.</param>
  /// <param name="bounds">Monitor bounds.</param>
  /// <param name="data">Unused here.</param>
  /// <returns>True to go on with the next monitor.</returns>
  [return: MarshalAs(UnmanagedType.Bool)]
  private delegate bool MonitorCallback(IntPtr monitor, IntPtr deviceContext, ref Rect bounds, IntPtr data);

  /// <summary>Lists the monitors, before it returns.</summary>
  /// <param name="deviceContext">Zero for the whole desktop.</param>
  /// <param name="clip">Zero for no clipping.</param>
  /// <param name="callback">Called for each monitor.</param>
  /// <param name="data">Passed to the callback.</param>
  /// <returns>True on success.</returns>
  [DllImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool EnumDisplayMonitors(IntPtr deviceContext, IntPtr clip, MonitorCallback callback, IntPtr data);

  /// <summary>Reads one display mode of a monitor.</summary>
  /// <param name="deviceName">Device name of the monitor.</param>
  /// <param name="index">Mode index, from 0.</param>
  /// <param name="mode">Receives the mode; <see cref="DisplayModeInfo.Size"/> must be set.</param>
  /// <returns>True on success; false after the last mode.</returns>
  [DllImport("user32.dll", EntryPoint = "EnumDisplaySettingsW", CharSet = CharSet.Unicode)]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool EnumDisplaySettings(string deviceName, uint index, ref DisplayModeInfo mode);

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

  /// <summary>Native MONITORINFOEXW.</summary>
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  private struct MonitorInfoEx
  {
    /// <summary>Size of the structure in bytes (cbSize).</summary>
    public uint Size;

    /// <summary>Monitor bounds (rcMonitor).</summary>
    public Rect Monitor;

    /// <summary>Work area (rcWork).</summary>
    public Rect Work;

    /// <summary>Flags (dwFlags).</summary>
    public uint Flags;

    /// <summary>Device name (szDevice).</summary>
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
    public string DeviceName;
  }

  /// <summary>The parts of the native DEVMODEW used here, at their native offsets.</summary>
  [StructLayout(LayoutKind.Explicit, Size = 220)]
  private struct DisplayModeInfo
  {
    /// <summary>Size of the structure in bytes (dmSize).</summary>
    [FieldOffset(68)]
    public ushort Size;

    /// <summary>Width in pixels (dmPelsWidth).</summary>
    [FieldOffset(172)]
    public uint Width;

    /// <summary>Height in pixels (dmPelsHeight).</summary>
    [FieldOffset(176)]
    public uint Height;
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

  /// <summary>Shows, hides, minimizes or restores a window.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="command">SW_* command.</param>
  /// <returns>Whether the window was visible before.</returns>
  [DllImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static extern bool ShowWindow(IntPtr hwnd, int command);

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
