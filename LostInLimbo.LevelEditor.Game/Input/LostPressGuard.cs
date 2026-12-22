using System;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Ends a press of the left mouse button when the editor's window loses focus, so a drag in the UI does not go on after
/// the user returns. Engine-free, so it can be tested.
/// </summary>
/// <remarks>
/// When the button is released in another window (after Alt+Tab), Stride never hears of it: it reports the button as held
/// and ignores the next press. Gum takes the button from Stride, so both have to be told. The right button is not handled
/// here; only mouse look uses it, see <see cref="MouseLookGate"/>.
/// </remarks>
public sealed class LostPressGuard
{
  /// <summary>Whether the engine reports the left button as held.</summary>
  private readonly Func<bool> _isReportedHeld;

  /// <summary>Whether the editor's window has focus.</summary>
  private readonly Func<bool> _isWindowFocused;

  /// <summary>Makes the engine take the button as released.</summary>
  private readonly Action _releaseInEngine;

  /// <summary>Makes the UI forget the press without a click.</summary>
  private readonly Action _forgetInUi;

  /// <summary>
  /// Creates the guard.
  /// </summary>
  /// <param name="isReportedHeld">Tells whether the engine reports the left button as held.</param>
  /// <param name="isWindowFocused">Tells whether the editor's window has focus.</param>
  /// <param name="releaseInEngine">Makes the engine take the button as released, before it returns.</param>
  /// <param name="forgetInUi">Makes the UI forget the press, so its end does not count as a click.</param>
  public LostPressGuard(Func<bool> isReportedHeld, Func<bool> isWindowFocused, Action releaseInEngine, Action forgetInUi)
  {
    ArgumentNullException.ThrowIfNull(isReportedHeld);
    ArgumentNullException.ThrowIfNull(isWindowFocused);
    ArgumentNullException.ThrowIfNull(releaseInEngine);
    ArgumentNullException.ThrowIfNull(forgetInUi);
    _isReportedHeld = isReportedHeld;
    _isWindowFocused = isWindowFocused;
    _releaseInEngine = releaseInEngine;
    _forgetInUi = forgetInUi;
  }

  /// <summary>
  /// Ends a press that is still reported while the window has no focus. Call once per frame, before the UI and the
  /// scripts read the mouse.
  /// </summary>
  public void Update()
  {
    if (_isWindowFocused() || !_isReportedHeld()) return;

    _releaseInEngine();

    // The UI reads the button from the engine. If it is still held there, the UI would take it for a new press.
    if (_isReportedHeld()) return;
    _forgetInUi();
  }
}
