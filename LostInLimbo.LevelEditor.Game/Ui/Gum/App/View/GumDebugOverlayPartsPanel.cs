using System;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Gum dropdown of the view toolbar's debug overlay button: a small solid card with one checkbox per overlay part
/// (chunk borders, areas, reservations). A checkbox change goes to the level realization at once.
/// </summary>
/// <remarks>
/// Hidden until <see cref="Open"/>. The checkboxes work whether the overlay is shown or not: the parts apply when it
/// is turned on. Opening and closing is driven by <see cref="GumViewToolbar"/>.
/// </remarks>
public sealed class GumDebugOverlayPartsPanel
{
  /// <summary>Radius of the card's corners, in pixels.</summary>
  private const float PanelCornerRadius = 6;

  /// <summary>Space between the card edge and the checkboxes, in pixels.</summary>
  private const float PanelPadding = 8;

  /// <summary>Vertical spacing between checkboxes, in pixels.</summary>
  private const float ItemSpacing = 4;

  /// <summary>Checkbox width relative to Gum's default, so the part names fit on one line.</summary>
  private const float CheckBoxWidthFactor = 2;

  /// <summary>Text of the chunk borders checkbox.</summary>
  private const string ChunkBordersText = "Chunk borders";

  /// <summary>Text of the areas checkbox.</summary>
  private const string AreasText = "Areas";

  /// <summary>Text of the reservations checkbox.</summary>
  private const string ReservationsText = "Reservations";

  /// <summary>Level realization whose overlay parts the checkboxes switch.</summary>
  private readonly ILevelRealService _levelReal;

  /// <summary>
  /// Creates the panel. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="levelReal">Level realization whose overlay parts the checkboxes switch.</param>
  /// <exception cref="ArgumentNullException"><paramref name="levelReal"/> is null.</exception>
  public GumDebugOverlayPartsPanel(ILevelRealService levelReal)
  {
    _levelReal = levelReal ?? throw new ArgumentNullException(nameof(levelReal));
  }

  /// <summary>Root card of the panel; null until <see cref="Build"/> is called.</summary>
  public ContainerRuntime? Root { get; private set; }

  /// <summary>Whether the panel is open (visible).</summary>
  public bool IsOpen => Root?.Visible == true;

  /// <summary>
  /// Builds the panel, hidden, at the given window position and adds it to the Gum root.
  /// </summary>
  /// <param name="x">Left edge, pixels from the window's left edge.</param>
  /// <param name="y">Top edge, pixels from the window's top edge.</param>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned, after the UI it must be drawn over.</remarks>
  /// <exception cref="InvalidOperationException">The panel was already built.</exception>
  public void Build(float x, float y)
  {
    if (Root != null) throw new InvalidOperationException("Debug overlay parts panel was already built.");

    ContainerRuntime card = GumUiFactory.CreateRoundedPanel(PanelCornerRadius, solid: true);
    card.Visible = false;
    card.X = x;
    card.Y = y;
    card.Width = PanelPadding; // right padding added to the children's extent
    card.WidthUnits = DimensionUnitType.RelativeToChildren;
    card.Height = PanelPadding; // bottom padding added to the children's extent
    card.HeightUnits = DimensionUnitType.RelativeToChildren;

    var stack = new StackPanel
    {
      Orientation = Orientation.Vertical,
      X = PanelPadding,
      Y = PanelPadding,
      Spacing = ItemSpacing,
    };

    DebugOverlayParts parts = _levelReal.DebugOverlayParts;
    stack.AddChild(CreatePartBox(ChunkBordersText, parts.ChunkBorders, (current, on) => current with { ChunkBorders = on }));
    stack.AddChild(CreatePartBox(AreasText, parts.Areas, (current, on) => current with { Areas = on }));
    stack.AddChild(CreatePartBox(ReservationsText, parts.Reservations, (current, on) => current with { Reservations = on }));

    card.AddChild(stack.Visual);
    card.AddToRoot();
    Root = card;
  }

  /// <summary>Shows the panel.</summary>
  public void Open()
  {
    if (Root != null) Root.Visible = true;
  }

  /// <summary>Hides the panel.</summary>
  public void Close()
  {
    if (Root != null) Root.Visible = false;
  }

  /// <summary>
  /// Determines whether an element is the panel or lies inside it.
  /// </summary>
  /// <param name="element">Element to test (for example the one under the Gum cursor); null gives false.</param>
  /// <returns><see langword="true"/> when the element is the panel or one of its descendants.</returns>
  public bool Contains(GraphicalUiElement? element) => Root != null && GumViewToolbar.IsInside(element, Root);

  /// <summary>
  /// Creates one checkbox that switches an overlay part.
  /// </summary>
  /// <param name="text">Checkbox text.</param>
  /// <param name="isChecked">Initial state.</param>
  /// <param name="apply">Returns the parts with this part set to the given state.</param>
  /// <returns>Checkbox.</returns>
  private CheckBox CreatePartBox(string text, bool isChecked, Func<DebugOverlayParts, bool, DebugOverlayParts> apply)
  {
    // State set before subscribing, so building does not write back to the service.
    var box = new CheckBox
    {
      Text = text,
      IsChecked = isChecked,
    };
    box.Width *= CheckBoxWidthFactor; // Gum's default width wraps the longer names
    box.Checked += (_, _) => _levelReal.DebugOverlayParts = apply(_levelReal.DebugOverlayParts, true);
    box.Unchecked += (_, _) => _levelReal.DebugOverlayParts = apply(_levelReal.DebugOverlayParts, false);
    return box;
  }
}
