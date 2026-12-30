using System;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using Stride.Assets.Textures;
using Stride.Core.IO;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// How Stride has to import the images that the editor draws on surfaces itself.
/// </summary>
/// <remarks>
/// Masks aren't compressed: their channels are independent, and the shader takes slopes from neighboring pixels, so the blocks of a
/// compressed image would show.
/// </remarks>
public static class SurfaceTextures
{
  /// <summary>
  /// Makes the asset of an image.
  /// </summary>
  /// <param name="kind">What the image is for.</param>
  /// <param name="source">Path of the image as the asset stores it.</param>
  /// <returns>Asset.</returns>
  public static TextureAsset Create(EnSurfaceImage kind, UFile source) => new()
  {
    Source = source,
    IsCompressed = kind != EnSurfaceImage.Mask,
    Type = kind switch
    {
      EnSurfaceImage.Color => new ColorTextureType(),
      EnSurfaceImage.Normal => NormalMaps.CreateType(),
      EnSurfaceImage.Values => SurfaceMaps.CreateType(),
      EnSurfaceImage.Mask => new ColorTextureType { UseSRgbSampling = false },
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of image."),
    },
  };

  /// <summary>
  /// Tells what is wrong with the settings of a texture.
  /// </summary>
  /// <param name="kind">What the image is for.</param>
  /// <param name="asset">Texture.</param>
  /// <returns>Problem; null when it is right.</returns>
  public static string? ProblemOf(EnSurfaceImage kind, TextureAsset asset)
  {
    ArgumentNullException.ThrowIfNull(asset);
    if (!asset.GenerateMipmaps) return "It has to have mipmaps, or the surface would shimmer in the distance.";
    return kind switch
    {
      EnSurfaceImage.Color when asset.Type is not ColorTextureType { UseSRgbSampling: true } => "It has to be of the type Color, with sRGB sampling. Otherwise its colors would be wrong.",
      EnSurfaceImage.Normal when !NormalMaps.IsRight(asset.Type) => "It has to be of the type Normal Map, with InvertY off. Otherwise its relief would be the wrong way round.",
      EnSurfaceImage.Values when asset.Type is not GrayscaleTextureType => "It has to be of the type Grayscale. As a color, Stride would change its numbers.",
      EnSurfaceImage.Mask when asset.Type is not ColorTextureType { UseSRgbSampling: false } || asset.IsCompressed =>
        "It has to be of the type Color, without sRGB sampling and not compressed. Otherwise its three numbers would be changed.",
      _ => null,
    };
  }
}
