using System;
using System.Runtime.InteropServices;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Win32 calls that read the real state of the mouse buttons and correct Stride's, which is wrong after a release that
/// happened in another window.
/// </summary>
/// <remarks><c>DllImport</c>, not <c>LibraryImport</c>: the project does not allow unsafe code.</remarks>
internal static class NativeMouseMethods
{
  /// <summary>VK_LBUTTON: the physical left button.</summary>
  private const int VkLeftButton = 0x01;

  /// <summary>VK_RBUTTON: the physical right button.</summary>
  private const int VkRightButton = 0x02;

  /// <summary>SM_SWAPBUTTON: whether the left and right buttons are swapped in the Windows settings.</summary>
  private const int SmSwapButton = 23;

  /// <summary>WM_LBUTTONUP: the left button was released. Buttons in messages already have their swapped meaning.</summary>
  private const uint WmLeftButtonUp = 0x0202;

  /// <summary>
  /// Asks Windows whether the right mouse button is held at this moment, whichever window has focus.
  /// </summary>
  /// <returns>True while the button that acts as the right one is held.</returns>
  /// <remarks>
  /// Windows answers for the physical button, while window messages (and so Stride) use the swapped meaning. With
  /// swapped buttons, the physical left button is therefore the right one.
  /// </remarks>
  public static bool IsRightButtonHeld()
  {
    int button = GetSystemMetrics(SmSwapButton) != 0 ? VkLeftButton : VkRightButton;

    // The highest bit says that the button is down now, which makes the value negative.
    return GetAsyncKeyState(button) < 0;
  }

  /// <summary>
  /// Sends a window the message that the left mouse button was released. Stride has no public method to correct its
  /// button state; its window handler does it on this message, and ignores the message when the button is not held.
  /// </summary>
  /// <param name="handle">Handle of the game window; nothing happens when it is zero.</param>
  /// <remarks>Call on the game thread, which owns the window: the message is then handled before this returns.</remarks>
  public static void SendLeftButtonUp(IntPtr handle)
  {
    if (handle == IntPtr.Zero) return;
    SendMessage(handle, WmLeftButtonUp, IntPtr.Zero, IntPtr.Zero);
  }

  /// <summary>Sends a message to a window and waits until it is handled.</summary>
  /// <param name="hwnd">Window handle.</param>
  /// <param name="message">Message id.</param>
  /// <param name="wParam">First message value (held buttons for mouse messages).</param>
  /// <param name="lParam">Second message value (pointer position for mouse messages).</param>
  /// <returns>Result of the message.</returns>
  [DllImport("user32.dll", EntryPoint = "SendMessageW")]
  private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

  /// <summary>Reads the current state of a key or mouse button, not tied to the messages of this window.</summary>
  /// <param name="virtualKey">Virtual key code.</param>
  /// <returns>State bits; the highest bit is set while the key is down.</returns>
  [DllImport("user32.dll")]
  private static extern short GetAsyncKeyState(int virtualKey);

  /// <summary>Reads a system metric or setting.</summary>
  /// <param name="index">SM_* index.</param>
  /// <returns>The value; 0 also when the call failed.</returns>
  [DllImport("user32.dll")]
  private static extern int GetSystemMetrics(int index);
}
