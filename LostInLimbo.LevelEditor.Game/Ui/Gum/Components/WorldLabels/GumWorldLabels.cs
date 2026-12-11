using System;
using System.Collections.Generic;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using Gum.GueDeriving;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;

/// <summary>
/// Gum shell of the world labels: blocks of text rows pinned to 3D points, drawn on top of the scene. The caller
/// sets the labels when they change and passes the camera's view-projection every frame.
/// </summary>
/// <remarks>
/// One full-window container without events, so labels never take pointer input from the camera. Each label is a
/// translucent rounded panel with one Gum label per row; its top-left corner sits on the projected anchor. Labels whose
/// anchor lies behind the camera are hidden. Add it to the Gum root before panels that should cover it.
/// </remarks>
public sealed class GumWorldLabels : IDisposable
{
  /// <summary>Padding inside a label block, pixels.</summary>
  private const float BlockPadding = 4;

  /// <summary>Corner radius of a label block's background, pixels; no larger than the padding, so text clears the curve.</summary>
  private const float BlockCornerRadius = 4;

  /// <summary>Vertical spacing between rows, pixels.</summary>
  private const float RowSpacing = 1;

  /// <summary>One label block and its anchor.</summary>
  /// <param name="Anchor">World point.</param>
  /// <param name="Block">Panel holding the rows.</param>
  private sealed record LabelBlock(Vector3 Anchor, ContainerRuntime Block);

  /// <summary>Blocks of the current labels.</summary>
  private readonly List<LabelBlock> _blocks = [];

  /// <summary>Full-window container; null until built and after disposal.</summary>
  private ContainerRuntime? _root;

  /// <summary>
  /// Gets the full-window container of the labels (a child of the Gum root), or null until built and after disposal.
  /// Machinima playback hides the rest of the UI but keeps this container, so the debug overlay's labels can be
  /// recorded.
  /// </summary>
  public GraphicalUiElement? Container => _root;

  /// <summary>Whether the labels are shown; false at start.</summary>
  public bool IsVisible
  {
    get => _root?.Visible ?? false;
    set
    {
      if (_root != null && _root.Visible != value) _root.Visible = value;
    }
  }

  /// <summary>
  /// Builds the (hidden, empty) container and adds it to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">Already built.</exception>
  public void Build()
  {
    if (_root != null) throw new InvalidOperationException("World labels were already built.");

    var root = new ContainerRuntime
    {
      HasEvents = false,
      Visible = false,
      Width = 0,
      WidthUnits = DimensionUnitType.RelativeToParent,
      Height = 0,
      HeightUnits = DimensionUnitType.RelativeToParent,
    };
    root.AddToRoot();
    _root = root;
  }

  /// <summary>
  /// Replaces the labels. Positions follow on the next <see cref="Update"/>.
  /// </summary>
  /// <param name="labels">New labels.</param>
  /// <exception cref="ArgumentNullException"><paramref name="labels"/> is null.</exception>
  public void SetLabels(IReadOnlyList<WorldLabel> labels)
  {
    ArgumentNullException.ThrowIfNull(labels);
    if (_root == null) return; // not built (or disposed): nothing to show

    foreach (LabelBlock old in _blocks) _root.RemoveChild(old.Block);
    _blocks.Clear();

    foreach (WorldLabel label in labels)
    {
      ContainerRuntime block = GumUiFactory.CreateRoundedPanel(BlockCornerRadius);
      block.HasEvents = false;
      block.Visible = false; // placed by Update
      block.Width = BlockPadding; // right padding added to the children's extent
      block.WidthUnits = DimensionUnitType.RelativeToChildren;
      block.Height = BlockPadding; // bottom padding added to the children's extent
      block.HeightUnits = DimensionUnitType.RelativeToChildren;

      var rows = new StackPanel { Spacing = RowSpacing, X = BlockPadding, Y = BlockPadding };
      foreach (WorldLabelRow row in label.Rows)
      {
        rows.AddChild(GumUiFactory.CreateLabel(row.Text, row.Color));
      }
      rows.Visual.HasEvents = false;
      block.AddChild(rows.Visual);

      _root.AddChild(block);
      _blocks.Add(new LabelBlock(label.Anchor, block));
    }
  }

  /// <summary>
  /// Places every label at its projected anchor; hides labels behind the camera. Cheap; call every frame while
  /// visible.
  /// </summary>
  /// <param name="viewProjection">Current camera view matrix times projection matrix.</param>
  public void Update(Matrix viewProjection)
  {
    if (_root == null || !_root.Visible) return;

    float canvasWidth = GraphicalUiElement.CanvasWidth;
    float canvasHeight = GraphicalUiElement.CanvasHeight;
    foreach (LabelBlock entry in _blocks)
    {
      bool onScreen = WorldLabelProjection.TryProject(entry.Anchor, viewProjection, canvasWidth, canvasHeight, out Vector2 screen);
      if (entry.Block.Visible != onScreen) entry.Block.Visible = onScreen;
      if (!onScreen) continue;
      entry.Block.X = screen.X;
      entry.Block.Y = screen.Y;
    }
  }

  /// <summary>
  /// Removes the labels from the Gum root. Safe to call twice.
  /// </summary>
  public void Dispose()
  {
    if (_root == null) return;
    _root.RemoveFromRoot();
    _root = null;
    _blocks.Clear();
  }
}
