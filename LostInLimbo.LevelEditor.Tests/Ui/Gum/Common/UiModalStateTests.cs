using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.Common;

/// <summary>
/// Headless tests for <see cref="UiModalState"/>.
/// </summary>
public sealed class UiModalStateTests
{
  /// <summary>
  /// A dialog closed over an open menu leaves the state modal until the menu closes too.
  /// </summary>
  [Fact]
  public void StackedModals_ClosingTopKeepsModal()
  {
    // Arrange: Menu, then a dialog over it.
    var state = new UiModalState();
    object menu = new();
    object dialog = new();
    state.Set(menu, true);
    state.Set(dialog, true);

    // Act + Assert: The dialog closes, the menu still blocks input.
    state.Set(dialog, false);
    Assert.True(state.IsOpen);

    // Act + Assert: The menu closes.
    state.Set(menu, false);
    Assert.False(state.IsOpen);
  }

  /// <summary>
  /// Repeating a state changes nothing: opening twice needs one close; closing an unknown modal does nothing.
  /// </summary>
  [Fact]
  public void RepeatedStates_Idempotent()
  {
    // Arrange
    var state = new UiModalState();
    object menu = new();

    // Act + Assert: An unknown modal changes nothing; after two openings one close is enough.
    state.Set(new object(), false);
    Assert.False(state.IsOpen);
    state.Set(menu, true);
    state.Set(menu, true);
    state.Set(menu, false);
    Assert.False(state.IsOpen);
  }
}
