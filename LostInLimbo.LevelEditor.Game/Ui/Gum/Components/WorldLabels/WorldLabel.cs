using System.Collections.Generic;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;

/// <summary>
/// One row of a world label: a line of text in a colour.
/// </summary>
/// <param name="Text">Row text.</param>
/// <param name="Color">Text colour.</param>
public sealed record WorldLabelRow(string Text, UiRgba Color);

/// <summary>
/// A label attached to a point in the 3D world, drawn in 2D on top of everything (projected every frame).
/// </summary>
/// <param name="Anchor">World point; the label's top-left corner is drawn there.</param>
/// <param name="Rows">Rows, top to bottom.</param>
public sealed record WorldLabel(Vector3 Anchor, IReadOnlyList<WorldLabelRow> Rows);
