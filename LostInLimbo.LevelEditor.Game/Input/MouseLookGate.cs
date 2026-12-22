namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Decides whether the camera turns with the mouse this frame (<see cref="BasicCameraController"/>). Engine-free, so it
/// can be tested.
/// </summary>
/// <remarks>
/// Stride's report alone is not enough. When the button is released in another window (after Alt+Tab), Stride never hears
/// of it and reports the button as held until the next press and release, so the state is also asked from Windows.
/// </remarks>
public static class MouseLookGate
{
  /// <summary>
  /// Decides whether mouse look runs. Nothing is remembered between frames: a button that is still held when the user
  /// returns to the window continues the look.
  /// </summary>
  /// <param name="isReportedHeld">Whether Stride reports the look button as held, so it was pressed in the editor's window.</param>
  /// <param name="isReallyHeld">Whether Windows reports the look button as held (<see cref="NativeMouseMethods.IsRightButtonHeld"/>).</param>
  /// <param name="isWindowFocused">Whether the editor's window has focus; without it, the mouse belongs to another window.</param>
  /// <param name="isPointerOffUi">Whether the pointer is not over the UI; dragging there must not turn the camera.</param>
  /// <returns>True when the camera turns with the mouse.</returns>
  public static bool ShouldLook(bool isReportedHeld, bool isReallyHeld, bool isWindowFocused, bool isPointerOffUi)
  {
    return isReportedHeld && isReallyHeld && isWindowFocused && isPointerOffUi;
  }
}
