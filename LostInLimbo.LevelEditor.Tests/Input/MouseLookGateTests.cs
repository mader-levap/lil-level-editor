using LostInLimbo.LevelEditor.Input;

namespace LostInLimbo.LevelEditor.Tests.Input;

/// <summary>
/// Headless tests for <see cref="MouseLookGate"/>: when the camera turns with the mouse.
/// </summary>
public sealed class MouseLookGateTests
{
  /// <summary>
  /// The button is held over the level in the focused window: the camera turns.
  /// </summary>
  [Fact]
  public void ShouldLook_HeldOverLevelInFocusedWindow_True()
  {
    // Act
    bool look = MouseLookGate.ShouldLook(isReportedHeld: true, isReallyHeld: true, isWindowFocused: true, isPointerOffUi: true);

    // Assert: Ordinary mouse look.
    Assert.True(look);
  }

  /// <summary>
  /// The button was released in another window and the user came back: Stride still reports it as held, but the camera
  /// must not turn (BUG-10).
  /// </summary>
  [Fact]
  public void ShouldLook_ReleasedInAnotherWindow_False()
  {
    // Act
    bool look = MouseLookGate.ShouldLook(isReportedHeld: true, isReallyHeld: false, isWindowFocused: true, isPointerOffUi: true);

    // Assert: The real state wins over Stride's.
    Assert.False(look);
  }

  /// <summary>
  /// The user switched to another window and still holds the button: the mouse belongs to that window.
  /// </summary>
  [Fact]
  public void ShouldLook_WindowWithoutFocus_False()
  {
    // Act
    bool look = MouseLookGate.ShouldLook(isReportedHeld: true, isReallyHeld: true, isWindowFocused: false, isPointerOffUi: true);

    // Assert: No look without focus.
    Assert.False(look);
  }

  /// <summary>
  /// The button was pressed in another window, so Stride does not know of it: the camera does not turn.
  /// </summary>
  [Fact]
  public void ShouldLook_PressedInAnotherWindow_False()
  {
    // Act
    bool look = MouseLookGate.ShouldLook(isReportedHeld: false, isReallyHeld: true, isWindowFocused: true, isPointerOffUi: true);

    // Assert: A press outside the editor starts nothing.
    Assert.False(look);
  }

  /// <summary>
  /// The pointer is over the UI: dragging there never turns the camera.
  /// </summary>
  [Fact]
  public void ShouldLook_PointerOverUi_False()
  {
    // Act
    bool look = MouseLookGate.ShouldLook(isReportedHeld: true, isReallyHeld: true, isWindowFocused: true, isPointerOffUi: false);

    // Assert: The UI keeps the mouse.
    Assert.False(look);
  }
}
