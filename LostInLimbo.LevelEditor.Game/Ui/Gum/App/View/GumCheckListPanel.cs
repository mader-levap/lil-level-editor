using System;
using System.Collections.Generic;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Dropdown with several choices at once: a small solid card with one checkbox per entry (debug overlay parts, rendering
/// effects). A checkbox change takes effect at once and leaves the dropdown open.
/// </summary>
public sealed class GumCheckListPanel : GumDropDownPanel
{
  /// <summary>Radius of the card's corners, in pixels.</summary>
  private const float PanelCornerRadius = 6;

  /// <summary>Space between the card edge and the checkboxes, in pixels.</summary>
  private const float PanelPadding = 8;

  /// <summary>Vertical spacing between checkboxes, in pixels.</summary>
  private const float ItemSpacing = 4;

  /// <summary>Checkbox width relative to Gum's default, so the entries fit on one line.</summary>
  private const float CheckBoxWidthFactor = 2;

  /// <summary>Entries, from top to bottom.</summary>
  private readonly IReadOnlyList<Entry> _entries;

  /// <summary>
  /// Creates the panel. Call <see cref="GumDropDownPanel.Build"/> to create its visuals.
  /// </summary>
  /// <param name="entries">Entries, from top to bottom.</param>
  /// <exception cref="ArgumentNullException"><paramref name="entries"/> is null.</exception>
  public GumCheckListPanel(IReadOnlyList<Entry> entries)
  {
    _entries = entries ?? throw new ArgumentNullException(nameof(entries));
  }

  /// <inheritdoc />
  protected override GraphicalUiElement CreateRoot()
  {
    ContainerRuntime card = GumUiFactory.CreateRoundedPanel(PanelCornerRadius, solid: true);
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

    foreach (Entry entry in _entries) stack.AddChild(CreateCheckBox(entry));

    card.AddChild(stack.Visual);
    return card;
  }

  /// <summary>
  /// Creates the checkbox of an entry.
  /// </summary>
  /// <param name="entry">Entry.</param>
  /// <returns>Checkbox.</returns>
  private static CheckBox CreateCheckBox(Entry entry)
  {
    // State set before subscribing, so building does not report a change.
    var box = new CheckBox
    {
      Text = entry.Text,
      IsChecked = entry.IsChecked,
    };
    box.Width *= CheckBoxWidthFactor; // Gum's default width wraps the longer names
    box.Checked += (_, _) => entry.Changed(true);
    box.Unchecked += (_, _) => entry.Changed(false);
    return box;
  }

  /// <summary>
  /// One checkbox of the panel.
  /// </summary>
  /// <param name="Text">Text next to the checkbox.</param>
  /// <param name="IsChecked">State when the panel is built.</param>
  /// <param name="Changed">Called with the new state when the user changes it.</param>
  public sealed record Entry(string Text, bool IsChecked, Action<bool> Changed);
}
