using System;
using Stride.Assets.Textures;
using Stride.Core.IO;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// How Stride has to import the pictures of lamps' light.
/// </summary>
/// <remarks>
/// The editor reads their pixels itself, so all of them have to be there at once, as they are: not compressed, in one size, not streamed.
/// Their opacity is a number of its own, so the colors must not be multiplied by it.
/// </remarks>
public static class LightTextures
{
  /// <summary>
  /// Makes the asset of a picture.
  /// </summary>
  /// <param name="source">Path of the image as the asset stores it.</param>
  /// <returns>Asset.</returns>
  public static TextureAsset Create(UFile source) =>
    new() { Source = source, Type = new ColorTextureType { PremultiplyAlpha = false }, IsCompressed = false, GenerateMipmaps = false, IsStreamable = false };

  /// <summary>
  /// Tells what is wrong with the settings of a texture.
  /// </summary>
  /// <param name="asset">Texture.</param>
  /// <returns>Problem; null when it is right.</returns>
  public static string? ProblemOf(TextureAsset asset)
  {
    ArgumentNullException.ThrowIfNull(asset);
    return asset is { Type: ColorTextureType { UseSRgbSampling: true, PremultiplyAlpha: false }, IsCompressed: false, GenerateMipmaps: false, IsStreamable: false }
      ? null
      : "It has to be of the type Color with sRGB sampling and without premultiplied alpha, not compressed, without mipmaps and not streamed. Otherwise the editor can't read it.";
  }
}
