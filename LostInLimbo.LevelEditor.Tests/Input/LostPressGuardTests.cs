using System.Collections.Generic;
using LostInLimbo.LevelEditor.Input;

namespace LostInLimbo.LevelEditor.Tests.Input;

/// <summary>
/// Headless tests for <see cref="LostPressGuard"/>: when a press of the left button is ended, and in which order the
/// engine and the UI are told.
/// </summary>
public sealed class LostPressGuardTests
{
  /// <summary>Entry of <see cref="_calls"/>: the engine was told that the button is up.</summary>
  private const string Engine = "engine";

  /// <summary>Entry of <see cref="_calls"/>: the UI was told to forget the press.</summary>
  private const string Ui = "ui";

  /// <summary>Actions of the guard, in the order they were called.</summary>
  private readonly List<string> _calls = [];

  /// <summary>Whether the fake engine reports the button as held.</summary>
  private bool _held;

  /// <summary>
  /// A drag in the focused window is left alone.
  /// </summary>
  [Fact]
  public void Update_HeldInFocusedWindow_NothingHappens()
  {
    // Arrange
    _held = true;
    LostPressGuard guard = CreateGuard(focused: true);

    // Act
    guard.Update();

    // Assert: Still held, nobody told.
    Assert.True(_held);
    Assert.Empty(_calls);
  }

  /// <summary>
  /// The window loses focus during a drag (BUG-12): the press ends in the engine first, because the UI reads the button
  /// from there and would otherwise take it for a new press. The following frames do nothing more.
  /// </summary>
  [Fact]
  public void Update_HeldWithoutFocus_EndsPressOnceEngineFirst()
  {
    // Arrange
    _held = true;
    LostPressGuard guard = CreateGuard(focused: false);

    // Act: Several frames without focus.
    guard.Update();
    guard.Update();
    guard.Update();

    // Assert: One release, in the right order.
    Assert.False(_held);
    Assert.Equal([Engine, Ui], _calls);
  }

  /// <summary>
  /// Without a press, losing focus changes nothing: the UI keeps its input state.
  /// </summary>
  [Fact]
  public void Update_NotHeldWithoutFocus_NothingHappens()
  {
    // Arrange
    LostPressGuard guard = CreateGuard(focused: false);

    // Act
    guard.Update();

    // Assert: Nobody told.
    Assert.Empty(_calls);
  }

  /// <summary>
  /// The engine still reports the button as held after it was told: the UI is not told, or it would see a new press.
  /// </summary>
  [Fact]
  public void Update_ReleaseHasNoEffect_UiIsNotTold()
  {
    // Arrange: The engine ignores the release.
    _held = true;
    LostPressGuard guard = CreateGuard(focused: false, releaseWorks: false);

    // Act
    guard.Update();

    // Assert: Only the engine was told.
    Assert.Equal([Engine], _calls);
  }

  /// <summary>
  /// Creates a guard over the fake button.
  /// </summary>
  /// <param name="focused">Whether the window has focus.</param>
  /// <param name="releaseWorks">Whether telling the engine releases the button.</param>
  /// <returns>The guard.</returns>
  private LostPressGuard CreateGuard(bool focused, bool releaseWorks = true)
  {
    return new LostPressGuard(
      isReportedHeld: () => _held,
      isWindowFocused: () => focused,
      releaseInEngine: () =>
      {
        _calls.Add(Engine);
        if (releaseWorks) _held = false;
      },
      forgetInUi: () => _calls.Add(Ui));
  }
}
