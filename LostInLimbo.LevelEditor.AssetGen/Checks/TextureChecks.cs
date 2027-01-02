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
/// them for all. Images of another size than 1 m (<see cref="MaterialNumbers.Repeat"/>) are as fine as they are on purpose, so their asset has to say how
/// large they are. Images of shared materials also have to lie on the model in meters. Of the pictures of a texture set
/// (<see cref="BriefTextureSet"/>), it checks that they fit their image and the model, and that they aren't too coarse.
/// </summary>
public static class TextureChecks
{
  /// <summary>How many times finer or coarser than wanted a texture may be.</summary>
  public const double Tolerance = 1.5;

  /// <summary>How far texture coordinates may reach beyond a picture of a texture set, meters. Around the pictures there is a border.</summary>
  public const float PlaceTolerance = 0.0005f;

  /// <summary>
  /// Runs the checks.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="mapped">Slots whose material has images.</param>
  /// <returns>Warnings, and errors for texture sets that don't fit. None about the resolution of a model that is stretched, because its real size isn't known.</returns>
  public static IEnumerable<Finding> Check(string subject, GlbModel model, AssetBrief brief, MappedSlots mapped)
  {
    ArgumentNullException.ThrowIfNull(subject);
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(brief);
    ArgumentNullException.ThrowIfNull(mapped);
    foreach ((string slot, ColorImage image) in ImagesOf(brief, mapped))
      if (SetOf(brief, slot) is { } set)
      {
        foreach (Finding finding in CheckSet(subject, model, brief, slot, image, set)) yield return finding;
      }
      else if (brief.TextureSize is { } size)
      {
        if (image.Width != size.Size.Width || image.Height != size.Size.Height)
          yield return Finding.Warning(subject,
            $"On \"{slot}\", {image.Name} has {image.Width} x {image.Height} pixels, but should have {size.Size.Width} x {size.Size.Height} ({size.Source}).");
        else if (IsShared(brief, slot) && MeasureUnstretched(model, brief, slot, image) is { } real
          && image.MeanSide / (RepeatOf(brief, slot) ?? 1f) is var expected && IsFarFrom(real, expected))
          yield return Finding.Warning(subject, FormattableString.Invariant(
            $"On \"{slot}\", {image.Name} has {real:0} pixels per meter, but for a shared material of its size it should be {expected:0}. Are the texture coordinates in meters?"));
      }
      else if (brief.TextureResolution is { } wanted)
      {
        if (RepeatOf(brief, slot) is { } repeat)
          yield return Finding.Warning(subject, FormattableString.Invariant(
            $"On \"{slot}\", {image.Name} covers {repeat} m (\"repeat\"), so nothing in the catalog says how many pixels it should have. Give the asset a \"textureSize\"."));
        else if (MeasureUnstretched(model, brief, slot, image) is { } found && IsFarFrom(found, wanted.Number))
          yield return Finding.Warning(subject, FormattableString.Invariant(
            $"On \"{slot}\", {image.Name} has {found:0} pixels per meter, but {wanted.Number} are wanted ({wanted.Source})."));
      }
  }

  /// <summary>
  /// Tells whether a resolution is more than <see cref="Tolerance"/> away from another one.
  /// </summary>
  /// <param name="found">Pixels per meter.</param>
  /// <param name="wanted">Pixels per meter that it should have.</param>
  /// <returns>True when it is much finer or coarser.</returns>
  private static bool IsFarFrom(double found, double wanted) => found > wanted * Tolerance || found * Tolerance < wanted;

  /// <summary>
  /// Tells whether the images of a slot are those of a shared material, which cover a known size.
  /// </summary>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="slot">Name of the slot.</param>
  /// <returns>True for a shared material, false for images that belong to the model.</returns>
  private static bool IsShared(AssetBrief brief, string slot) => brief.Slots.Any(entry => entry.Name == slot && entry.Shared != null);

  /// <summary>
  /// Checks a slot that shows a picture of a texture set.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="slot">Name of the slot.</param>
  /// <param name="image">Image with all pictures.</param>
  /// <param name="set">The set.</param>
  /// <returns>Findings.</returns>
  private static IEnumerable<Finding> CheckSet(string subject, GlbModel model, AssetBrief brief, string slot, ColorImage image, BriefTextureSet set)
  {
    if (image.Width != set.ImageWidth || image.Height != set.ImageHeight)
      yield return Finding.Error(subject,
        $"On \"{slot}\", {image.Name} has {image.Width} x {image.Height} pixels, but the texture set {set.Name} is for an image of {set.ImageWidth} x {set.ImageHeight}.");
    Vector2[] outside =
    [
      .. model.Surfaces.Where(surface => surface.Material == slot && surface.HasTexCoords).SelectMany(surface => surface.TexCoords)
        .Where(place => place.X < -PlaceTolerance || place.X > set.Width + PlaceTolerance || place.Y < -PlaceTolerance || place.Y > set.Height + PlaceTolerance),
    ];
    if (outside.Length > 0)
      yield return Finding.Error(subject, FormattableString.Invariant(
        $"On \"{slot}\", {outside.Length} corner(s) show something beside the picture, for example at texture coordinates {outside[0].X:0.####}, {outside[0].Y:0.####}. Pictures of the texture set {set.Name} reach from 0, 0 to {set.Width}, {set.Height}."));
    if (brief.TextureResolution is { } wanted && set.PixelsPerMeter is { } found && found * Tolerance < wanted.Number)
      yield return Finding.Warning(subject, FormattableString.Invariant(
        $"On \"{slot}\", the pictures of the texture set {set.Name} have {found:0} pixels per meter, but {wanted.Number} are wanted ({wanted.Source})."));
  }

  /// <summary>
  /// Finds the texture set of a slot.
  /// </summary>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="slot">Name of the slot.</param>
  /// <returns>The set; null when its material names none.</returns>
  private static BriefTextureSet? SetOf(AssetBrief brief, string slot) => brief.Slots.FirstOrDefault(entry => entry.Name == slot)?.TextureSet;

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
      string resolution = (SetOf(brief, slot) is { } set ? set.PixelsPerMeter : MeasureUnstretched(model, brief, slot, image)) is { } found ? FormattableString.Invariant($", {found:0} pixels per meter") : string.Empty;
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
