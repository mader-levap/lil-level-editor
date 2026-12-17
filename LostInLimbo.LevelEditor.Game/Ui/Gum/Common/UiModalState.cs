using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Ui.Gum.Common;

/// <summary>
/// Shared state telling whether a modal UI (for example the main menu) is open. While one is,
/// everything outside the modal UI ignores input: gameplay keyboard (<c>GameInput</c>), the camera
/// and editor hotkeys. Gum UI behind the modal is blocked by Gum itself (its <c>ModalRoot</c>).
/// </summary>
/// <remarks>
/// Plain and engine-free; one instance is registered as a game service. Modals can be stacked (a dialog over the menu),
/// so each one is tracked by itself.
/// </remarks>
public sealed class UiModalState
{
  /// <summary>Modal UIs that are open.</summary>
  private readonly HashSet<object> _open = new(ReferenceEqualityComparer.Instance);

  /// <summary>Whether any modal UI is open.</summary>
  public bool IsOpen => _open.Count > 0;

  /// <summary>
  /// Tells that a modal UI opened or closed. Repeating the same state changes nothing.
  /// </summary>
  /// <param name="modal">The modal UI itself.</param>
  /// <param name="isOpen">Whether it is open now.</param>
  /// <exception cref="ArgumentNullException"><paramref name="modal"/> is null.</exception>
  public void Set(object modal, bool isOpen)
  {
    ArgumentNullException.ThrowIfNull(modal);
    if (isOpen) _open.Add(modal);
    else _open.Remove(modal);
  }
}
