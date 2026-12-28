using System;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Keys of the height slider: Page Up and Page Down move it by one step, Home shows everything, End goes to the lowest position.
/// Engine-free but for the names of the keys.
/// </summary>
public static class HeightSliderKeys
{
  /// <summary>
  /// Moves the slider when one of its keys was pressed. Does nothing while the slider isn't there, while the keyboard belongs to something
  /// else, such as a text box, or with Ctrl or Alt.
  /// </summary>
  /// <param name="gameInput">Capture-gated keyboard reads.</param>
  /// <param name="isPressed">Reports whether a key went down in this frame.</param>
  /// <param name="slider">The slider.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void Update(GameInput gameInput, Func<Keys, bool> isPressed, HeightSliderModel slider)
  {
    ArgumentNullException.ThrowIfNull(gameInput);
    ArgumentNullException.ThrowIfNull(isPressed);
    ArgumentNullException.ThrowIfNull(slider);
    if (!slider.IsVisible || gameInput.IsCtrlOrAltDown()) return;

    if (WasPressed(Keys.PageUp)) slider.MoveTo(slider.Value + 1);
    if (WasPressed(Keys.PageDown)) slider.MoveTo(slider.Value - 1);
    if (WasPressed(Keys.Home)) slider.MoveTo(slider.Maximum);
    if (WasPressed(Keys.End)) slider.MoveTo(slider.Minimum);

    bool WasPressed(Keys key) => isPressed(key) && gameInput.IsKeyDown(key);
  }
}
