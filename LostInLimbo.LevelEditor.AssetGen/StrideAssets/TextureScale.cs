using System.Collections.Generic;
using System.Linq;
using Stride.Core.Mathematics;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// How large the images of a material are. The texture coordinates of models stay meters, which wear needs; the images are scaled where they are read.
/// </summary>
public static class TextureScale
{
  /// <summary>
  /// Sets how many meters the images of a material cover, as far as they still have the usual size. What was set in Game Studio stays.
  /// </summary>
  /// <param name="attributes">Material.</param>
  /// <param name="repeat">Meters along each side; null for the usual 1 m.</param>
  /// <returns>Whether anything was changed.</returns>
  public static bool Set(MaterialAttributes attributes, float? repeat)
  {
    if (repeat is null or 1f) return false;
    ComputeTextureBase[] usual = [.. TexturesOf(attributes).Where(texture => texture.Scale == Vector2.One)];
    foreach (ComputeTextureBase texture in usual) texture.Scale = new Vector2(1f / repeat.Value);
    return usual.Length > 0;
  }

  /// <summary>
  /// Reads how many meters the images of a material cover.
  /// </summary>
  /// <param name="attributes">Material.</param>
  /// <returns>Meters along each side; null without images, or when they differ.</returns>
  public static float? RepeatOf(MaterialAttributes attributes)
  {
    Vector2[] scales = [.. TexturesOf(attributes).Select(texture => texture.Scale).Distinct()];
    return scales is [{ X: > 0f } scale] && scale.X == scale.Y ? 1f / scale.X : null;
  }

  /// <summary>
  /// Finds the textures of a material in all places where this tool puts some.
  /// </summary>
  /// <param name="attributes">Material.</param>
  /// <returns>Textures.</returns>
  private static IEnumerable<ComputeTextureBase> TexturesOf(MaterialAttributes attributes)
  {
    var specular = attributes.Specular as MaterialSpecularMapFeature;
    var emissive = attributes.Emissive as MaterialEmissiveMapFeature;
    IComputeNode?[] maps =
    [
      (attributes.Diffuse as MaterialDiffuseMapFeature)?.DiffuseMap, (attributes.Surface as MaterialNormalMapFeature)?.NormalMap,
      specular?.SpecularMap, specular?.Intensity, (attributes.Specular as MaterialMetalnessMapFeature)?.MetalnessMap,
      (attributes.MicroSurface as MaterialGlossinessMapFeature)?.GlossinessMap, (attributes.Occlusion as MaterialOcclusionMapFeature)?.AmbientOcclusionMap,
      emissive?.EmissiveMap,
    ];
    return maps.SelectMany(TexturesOf);
  }

  /// <summary>
  /// Finds the textures in a value and in what it is made of.
  /// </summary>
  /// <param name="node">Value; null for none.</param>
  /// <returns>Textures.</returns>
  private static IEnumerable<ComputeTextureBase> TexturesOf(IComputeNode? node) => node switch
  {
    null => [],
    ComputeTextureBase texture => [texture],
    _ => node.GetChildren().SelectMany(TexturesOf),
  };
}
