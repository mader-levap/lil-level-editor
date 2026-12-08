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

  /// <summary>DPI of a window's monitor (per-monitor DPI aware process).</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <returns>DPI, or 0 for an invalid handle.</returns>
  [DllImport("user32.dll")]
  private static extern uint GetDpiForWindow(IntPtr hwnd);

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
