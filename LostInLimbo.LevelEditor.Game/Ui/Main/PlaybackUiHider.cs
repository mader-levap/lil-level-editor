using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Ui.Main;

/// <summary>
/// Hides UI elements while a machinima plays and shows exactly those again afterwards, except elements that must stay
/// (the debug overlay's world labels). Engine-free: element visibility is read and written through delegates.
/// </summary>
/// <remarks>
/// Elements already hidden when playback starts (closed overlay panels) are not remembered, so they stay hidden after
/// it ends. Game thread only.
/// </remarks>
/// <typeparam name="T">Element type.</typeparam>
public sealed class PlaybackUiHider<T> where T : class
{
  /// <summary>Elements hidden by the last <see cref="Hide"/>; empty when nothing is hidden.</summary>
  private readonly List<T> _hidden = [];

  /// <summary>Whether elements are hidden now (between <see cref="Hide"/> and <see cref="Restore"/>).</summary>
  public bool IsHiding { get; private set; }

  /// <summary>
  /// Hides every visible element that is not kept, and remembers them. Does nothing while already hiding.
  /// </summary>
  /// <param name="elements">Elements to consider.</param>
  /// <param name="isVisible">Reads an element's visibility.</param>
  /// <param name="setVisible">Writes an element's visibility.</param>
  /// <param name="keep">True for elements that stay as they are.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public void Hide(IEnumerable<T> elements, Func<T, bool> isVisible, Action<T, bool> setVisible, Func<T, bool> keep)
  {
    ArgumentNullException.ThrowIfNull(elements);
    ArgumentNullException.ThrowIfNull(isVisible);
    ArgumentNullException.ThrowIfNull(setVisible);
    ArgumentNullException.ThrowIfNull(keep);
    if (IsHiding) return;

    foreach (T element in elements)
    {
      if (keep(element) || !isVisible(element)) continue;
      _hidden.Add(element);
    }

    // Changed after the loop, so a collection that reacts to visibility changes is not modified while enumerated.
    foreach (T element in _hidden) setVisible(element, false);
    IsHiding = true;
  }

  /// <summary>
  /// Shows the elements hidden by <see cref="Hide"/> again and forgets them. Does nothing when nothing is hidden.
  /// </summary>
  /// <param name="setVisible">Writes an element's visibility.</param>
  /// <exception cref="ArgumentNullException"><paramref name="setVisible"/> is null.</exception>
  public void Restore(Action<T, bool> setVisible)
  {
    ArgumentNullException.ThrowIfNull(setVisible);
    if (!IsHiding) return;

    foreach (T element in _hidden) setVisible(element, true);
    _hidden.Clear();
    IsHiding = false;
  }
}
