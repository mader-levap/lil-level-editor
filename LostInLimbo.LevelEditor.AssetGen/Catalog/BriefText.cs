using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Writes a brief as text for the console.
/// </summary>
public static class BriefText
{
  /// <summary>Models that are listed at most for a material; of the others only the number is told.</summary>
  private const int MaxModels = 5;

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
      $"  tags:        {(brief.Tags.Count > 0 ? string.Join(", ", brief.Tags) : "none")}",
      brief.Bounds is { } bounds
        ? $"  box:         {Point(bounds.Min)} to {Point(bounds.Max)}, size {Point(bounds.Max - bounds.Min)}"
        : "  box:         none",
      $"  pivot:       {brief.Pivot}",
      $"  stretched:   {brief.Stretch}",
      $"  triangles:   {(brief.TriangleLimit is { } limit ? $"at most {limit.Number} ({limit.Source})" : "no budget: none of its tags has one")}",
      $"  textures:    {Textures(brief)}",
    };
    if (brief.SharedWith.Count > 0) lines.Insert(2, $"  shared with: {string.Join(", ", brief.SharedWith)}");
    if (brief.Mount is { } mount) lines.Add($"  mounted on:  {mount}");
    if (brief.NeedsWalls is { } walls) lines.Add($"  needs walls: {walls}");
    if (brief.RestFaces is { } faces) lines.Add($"  may lie on:  {faces}");
    if (brief.TopDown is { } topDown) lines.Add($"  from above:  {topDown} (X and Y; simplified)");
    if (brief.Light is { } light) lines.Add($"  light:       {Light(light)}");
    lines.Add("  slots:");
    lines.AddRange(brief.Slots.SelectMany(Slot));
    if (brief.Slots.Count == 0) lines.Add("    none");
    else lines.Add("    Each gets images for color, normal, specular (or metal), roughness and ao, unless its description says otherwise.");
    if (brief.Boxes.Count > 0) lines.Add("  boxes to respect:");
    lines.AddRange(brief.Boxes.Select(box => $"    {box.Name}: {Point(box.Min)} to {Point(box.Max)}"));
    if (brief.Related.Count > 0) lines.Add("  related assets, not part of this model:");
    lines.AddRange(brief.Related.Select(related => $"    {related}"));
    if (brief.Notes.Count > 0) lines.Add("  notes:");
    lines.AddRange(brief.Notes.Select(note => $"    {note}"));
    lines.Add($"  for all assets: {brief.General ?? "no description"}");
    lines.Add("  Lengths are in meters, relative to the pivot: X to the right, +Y the front, Z up, as in Blender.");
    return lines;
  }

  /// <summary>
  /// Writes how large or fine textures should be.
  /// </summary>
  /// <param name="brief">Brief.</param>
  /// <returns>Text.</returns>
  private static string Textures(AssetBrief brief) => brief switch
  {
    { TextureSize: { } size } => $"{size.Size.Width} x {size.Size.Height} pixels ({size.Source})",
    { TextureResolution: { } resolution } => $"{resolution.Number} pixels per meter ({resolution.Source})",
    _ => "no resolution in the catalog",
  };

  /// <summary>
  /// Writes a light.
  /// </summary>
  /// <param name="light">Light.</param>
  /// <returns>Text.</returns>
  private static string Light(BriefLight light)
  {
    string direction = light.Direction is { } shines ? $", shines to {Point(shines)}" : string.Empty;
    string angle = light.Angle is { } degrees ? FormattableString.Invariant($", cone of {degrees:0.#} degrees") : string.Empty;
    string profile = light.Profile.Count > 0
      ? $", brightness from there to the {(light.Angle == null ? "opposite direction" : "edge of the cone")}: {string.Join(" ", light.Profile.Select(value => value.ToString("0.##", CultureInfo.InvariantCulture)))}"
      : string.Empty;
    return $"{light.Kind}, color {light.Color}, at {Point(light.Position)}{direction}{angle}{profile}";
  }

  /// <summary>
  /// Writes a slot with all its materials.
  /// </summary>
  /// <param name="slot">Slot.</param>
  /// <returns>Lines.</returns>
  private static IEnumerable<string> Slot(BriefSlot slot)
  {
    string material = slot.Material == null ? "material of the place in the level" : Material(slot.Material, LookOf(slot.Color, slot.ColorSet, slot.TextureSet, slot.Numbers.IsPrinted), slot.Shared, slot.Wear, slot.Numbers, slot.Description);
    yield return $"    {slot.Name}: {material}";
    if (slot.TakesWall)
      yield return "      only where it stands free. At a wall it has the finish of that wall, with any tiles or pattern: texture coordinates in meters, upright, going on around the edges";
    foreach (BriefReplacement other in slot.Replacements)
      yield return $"      {string.Join(", ", other.UsedBy)}: {Material(other.Material, LookOf(other.Color, other.ColorSet, other.TextureSet, other.Numbers.IsPrinted), other.Shared, other.Wear, other.Numbers, other.Description)}";
    if (slot.OtherModels.Count > 0)
    {
      string more = slot.OtherModels.Count > MaxModels ? $" and {slot.OtherModels.Count - MaxModels} more" : string.Empty;
      yield return $"      {slot.Material} is also used by {string.Join(", ", slot.OtherModels.Take(MaxModels))}{more}";
    }
    if (Advice(slot) is { } advice) yield return $"      -> {advice}";
  }

  /// <summary>
  /// Tells which kind of material a slot needs, as long as that isn't settled by the catalog.
  /// </summary>
  /// <param name="slot">Slot.</param>
  /// <returns>Sentence; null when there is nothing to decide.</returns>
  private static string? Advice(BriefSlot slot)
  {
    string[] missing =
    [
      .. new[] { (slot.Material, slot.Shared) }.Concat(slot.Replacements.Select(other => ((string?)other.Material, other.Shared)))
        .Where(material => material is (not null, null)).Select(material => material.Item1!),
    ];
    if (missing.Length == 0) return null;
    return slot.NeedsShared
      ? $"With textures, these need shared materials, which they don't name yet: {string.Join(", ", missing)}"
      : "With textures, it may have a material of its own: only this model uses it, and no look replaces it.";
  }

  /// <summary>
  /// Writes the color of a material, or all colors it can have.
  /// </summary>
  /// <param name="color">Color; null when it has none.</param>
  /// <param name="set">Its color set; null when it names none.</param>
  /// <param name="isPrinted">Whether its image lies over the color instead of being tinted.</param>
  /// <returns>Text; null when there is no color.</returns>
  private static string? ColorOf(string? color, BriefColorSet? set, bool isPrinted) =>
    set == null ? color == null ? null : $"color {color}"
    : set.Colors.Count == 0 ? $"color set {set.Name}, which the catalog lacks"
    : $"a color of the set {set.Name}{(isPrinted ? string.Empty : ", tinted in the level, so its image has to be light grey")} ("
      + string.Join(", ", set.Colors.Select(choice => FormattableString.Invariant($"{choice.Color} weight {choice.Weight}"))) + ")";

  /// <summary>
  /// Writes the color of a material and the pictures it can show.
  /// </summary>
  /// <param name="color">Color; null when it has none.</param>
  /// <param name="colors">Its color set; null when it names none.</param>
  /// <param name="pictures">Its texture set; null when it names none.</param>
  /// <param name="isPrinted">Whether its image lies over the color instead of being tinted.</param>
  /// <returns>Text; null when there is neither.</returns>
  private static string? LookOf(string? color, BriefColorSet? colors, BriefTextureSet? pictures, bool isPrinted)
  {
    string? text = ColorOf(color, colors, isPrinted);
    if (pictures == null) return text;
    string what = pictures.Textures.Count == 0
      ? $"texture set {pictures.Name}, which the catalog lacks"
      : FormattableString.Invariant($"a picture of the set {pictures.Name}, {pictures.Width} x {pictures.Height} m with its lower left corner at texture coordinates 0, 0, from an image of {pictures.ImageWidth} x {pictures.ImageHeight} pixels (")
        + string.Join("; ", pictures.Textures.Select(picture => FormattableString.Invariant($"{picture.Width} x {picture.Height} at {picture.Left}, {picture.Top} weight {picture.Weight}")
          + (picture.Description == null ? string.Empty : $": {picture.Description}"))) + ")";
    return text == null ? what : $"{text}, {what}";
  }

  /// <summary>
  /// Writes a material.
  /// </summary>
  /// <param name="key">Key.</param>
  /// <param name="color">What it says about its color and pictures (<see cref="LookOf"/>); null when it has none.</param>
  /// <param name="shared">Id of its shared material; null when it names none.</param>
  /// <param name="wear">How it wears out; null when it doesn't say.</param>
  /// <param name="numbers">Opacity, roughness, frost, glow, metalness and size of the images, as far as it has them, and whether it is printed.</param>
  /// <param name="description">What it looks like; null when nobody wrote it.</param>
  /// <returns>Text.</returns>
  private static string Material(string key, string? color, string? shared, string? wear, MaterialNumbers numbers, string? description) =>
    key + (color != null ? $", {color}" : string.Empty) + (shared != null ? $", shared material {shared}" : string.Empty)
    + (wear != null ? $", wears out as {wear}" : string.Empty)
    + (numbers.Opacity is { } opacity ? FormattableString.Invariant($", opacity {opacity}") : string.Empty)
    + (numbers.Roughness is { } roughness ? FormattableString.Invariant($", roughness {roughness}") : string.Empty)
    + (numbers.Frost is { } frost ? FormattableString.Invariant($", frost {frost}") : string.Empty)
    + (numbers.Glow is { } glow ? FormattableString.Invariant($", glow {glow}") : string.Empty)
    + (numbers.Metal is { } metal ? FormattableString.Invariant($", metal {metal}") : string.Empty)
    + (numbers.Repeat is { } repeat ? FormattableString.Invariant($", images of {repeat} m") : string.Empty)
    + (numbers.IsPrinted ? ", printed: its color shows where the image is transparent, so the image has the real colors of the ink" : string.Empty)
    + (description != null ? $": {description}" : string.Empty);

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
