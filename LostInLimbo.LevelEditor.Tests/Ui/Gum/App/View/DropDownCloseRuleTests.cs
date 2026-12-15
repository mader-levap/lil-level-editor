using LostInLimbo.LevelEditor.Ui.Gum.App.View;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.View;

/// <summary>
/// Headless tests for <see cref="DropDownCloseRule"/> (when an open toolbar dropdown closes by itself).
/// </summary>
public sealed class DropDownCloseRuleTests
{
  /// <summary>A push outside the dropdown and its arrow button closes the open dropdown.</summary>
  [Fact]
  public void ShouldClose_PushOutside_Closes()
  {
    // Act: Decide for a push over neither the dropdown nor its arrow.
    bool close = DropDownCloseRule.ShouldClose(isOpen: true, primaryPushed: true, pointerOverDropDown: false,
                                               pointerOverToggle: false);

    // Assert: The dropdown closes.
    Assert.True(close);
  }

  /// <summary>
  /// Nothing closes the dropdown while it is closed already, without a push, or with a push over the dropdown or its
  /// arrow button (the arrow's own click toggles it).
  /// </summary>
  /// <param name="isOpen">Whether the dropdown is open.</param>
  /// <param name="primaryPushed">Whether the primary button was pushed.</param>
  /// <param name="pointerOverDropDown">Whether the pointer is over the dropdown.</param>
  /// <param name="pointerOverToggle">Whether the pointer is over the arrow button.</param>
  [Theory]
  [InlineData(false, true, false, false)]
  [InlineData(true, false, false, false)]
  [InlineData(true, true, true, false)]
  [InlineData(true, true, false, true)]
  public void ShouldClose_OtherCases_StaysAsIs(bool isOpen, bool primaryPushed, bool pointerOverDropDown, bool pointerOverToggle)
  {
    // Act: Decide.
    bool close = DropDownCloseRule.ShouldClose(isOpen, primaryPushed, pointerOverDropDown, pointerOverToggle);

    // Assert: Nothing closes.
    Assert.False(close);
  }
}
