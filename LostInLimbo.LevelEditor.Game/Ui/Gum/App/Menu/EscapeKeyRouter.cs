namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu;

/// <summary>
/// Decides what the Esc key does. Pure logic (no Gum or Stride), so the rules are unit-testable.
/// </summary>
/// <remarks>
/// Rules, in priority order: a playing machinima is stopped; an open confirmation dialog is cancelled; an open main
/// menu goes back one level; an open toolbar dropdown is closed; otherwise an open overlay is closed; otherwise the main menu is opened.
/// </remarks>
public static class EscapeKeyRouter
{
  /// <summary>
  /// Decides what Esc does in the given UI state.
  /// </summary>
  /// <param name="isMenuOpen">Whether the main menu is open.</param>
  /// <param name="isOverlayOpen">Whether an overlay is open.</param>
  /// <param name="isMachinimaPlaying">Whether a machinima is playing (UI hidden).</param>
  /// <param name="isDialogOpen">Whether a confirmation dialog is open.</param>
  /// <param name="isDropDownOpen">Whether a toolbar dropdown (debug overlay parts) is open.</param>
  /// <returns>Action to perform.</returns>
  public static EnEscapeAction Decide(bool isMenuOpen, bool isOverlayOpen, bool isMachinimaPlaying = false, bool isDialogOpen = false,
                                      bool isDropDownOpen = false)
  {
    if (isMachinimaPlaying) return EnEscapeAction.StopMachinima;
    if (isDialogOpen) return EnEscapeAction.CancelDialog;
    if (isMenuOpen) return EnEscapeAction.MenuBack;
    if (isDropDownOpen) return EnEscapeAction.CloseDropDown;
    if (isOverlayOpen) return EnEscapeAction.CloseOverlay;
    return EnEscapeAction.OpenMenu;
  }
}
