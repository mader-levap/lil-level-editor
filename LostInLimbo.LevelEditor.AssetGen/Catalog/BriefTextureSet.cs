using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// The pictures that a material can show, when it names a texture set. They are in one image, and the level decides which one a thing gets. On
/// the model, the picture lies with its lower left corner at 0, 0 of the texture coordinates, which are in meters.
/// </summary>
/// <param name="Name">Key of the texture set.</param>
/// <param name="ImageWidth">Width of the image, pixels.</param>
/// <param name="ImageHeight">Height of the image, pixels.</param>
/// <param name="Width">Width of a picture on the model, meters.</param>
/// <param name="Height">Height of a picture on the model, meters.</param>
/// <param name="Textures">The pictures, in the order of the catalog; empty when it has no such set.</param>
public sealed record BriefTextureSet(string Name, int ImageWidth, int ImageHeight, float Width, float Height, IReadOnlyList<BriefTexture> Textures)
{
  /// <summary>
  /// Pixels for a meter of the model: those of the coarsest picture, in the direction in which it is coarser.
  /// </summary>
  public double? PixelsPerMeter => Textures.Count == 0 || Width <= 0f || Height <= 0f ? null : Textures.Min(texture => Math.Min(texture.Width / (double)Width, texture.Height / (double)Height));

  /// <summary>
  /// Reads a set of the catalog.
  /// </summary>
  /// <param name="name">Key as the material names it.</param>
  /// <param name="set">The set; null when the catalog has none with this key.</param>
  /// <returns>The set for a brief.</returns>
  public static BriefTextureSet Of(string name, ThmTextureSet? set) => set == null
    ? new BriefTextureSet(name, 0, 0, 0f, 0f, [])
    : new BriefTextureSet(name, set.Image.Width, set.Image.Height, set.Size.X, set.Size.Y,
      [.. set.Textures.Select(texture => new BriefTexture(texture.Rect.Left, texture.Rect.Top, texture.Rect.Width, texture.Rect.Height, texture.Weight, AssetCatalog.Text(texture.Description)))]);
}

/// <summary>
/// One picture of a set.
/// </summary>
/// <param name="Left">First column in the image.</param>
/// <param name="Top">First row in the image, from above.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Weight">How often it is drawn, compared with the others.</param>
/// <param name="Description">What it shows; null when nobody wrote it.</param>
public sealed record BriefTexture(int Left, int Top, int Width, int Height, float Weight, string? Description);
