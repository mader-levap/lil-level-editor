using System;
using Gum.Wireframe;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Gum dropdown of a view toolbar button: something shown under the button while it is open. Derived classes say what.
/// </summary>
/// <remarks>
/// Hidden until <see cref="Open"/>. Opening and closing is driven by <see cref="GumViewToolbar"/>.
/// </remarks>
public abstract class GumDropDownPanel
{
  /// <summary>Root of the dropdown; null until <see cref="Build"/> is called.</summary>
  public GraphicalUiElement? Root { get; private set; }

  /// <summary>Whether the dropdown is open (visible).</summary>
  public bool IsOpen => Root?.Visible == true;

  /// <summary>
  /// Builds the dropdown, hidden, at the given window position and adds it to the Gum root.
  /// </summary>
  /// <param name="x">Left edge, pixels from the window's left edge.</param>
  /// <param name="y">Top edge, pixels from the window's top edge.</param>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned, after the UI it must be drawn over.</remarks>
  /// <exception cref="InvalidOperationException">The dropdown was already built.</exception>
  public void Build(float x, float y)
  {
    if (Root != null) throw new InvalidOperationException("Dropdown was already built.");

    GraphicalUiElement root = CreateRoot();
    root.Visible = false;
    root.X = x;
    root.Y = y;
    root.AddToRoot();
    Root = root;
  }

  /// <summary>Shows the dropdown; does nothing when it is open or not built.</summary>
  public void Open()
  {
    if (Root == null || IsOpen) return;
    Root.Visible = true;
    Refresh();
    OnOpened();
  }

  /// <summary>Hides the dropdown; does nothing when it is not open.</summary>
  public void Close()
  {
    if (Root == null || !IsOpen) return;
    Root.Visible = false;
    OnClosed();
  }

  /// <summary>
  /// Shows the current state, which may have changed elsewhere. Called every frame while the dropdown is open, and right
  /// before <see cref="OnOpened"/>; must be cheap when nothing changed.
  /// </summary>
  public virtual void Refresh()
  {
  }

  /// <summary>
  /// Determines whether an element is the dropdown or lies inside it.
  /// </summary>
  /// <param name="element">Element to test (for example the one under the Gum cursor); null gives false.</param>
  /// <returns><see langword="true"/> when the element is the dropdown or one of its descendants.</returns>
  /// <remarks>Override it for a panel with a combo box: Gum shows the open list of one outside of the panel.</remarks>
  public virtual bool Contains(GraphicalUiElement? element) => Root != null && GumViewToolbar.IsInside(element, Root);

  /// <summary>
  /// Creates the visuals of the dropdown. Place and visibility are set by <see cref="Build"/>.
  /// </summary>
  /// <returns>Root element, not yet added to the Gum root.</returns>
  protected abstract GraphicalUiElement CreateRoot();

  /// <summary>Called right after the dropdown was shown.</summary>
  protected virtual void OnOpened()
  {
  }

  /// <summary>Called right after the dropdown was hidden.</summary>
  protected virtual void OnClosed()
  {
  }
}
