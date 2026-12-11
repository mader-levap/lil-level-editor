using System;
using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Services.LevelReal;
using LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Gum view toolbar: a horizontal row of independent toggle buttons at the top-left, directly
/// under the app bar, that switch what the 3D view shows (for now only the debug overlay; Ctrl+D toggles it too).
/// Always visible; the editor toolbar and the overlay panels sit below it.
/// </summary>
public sealed class GumViewToolbar
{
  /// <summary>Distance of the toolbar from the window edge and app bar, in pixels.</summary>
  private const float Margin = 5;

  /// <summary>Horizontal spacing between toolbar buttons, in pixels.</summary>
  private const float ButtonSpacing = 4;

  /// <summary>Size of the toolbar buttons relative to normal icon buttons.</summary>
  private const float ButtonScale = 0.75f;

  /// <summary>
  /// Lower edge of the toolbar row, in pixels from the window top. Content placed under the
  /// toolbar starts here (plus its own margin).
  /// </summary>
  public const float Bottom = GumAppBar.Height + Margin + GumUiFactory.IconButtonSize * ButtonScale;

  /// <summary>Level realization whose view options the buttons switch.</summary>
  private readonly ILevelRealService _levelReal;

  /// <summary>Toggles the debug overlay; null until built.</summary>
  private ToggleButton? _btnDebugOverlay;

  /// <summary>
  /// Creates the toolbar. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="levelReal">Level realization whose view options the buttons switch.</param>
  /// <exception cref="ArgumentNullException"><paramref name="levelReal"/> is null.</exception>
  public GumViewToolbar(ILevelRealService levelReal)
  {
    _levelReal = levelReal ?? throw new ArgumentNullException(nameof(levelReal));
  }

  /// <summary>Root panel of the toolbar; null until <see cref="Build"/> is called.</summary>
  public StackPanel? Root { get; private set; }

  /// <summary>
  /// Builds the toolbar and adds it to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The toolbar was already built.</exception>
  public void Build()
  {
    if (Root != null) throw new InvalidOperationException("Toolbar was already built.");

    var stack = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      X = Margin,
      Y = GumAppBar.Height + Margin,
      Spacing = ButtonSpacing,
    };

    _btnDebugOverlay = GumUiFactory.CreateIconToggleButton(GumIcons.Eye, "Debug overlay", ButtonScale);
    _btnDebugOverlay.IsChecked = _levelReal.DebugOverlayVisible;
    _btnDebugOverlay.Click += (_, _) => OnDebugOverlayClicked();
    stack.AddChild(_btnDebugOverlay);

    stack.AddToRoot();
    Root = stack;
  }

  /// <summary>
  /// Switches the debug overlay on or off, as a click on its button does, and keeps the button in step. Used by the
  /// Ctrl+D shortcut.
  /// </summary>
  public void ToggleDebugOverlay()
  {
    bool visible = !_levelReal.DebugOverlayVisible;
    _levelReal.DebugOverlayVisible = visible;
    if (_btnDebugOverlay != null) _btnDebugOverlay.IsChecked = visible;
  }

  /// <summary>
  /// Handles a click on the debug overlay button: Gum already flipped its checked state, so the
  /// new state is passed on to the level realization.
  /// </summary>
  private void OnDebugOverlayClicked()
  {
    if (_btnDebugOverlay == null) return;
    _levelReal.DebugOverlayVisible = _btnDebugOverlay.IsChecked == true;
  }
}
