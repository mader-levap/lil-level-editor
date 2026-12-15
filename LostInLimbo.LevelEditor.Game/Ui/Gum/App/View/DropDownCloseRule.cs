namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Decides when an open toolbar dropdown closes by itself. Pure logic (no Gum or Stride), so the rule is unit-testable.
/// </summary>
public static class DropDownCloseRule
{
  /// <summary>
  /// Decides whether an open dropdown closes this frame: it does when the primary button is pushed anywhere outside
  /// the dropdown and outside the button that opens it (that button's own click toggles it).
  /// </summary>
  /// <param name="isOpen">Whether the dropdown is open.</param>
  /// <param name="primaryPushed">Whether the primary pointer button was pushed this frame.</param>
  /// <param name="pointerOverDropDown">Whether the pointer is over the dropdown or one of its children.</param>
  /// <param name="pointerOverToggle">Whether the pointer is over the button that opens the dropdown.</param>
  /// <returns><see langword="true"/> when the dropdown should close.</returns>
  public static bool ShouldClose(bool isOpen, bool primaryPushed, bool pointerOverDropDown, bool pointerOverToggle) =>
    isOpen && primaryPushed && !pointerOverDropDown && !pointerOverToggle;
}
