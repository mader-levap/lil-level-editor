using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Something transparent in view, for <see cref="BackdropPlan"/>.
/// </summary>
/// <param name="IsFrosted">Whether it is frosted glass, which shows the blurred images.</param>
/// <param name="Area">What it takes up on the screen.</param>
public readonly record struct TransparentThing(bool IsFrosted, ScreenArea Area);

/// <summary>
/// Decides when the blurred images behind frosted glass (<see cref="BackdropBlurFeature"/>) are made while transparent things are drawn.
/// Needs no graphics device.
/// </summary>
/// <remarks>
/// Images made just before a pane is drawn have all that is behind it, other frosted panes too. Making them for every pane would be a
/// waste, because most panes are beside each other. So they are made again only if something was drawn since on the same part of the screen.
/// </remarks>
public static class BackdropPlan
{
  /// <summary>Most times the images are made for one view, so that many panes behind each other can't slow the editor down.</summary>
  public const int MaxCount = 4;

  /// <summary>
  /// How close to a pane something has to be on the screen to be blurred into it, in halves of the screen. Wider than frosted glass blurs
  /// what is a room away.
  /// </summary>
  public const float Margin = 0.1f;

  /// <summary>
  /// Finds the panes before which the images are made.
  /// </summary>
  /// <param name="things">All transparent things in view, in the order in which they are drawn: the farthest first.</param>
  /// <param name="moments">
  /// Gets the indices of these panes, ascending: always the first pane, none without a pane. What was in it is removed. If there would be too
  /// many, the nearest panes come first, and those between them and the first pane show older images, without what was drawn since.
  /// </param>
  /// <exception cref="ArgumentNullException"><paramref name="moments"/> is null.</exception>
  public static void Fill(ReadOnlySpan<TransparentThing> things, List<int> moments)
  {
    ArgumentNullException.ThrowIfNull(moments);
    moments.Clear();
    for (int pane = 0; pane < things.Length; pane++)
      if (things[pane].IsFrosted && (moments.Count == 0 || IsAnyBehind(things[moments[^1]..pane], things[pane].Area))) moments.Add(pane);
    if (moments.Count > MaxCount) moments.RemoveRange(1, moments.Count - MaxCount);
  }

  /// <summary>
  /// Whether any of some things shows through a pane.
  /// </summary>
  /// <param name="things">Things that are farther away than the pane.</param>
  /// <param name="pane">Area of the pane.</param>
  /// <returns>True when one does.</returns>
  private static bool IsAnyBehind(ReadOnlySpan<TransparentThing> things, ScreenArea pane)
  {
    foreach (TransparentThing thing in things)
      if (pane.Overlaps(thing.Area, Margin)) return true;
    return false;
  }
}
