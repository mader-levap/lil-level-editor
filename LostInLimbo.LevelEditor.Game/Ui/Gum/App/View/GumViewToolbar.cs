using System;
using Gum;
using Gum.Forms.Controls;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Gum view toolbar: a horizontal row of independent toggle buttons at the top-left, directly
/// under the app bar, that switch what the 3D view shows (the debug overlay, which
/// Ctrl+D toggles too, and the realizer that draws the level).
/// Always visible; the editor toolbar and the overlay panels sit below it.
/// </summary>
/// <remarks>
/// The debug overlay button is a split button: the eye toggles the overlay, the thin arrow joined to its right opens
/// a dropdown (<see cref="GumDebugOverlayPartsPanel"/>) choosing which parts of the overlay are shown. The dropdown
/// closes on another arrow click, a click anywhere outside it (<see cref="Update"/>) or Esc (<see cref="CloseDropDown"/>).
/// </remarks>
public sealed class GumViewToolbar
{
  /// <summary>Distance of the toolbar from the window edge and app bar, in pixels.</summary>
  private const float Margin = 5;

  /// <summary>Horizontal spacing between toolbar buttons, in pixels.</summary>
  private const float ButtonSpacing = 4;

  /// <summary>Size of the toolbar buttons relative to normal icon buttons.</summary>
  private const float ButtonScale = 0.75f;

  /// <summary>Icon size of a dropdown arrow button at normal size, in pixels (scaled like the other buttons).</summary>
  private const float DropDownIconSize = 18;

  /// <summary>Space left and right of a dropdown arrow icon at normal size, in pixels (scaled like the other buttons).</summary>
  private const float DropDownIconPadding = 6;

  /// <summary>Gap between the toolbar and an open dropdown below it, in pixels.</summary>
  private const float DropDownGap = 2;

  /// <summary>
  /// Lower edge of the toolbar row, in pixels from the window top. Content placed under the
  /// toolbar starts here (plus its own margin).
  /// </summary>
  public const float Bottom = GumAppBar.Height + Margin + GumUiFactory.IconButtonSize * ButtonScale;

  /// <summary>Level realization whose view options the buttons switch.</summary>
  private readonly ILevelRealService _levelReal;

  /// <summary>Toggles the debug overlay; null until built.</summary>
  private ToggleButton? _btnDebugOverlay;

  /// <summary>Opens the debug overlay parts dropdown; null until built.</summary>
  private Button? _btnDebugOverlayParts;

  /// <summary>Dropdown choosing the debug overlay parts; null until built.</summary>
  private GumDebugOverlayPartsPanel? _debugOverlayParts;

  /// <summary>Switches between the advanced and the old realizer; null until built.</summary>
  private ToggleButton? _btnAdvancedRealizer;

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

  /// <summary>Whether a dropdown of the toolbar is open.</summary>
  public bool IsDropDownOpen => _debugOverlayParts?.IsOpen == true;

  /// <summary>
  /// Builds the toolbar and its dropdown and adds them to the Gum root.
  /// </summary>
  /// <remarks>
  /// Call only after <c>GumService.Default.Initialize</c> has returned, and after the other UI of the Gum root, so the
  /// dropdown is drawn over it.
  /// </remarks>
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

    // Eye and arrow touch each other, so they read as one split button.
    var debugOverlayGroup = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      Spacing = 0,
    };

    _btnDebugOverlay = GumUiFactory.CreateIconToggleButton(GumIcons.Eye, "Debug overlay", ButtonScale);
    _btnDebugOverlay.IsChecked = _levelReal.DebugOverlayVisible;
    _btnDebugOverlay.Click += (_, _) => OnDebugOverlayClicked();
    debugOverlayGroup.AddChild(_btnDebugOverlay);

    _btnDebugOverlayParts = GumUiFactory.CreateNarrowIconButton(
      GumIcons.Dropdown, "Debug overlay parts", DropDownIconSize, DropDownIconPadding, ButtonScale);
    // No tooltip: it would cover the dropdown that opens right under the button. (The text passed above is still the
    // fallback label when the icon file is missing.)
    _btnDebugOverlayParts.ToolTip = null;
    _btnDebugOverlayParts.Click +=(_, _) => ToggleDebugOverlayParts();
    debugOverlayGroup.AddChild(_btnDebugOverlayParts);

    stack.AddChild(debugOverlayGroup);

    _btnAdvancedRealizer = GumUiFactory.CreateIconToggleButton(GumIcons.Bricks, "Advanced placeholder (textured)", ButtonScale);
    _btnAdvancedRealizer.IsChecked = _levelReal.UseAdvancedRealizer;
    _btnAdvancedRealizer.Click += (_, _) => OnAdvancedRealizerClicked();
    stack.AddChild(_btnAdvancedRealizer);

    stack.AddToRoot();
    Root = stack;

    // Under the split button, left-aligned with its arrow (the arrow starts right after the eye: the group has no spacing).
    _debugOverlayParts = new GumDebugOverlayPartsPanel(_levelReal);
    _debugOverlayParts.Build(Margin + GumUiFactory.IconButtonSize * ButtonScale, Bottom + DropDownGap);
  }

  /// <summary>
  /// Closes an open dropdown when the primary button is pushed outside it and outside its arrow button. Call once per
  /// frame.
  /// </summary>
  public void Update()
  {
    if (!IsDropDownOpen || _debugOverlayParts == null || _btnDebugOverlayParts == null) return;

    var cursor = GumService.Default.Cursor;
    if (cursor == null) return;
    GraphicalUiElement? over = cursor.VisualOver;
    if (DropDownCloseRule.ShouldClose(IsDropDownOpen, cursor.PrimaryPush, _debugOverlayParts.Contains(over),
                                      IsInside(over, _btnDebugOverlayParts.Visual)))
      CloseDropDown();
  }

  /// <summary>Closes an open dropdown (Esc, machinima playback).</summary>
  public void CloseDropDown() => _debugOverlayParts?.Close();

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
  /// Determines whether an element is a given container or lies inside it.
  /// </summary>
  /// <param name="element">Element to test; null gives false.</param>
  /// <param name="container">Container.</param>
  /// <returns><see langword="true"/> when <paramref name="element"/> is <paramref name="container"/> or one of its descendants.</returns>
  internal static bool IsInside(GraphicalUiElement? element, GraphicalUiElement container)
  {
    for (GraphicalUiElement? current = element; current != null; current = current.Parent as GraphicalUiElement)
    {
      if (ReferenceEquals(current, container)) return true;
    }
    return false;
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

  /// <summary>
  /// Handles a click on the realizer button: Gum already flipped its checked state, so the new state is passed on to the
  /// level realization, which draws the level again.
  /// </summary>
  private void OnAdvancedRealizerClicked()
  {
    if (_btnAdvancedRealizer == null) return;
    _levelReal.UseAdvancedRealizer = _btnAdvancedRealizer.IsChecked == true;
  }

  /// <summary>
  /// Handles a click on the arrow of the debug overlay button: opens the parts dropdown, or closes it when open.
  /// </summary>
  private void ToggleDebugOverlayParts()
  {
    if (_debugOverlayParts == null) return;
    if (_debugOverlayParts.IsOpen) _debugOverlayParts.Close();
    else _debugOverlayParts.Open();
  }
}
