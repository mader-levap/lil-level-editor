using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Writes a brief as text for the console.
/// </summary>
public static class BriefText
{
  /// <summary>
  /// Writes a brief.
  /// </summary>
  /// <param name="brief">Brief.</param>
  /// <returns>Lines.</returns>
  public static IReadOnlyList<string> Lines(AssetBrief brief)
  {
    ArgumentNullException.ThrowIfNull(brief);
    var lines = new List<string>
    {
      $"{brief.Key} ({brief.Kind})",
      $"  model:       {brief.Model ?? "none, the catalog has to name one first"}",
      $"  description: {brief.Description ?? "none"}",
      brief.Bounds is { } bounds
        ? $"  box:         {Point(bounds.Min)} to {Point(bounds.Max)}, size {Point(bounds.Max - bounds.Min)}"
        : "  box:         none",
      $"  pivot:       {brief.Pivot}",
      $"  stretched:   {brief.Stretch}",
      $"  triangles:   at most {brief.TriangleLimit}",
      "  slots:",
    };
    lines.AddRange(brief.Slots.Select(Slot));
    if (brief.Slots.Count == 0) lines.Add("    none");
    else lines.Add("    Each gets images for color, normal, specular (or metal), roughness and ao, unless its description says otherwise.");
    if (brief.Boxes.Count > 0) lines.Add("  boxes to respect:");
    lines.AddRange(brief.Boxes.Select(box => $"    {box.Name}: {Point(box.Min)} to {Point(box.Max)}"));
    if (brief.Notes.Count > 0) lines.Add("  notes:");
    lines.AddRange(brief.Notes.Select(note => $"    {note}"));
    lines.Add($"  for all assets: {brief.General ?? "no description"}");
    lines.Add("  Lengths are in meters, relative to the pivot: X to the right, +Y the front, Z up, as in Blender.");
    return lines;
  }

  /// <summary>
  /// Writes a slot.
  /// </summary>
  /// <param name="slot">Slot.</param>
  /// <returns>Line.</returns>
  private static string Slot(BriefSlot slot)
  {
    if (slot.Material == null) return $"    {slot.Name}: material of the place in the level";
    string color = slot.Color != null ? $", color {slot.Color}" : string.Empty;
    string shared = slot.Shared != null ? $", shared material {slot.Shared}" : string.Empty;
    string description = slot.Description != null ? $": {slot.Description}" : string.Empty;
    return $"    {slot.Name}: {slot.Material}{color}{shared}{description}";
  }

  /// <summary>
  /// Writes a point or size.
  /// </summary>
  /// <param name="point">Point.</param>
  /// <returns>For example <c>[0.5, -0.25, 0]</c>, in millimeters at most.</returns>
  public static string Point(Vector3 point) => FormattableString.Invariant($"[{Round(point.X):0.###}, {Round(point.Y):0.###}, {Round(point.Z):0.###}]");

  /// <summary>
  /// Rounds to millimeters, without a minus before zero.
  /// </summary>
  /// <param name="value">Meters.</param>
  /// <returns>Meters.</returns>
  private static double Round(float value) => Math.Round(value, 3) + 0.0;
}
