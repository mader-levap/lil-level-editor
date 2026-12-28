using System;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.VerticalSlider;

/// <summary>
/// Turns the pointer into the number a vertical slider is moved to. Engine-free.
/// </summary>
public sealed class VerticalSliderDrag
{
  /// <summary>Pointer's distance below the thumb's number when it was grabbed, pixels: grabbing alone doesn't move it.</summary>
  private float _grabOffset;

  /// <summary>Whether the button was pushed on the slider and is still held.</summary>
  public bool IsDragging { get; private set; }

  /// <summary>
  /// Handles one frame.
  /// </summary>
  /// <param name="layout">The slider's layout.</param>
  /// <param name="value">Its number.</param>
  /// <param name="pointer">Height of the pointer, pixels below the line of the highest number.</param>
  /// <param name="isPushedOver">Whether the button was pushed in this frame with the pointer over the slider.</param>
  /// <param name="isDown">Whether the button is held.</param>
  /// <param name="thumbSize">Height of the thumb, pixels.</param>
  /// <returns>Number to move to; <paramref name="value"/> when nothing happened.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="layout"/> is null.</exception>
  public int Update(VerticalSliderLayout layout, int value, float pointer, bool isPushedOver, bool isDown, float thumbSize)
  {
    ArgumentNullException.ThrowIfNull(layout);
    if (isPushedOver)
    {
      IsDragging = true;
      float offset = pointer - layout.PositionOf(value);
      _grabOffset = MathF.Abs(offset) <= thumbSize / 2.0f ? offset : 0.0f; // elsewhere the thumb jumps to the pointer
    }
    if (!isDown) IsDragging = false;
    return IsDragging ? layout.ValueAt(pointer - _grabOffset) : value;
  }

  /// <summary>Lets go, for example because the slider was hidden.</summary>
  public void Cancel() => IsDragging = false;
}
