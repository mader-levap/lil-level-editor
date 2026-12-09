using LostInLimbo.LevelEditor.Ui.Gum.App.Menu;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Menu;

/// <summary>
/// Headless tests for <see cref="EscapeKeyRouter"/> (what the Esc key does).
/// </summary>
public sealed class EscapeKeyRouterTests
{
  /// <summary>Nothing is open: Esc opens the main menu.</summary>
  [Fact]
  public void Decide_NothingOpen_OpensMenu()
  {
    // Act: Decide with the menu and overlays closed.
    EnEscapeAction action = EscapeKeyRouter.Decide(isMenuOpen: false, isOverlayOpen: false);

    // Assert: The menu opens.
    Assert.Equal(EnEscapeAction.OpenMenu, action);
  }

  /// <summary>An overlay is open: Esc closes it (existing behavior).</summary>
  [Fact]
  public void Decide_OverlayOpen_ClosesOverlay()
  {
    // Act: Decide with an overlay open and the menu closed.
    EnEscapeAction action = EscapeKeyRouter.Decide(isMenuOpen: false, isOverlayOpen: true);

    // Assert: The overlay closes.
    Assert.Equal(EnEscapeAction.CloseOverlay, action);
  }

  /// <summary>The menu is open: Esc goes back one level in the menu.</summary>
  [Fact]
  public void Decide_MenuOpen_GoesMenuBack()
  {
    // Act: Decide with the menu open.
    EnEscapeAction action = EscapeKeyRouter.Decide(isMenuOpen: true, isOverlayOpen: false);

    // Assert: The menu goes back.
    Assert.Equal(EnEscapeAction.MenuBack, action);
  }

  /// <summary>The menu and an overlay are open: the menu wins, so the overlay stays.</summary>
  [Fact]
  public void Decide_MenuAndOverlayOpen_GoesMenuBackFirst()
  {
    // Act: Decide with both open.
    EnEscapeAction action = EscapeKeyRouter.Decide(isMenuOpen: true, isOverlayOpen: true);

    // Assert: Only the menu reacts.
    Assert.Equal(EnEscapeAction.MenuBack, action);
  }

  /// <summary>A machinima plays: Esc stops it, whatever else is open, so the menu never opens during playback.</summary>
  [Theory]
  [InlineData(false, false)]
  [InlineData(false, true)]
  [InlineData(true, false)]
  [InlineData(true, true)]
  public void Decide_MachinimaPlaying_StopsMachinima(bool isMenuOpen, bool isOverlayOpen)
  {
    // Act: Decide while a machinima plays.
    EnEscapeAction action = EscapeKeyRouter.Decide(isMenuOpen, isOverlayOpen, isMachinimaPlaying: true);

    // Assert: Playback stops; nothing else reacts.
    Assert.Equal(EnEscapeAction.StopMachinima, action);
  }
}
