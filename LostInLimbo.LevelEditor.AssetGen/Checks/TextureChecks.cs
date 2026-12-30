using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Glb;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Checks that the color images on a model are as large as the catalog wants them for its asset, or else about as fine as it wants
/// them for all. Images of another size than 1 m (<see cref="MaterialNumbers.Repeat"/>) are as fine as they are on purpose.
/// </summary>
public static class TextureChecks
{
  /// <summary>How many times finer or coarser than wanted a texture may be.</summary>
  public const double Tolerance = 1.5;

  /// <summary>
  /// Runs the checks.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="mapped">Slots whose material has images.</param>
  /// <returns>Warnings. None about the resolution of a model that is stretched, because its real size isn't known.</returns>
  public static IEnumerable<Finding> Check(string subject, GlbModel model, AssetBrief brief, MappedSlots mapped)
  {
    ArgumentNullException.ThrowIfNull(subject);
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(brief);
    ArgumentNullException.ThrowIfNull(mapped);
    foreach ((string slot, ColorImage image) in ImagesOf(brief, mapped))
      if (brief.TextureSize is { } size)
      {
        if (image.LongestSide != size.Number)
          yield return Finding.Warning(subject,
            $"On \"{slot}\", {image.Name} has {image.Width} x {image.Height} pixels, but its longest side should have {size.Number} ({size.Source}).");
      }
      else if (brief.TextureResolution is { } wanted && RepeatOf(brief, slot) == null && MeasureUnstretched(model, brief, slot, image) is { } found
        && (found > wanted.Number * Tolerance || found * Tolerance < wanted.Number))
        yield return Finding.Warning(subject, FormattableString.Invariant(
          $"On \"{slot}\", {image.Name} has {found:0} pixels per meter, but {wanted.Number} are wanted ({wanted.Source})."));
  }

  /// <summary>
  /// Tells how large and how fine the color images are, whether that is right or not.
  /// </summary>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="mapped">Slots whose material has images.</param>
  /// <returns>One line for each image; without pixels per meter for a model that is stretched.</returns>
  public static IEnumerable<string> Describe(GlbModel model, AssetBrief brief, MappedSlots mapped)
  {
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(brief);
    ArgumentNullException.ThrowIfNull(mapped);
    foreach ((string slot, ColorImage image) in ImagesOf(brief, mapped))
    {
      string resolution = MeasureUnstretched(model, brief, slot, image) is { } found ? FormattableString.Invariant($", {found:0} pixels per meter") : string.Empty;
      yield return $"  {slot}: {image.Name}, {image.Width} x {image.Height}{resolution}";
    }
  }

  /// <summary>
  /// Finds the color images of all slots.
  /// </summary>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="mapped">Slots whose material has images.</param>
  /// <returns>Slots and images, in the order of the catalog.</returns>
  private static IEnumerable<(string Slot, ColorImage Image)> ImagesOf(AssetBrief brief, MappedSlots mapped) =>
    brief.Slots.SelectMany(slot => mapped.ColorImages.GetValueOrDefault(slot.Name, []).Select(image => (slot.Name, image)));

  /// <summary>
  /// Measures the resolution, unless the model is stretched.
  /// </summary>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="slot">Name of the slot.</param>
  /// <param name="image">Image on it.</param>
  /// <returns>Pixels per meter; null when they can't be told.</returns>
  private static double? MeasureUnstretched(GlbModel model, AssetBrief brief, string slot, ColorImage image) =>
    brief.Stretch == nameof(EnThmAxes.None) ? Measure(model, slot, image) / (RepeatOf(brief, slot) ?? 1f) : null;

  /// <summary>
  /// Tells how large the images of a slot are.
  /// </summary>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="slot">Name of the slot.</param>
  /// <returns>Meters along each side; null for the usual size.</returns>
  private static float? RepeatOf(AssetBrief brief, string slot) => brief.Slots.FirstOrDefault(entry => entry.Name == slot)?.Numbers.Repeat;

  /// <summary>
  /// Measures how many pixels of an image there are for a meter of a slot's surfaces.
  /// </summary>
  /// <param name="model">Content of the file.</param>
  /// <param name="slot">Name of the slot.</param>
  /// <param name="image">Image on it.</param>
  /// <returns>Pixels per meter along a side: the root of all pixels that the surfaces cover, by their whole area. Null without surfaces that show the image.</returns>
  public static double? Measure(GlbModel model, string slot, ColorImage image)
  {
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(image);
    double pixels = 0.0, area = 0.0;
    foreach (GlbSurface surface in model.Surfaces.Where(surface => surface.Material == slot && surface.HasTexCoords))
      for (int i = 0; i + GlbSurface.CornersPerTriangle <= surface.Indices.Count; i += GlbSurface.CornersPerTriangle)
      {
        int first = surface.Indices[i], second = surface.Indices[i + 1], third = surface.Indices[i + 2];
        area += Vector3.Cross(surface.Positions[second] - surface.Positions[first], surface.Positions[third] - surface.Positions[first]).Length() / 2.0;
        Vector2 one = surface.TexCoords[second] - surface.TexCoords[first], other = surface.TexCoords[third] - surface.TexCoords[first];
        pixels += Math.Abs((double)one.X * other.Y - (double)one.Y * other.X) / 2.0 * image.Width * image.Height;
      }
    return area > 0.0 ? Math.Sqrt(pixels / area) : null;
  }
}
