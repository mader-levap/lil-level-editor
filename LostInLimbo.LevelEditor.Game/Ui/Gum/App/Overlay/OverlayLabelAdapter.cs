using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Overlay;

/// <summary>
/// Translates the level realization's debug overlay labels into the generic world labels of
/// <see cref="GumWorldLabels"/>. Engine-free.
/// </summary>
public static class OverlayLabelAdapter
{
  /// <summary>
  /// Converts overlay labels to world labels.
  /// </summary>
  /// <param name="labels">Overlay labels.</param>
  /// <returns>World labels, same order; colours carried over unchanged.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="labels"/> is null.</exception>
  public static IReadOnlyList<WorldLabel> ToWorldLabels(IReadOnlyList<OverlayLabel> labels)
  {
    ArgumentNullException.ThrowIfNull(labels);
    return labels
      .Select(label => new WorldLabel(
        label.Anchor,
        label.Rows.Select(row => new WorldLabelRow(row.Text, new UiRgba(row.Color.R, row.Color.G, row.Color.B, row.Color.A))).ToArray()))
      .ToArray();
  }
}
