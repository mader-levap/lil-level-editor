using LostInLimbo.LevelEditor.Ui.Gum.Components.VerticalSlider;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.Components.VerticalSlider;

/// <summary>
/// Headless tests for <see cref="VerticalSliderDrag"/>.
/// </summary>
public sealed class VerticalSliderDragTests
{
  /// <summary>Height of the thumb, pixels.</summary>
  private const float Thumb = 16.0f;

  /// <summary>Numbers 0 to 10, 40 pixels apart; 10 is at 0.</summary>
  private static readonly VerticalSliderLayout Layout = new(0, 10, 1000.0f);

  /// <summary>
  /// A click beside the thumb jumps there, and holding the button goes on dragging, also beside the slider and beyond its ends.
  /// </summary>
  [Fact]
  public void PushAndMove_FollowsPointer()
  {
    // Arrange
    var drag = new VerticalSliderDrag();

    // Act + Assert
    Assert.Equal(5, drag.Update(Layout, 10, 205.0f, isPushedOver: true, isDown: true, Thumb));
    Assert.Equal(4, drag.Update(Layout, 5, 238.0f, isPushedOver: false, isDown: true, Thumb));
    Assert.Equal(0, drag.Update(Layout, 4, 9999.0f, isPushedOver: false, isDown: true, Thumb));
    Assert.Equal(0, drag.Update(Layout, 0, 40.0f, isPushedOver: false, isDown: false, Thumb));
    Assert.False(drag.IsDragging);
  }

  /// <summary>
  /// A button that was pushed elsewhere doesn't move the slider, and neither does one held while the slider was hidden.
  /// </summary>
  [Fact]
  public void HeldButton_NotPushedOverSlider_DoesNothing()
  {
    // Arrange
    var drag = new VerticalSliderDrag();

    // Act + Assert: Pushed elsewhere.
    Assert.Equal(7, drag.Update(Layout, 7, 300.0f, isPushedOver: false, isDown: true, Thumb));

    // Act + Assert: Let go in between.
    drag.Update(Layout, 7, 120.0f, isPushedOver: true, isDown: true, Thumb);
    drag.Cancel();
    Assert.Equal(7, drag.Update(Layout, 7, 300.0f, isPushedOver: false, isDown: true, Thumb));
  }

  /// <summary>
  /// Grabbing the thumb off its middle doesn't move it, also where steps are smaller than the thumb.
  /// </summary>
  [Fact]
  public void GrabThumb_OffMiddle_StaysUntilMoved()
  {
    // Arrange: 2 pixels per step; the thumb is grabbed 6 pixels below its middle.
    var layout = new VerticalSliderLayout(0, 200, 400.0f);
    var drag = new VerticalSliderDrag();
    float grabbed = layout.PositionOf(100) + 6.0f;

    // Act + Assert
    Assert.Equal(100, drag.Update(layout, 100, grabbed, isPushedOver: true, isDown: true, Thumb));
    Assert.Equal(97, drag.Update(layout, 100, grabbed + 6.0f, isPushedOver: false, isDown: true, Thumb));
  }
}
