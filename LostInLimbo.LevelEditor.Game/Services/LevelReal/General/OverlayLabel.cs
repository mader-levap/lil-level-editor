using System.Collections.Generic;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.General;

/// <summary>
/// One row of a debug overlay label: a line of text in a color.
/// </summary>
/// <param name="Text">Row text.</param>
/// <param name="Color">Text color (sRGB).</param>
public sealed record OverlayLabelRow(string Text, Color Color);

/// <summary>
/// A debug overlay label: rows of text shown at a world point. Neutral data for the UI, free of level-data types.
/// </summary>
/// <param name="Anchor">Point the label is attached to, Stride world coordinates.</param>
/// <param name="Rows">Rows, top to bottom.</param>
/// <param name="Base">Height of the lowest cell it belongs to, a Z cell coordinate; the height limit hides it by that.</param>
public sealed record OverlayLabel(Vector3 Anchor, IReadOnlyList<OverlayLabelRow> Rows, int Base);
