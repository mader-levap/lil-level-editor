using System.Runtime.InteropServices;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Win32 calls for the real state of the mouse buttons, used where Stride's state is wrong: Stride misses a release that
/// happens in another window.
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
