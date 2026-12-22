using System;
using System.Windows.Forms;

namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Listens to the messages Windows sends to the editor window when it moves to another monitor or when a monitor changes, so
/// the monitor needs to be read only after such a message and not every frame.
/// </summary>
/// <remarks>
/// It only remembers that a message came. The window is changed later, in <see cref="WindowService.Update"/>, because
/// changing it while Windows is still handling the message would send further messages from inside this one.
/// Messages arrive on the game thread, which owns the window.
/// </remarks>
public sealed class MonitorMessageListener : NativeWindow, IDisposable
{
  /// <summary>WM_SETTINGCHANGE: a system setting changed; its wParam tells which one.</summary>
  public const int SettingChange = 0x001A;

  /// <summary>WM_WINDOWPOSCHANGED: the window was moved or resized (or only activated).</summary>
  public const int WindowPositionChanged = 0x0047;

  /// <summary>WM_DISPLAYCHANGE: a resolution changed, or a monitor was connected or disconnected.</summary>
  public const int DisplayChange = 0x007E;

  /// <summary>WM_DPICHANGED: the window has another display scale now.</summary>
  public const int DpiChanged = 0x02E0;

  /// <summary>SPI_SETWORKAREA, a wParam of <see cref="SettingChange"/>: the taskbar changed the work area.</summary>
  public const int SetWorkArea = 0x002F;

  /// <summary>Whether a message came since the last <see cref="TakeChange"/>; true at first, so the monitor is read once.</summary>
  private bool _hasChange = true;

  /// <summary>
  /// Starts listening to a window.
  /// </summary>
  /// <param name="windowHandle">Native handle of a window of this thread.</param>
  public MonitorMessageListener(IntPtr windowHandle)
  {
    AssignHandle(windowHandle);
  }

  /// <summary>
  /// Whether a message means that the window's monitor may have changed.
  /// </summary>
  /// <param name="message">Message number.</param>
  /// <param name="wParam">First parameter of the message.</param>
  /// <returns>True when the monitor must be read again.</returns>
  public static bool IsMonitorMessage(int message, nint wParam) => message switch
  {
    WindowPositionChanged or DisplayChange or DpiChanged => true,
    SettingChange => wParam == SetWorkArea,
    _ => false,
  };

  /// <summary>
  /// Tells whether the monitor may have changed since the last call, and forgets it.
  /// </summary>
  /// <returns>True when the monitor must be read again.</returns>
  public bool TakeChange()
  {
    bool hadChange = _hasChange;
    _hasChange = false;
    return hadChange;
  }

  /// <summary>
  /// Stops listening. Not needed after the window was destroyed, but harmless.
  /// </summary>
  public void Dispose()
  {
    ReleaseHandle();
  }

  /// <inheritdoc />
  protected override void WndProc(ref Message m)
  {
    if (IsMonitorMessage(m.Msg, m.WParam)) _hasChange = true;
    base.WndProc(ref m); // the window handles every message as before
  }
}
