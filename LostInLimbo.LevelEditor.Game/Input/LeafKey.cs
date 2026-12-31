using System;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using Stride.Core.Mathematics;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// The key F: opens and closes the door or window under the pointer, or what else moves there, such as the door of a shower. While the mouse turns the camera, the pointer is hidden, and the middle of
/// the picture counts instead. Engine-free but for the names of the keys.
/// </summary>
public static class LeafKey
{
  /// <summary>The key.</summary>
  public const Keys Key = Keys.F;

  /// <summary>Middle of the picture.</summary>
  private static readonly Vector2 Middle = new(0.5f);

  /// <summary>
  /// Opens or closes a leaf when the key was pressed. Does nothing while the keyboard belongs to something else, such as a text box, or with
  /// Ctrl or Alt.
  /// </summary>
  /// <param name="gameInput">Capture-gated keyboard reads.</param>
  /// <param name="isPressed">Reports whether a key went down in this frame.</param>
  /// <param name="pointer">
  /// Where the pointer is, from (0, 0) at the upper left to (1, 1) at the lower right; null while it is hidden.
  /// </param>
  /// <param name="isOverUi">Whether the pointer is over a part of the UI, which hides the level.</param>
  /// <param name="level">What draws the level.</param>
  /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
  public static void Update(GameInput gameInput, Func<Keys, bool> isPressed, Vector2? pointer, bool isOverUi, ILevelRealService level)
  {
    ArgumentNullException.ThrowIfNull(gameInput);
    ArgumentNullException.ThrowIfNull(isPressed);
    ArgumentNullException.ThrowIfNull(level);
    if (!isPressed(Key) || !gameInput.IsKeyDown(Key) || gameInput.IsCtrlOrAltDown()) return;
    if (pointer != null && isOverUi) return;
    level.LeafAt(pointer ?? Middle)?.Toggle();
  }
}
