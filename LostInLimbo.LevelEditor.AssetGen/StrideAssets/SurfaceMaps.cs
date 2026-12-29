using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Assets.Textures;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// How Stride's materials get reflection, metalness, roughness, ambient occlusion and glow from images or numbers.
/// </summary>
/// <remarks>
/// The numbers and the scale of the images are those of the patterns that the editor draws on walls and floors.
/// A material of Stride takes either a specular map or metalness. Without metalness nothing is metal, so a specular map is enough for
/// everything else; and what isn't metal on a metalness map reflects 2 %.
/// </remarks>
public static class SurfaceMaps
{
  /// <summary>Reflection of a white pixel of a specular map. Blender's "Specular IOR Level" has the same scale.</summary>
  private const float MaxReflection = 0.08f;

  /// <summary>Metalness without a map.</summary>
  private const float Metalness = 0f;

  /// <summary>Roughness without a map or a number of the catalog, 0 (mirror) to 1.</summary>
  private const float Roughness = 0.7f;

  /// <summary>Digits of a number that is worked out, so that no rounding error gets into the file.</summary>
  private const int Digits = 4;

  /// <summary>How much occlusion also dims lamps and the sun. The normal map shades what faces away from them.</summary>
  private const float DirectOcclusion = 0f;

  /// <summary>How strongly a white pixel of an emissive map glows. More than the editor's flat glowing colors, because an image can only make it weaker.</summary>
  private const float EmissiveIntensity = 5f;

  /// <summary>
  /// How strongly a white material glows whose glow is 1. Stronger than an emissive map, because what stands beside a lamp is lit so
  /// brightly that milk glass would look gray next to it.
  /// </summary>
  private const float OwnGlowIntensity = 40f;

  /// <summary>
  /// Makes the import settings of all these maps except the emissive one, which is a color image: one channel of plain numbers.
  /// </summary>
  /// <returns>Settings.</returns>
  public static ITextureType CreateType() => new GrayscaleTextureType();

  /// <summary>
  /// Whether a texture is imported as plain numbers. As a color, 0.5 would become 0.21.
  /// </summary>
  /// <param name="type">Settings of a texture.</param>
  /// <returns>True when it is.</returns>
  public static bool IsRight(ITextureType? type) => type != null && !type.IsSRgb(ColorSpace.Linear);

  /// <summary>
  /// Makes the part of a material that says how light is reflected. Metal reflects its surroundings in its own color at flat angles too
  /// (<see cref="TintedEnvironment"/>), or round parts would get a pale outline from the sky.
  /// </summary>
  /// <param name="reflection">Reflection of the material.</param>
  /// <returns>Feature.</returns>
  public static MaterialSpecularMicrofacetModelFeature CreateSpecularModel(IMaterialSpecularFeature? reflection)
  {
    var model = new MaterialSpecularMicrofacetModelFeature();
    if (HasMetalMap(reflection) || reflection is MaterialMetalnessMapFeature { MetalnessMap: ComputeFloat { Value: > 0f } }) model.Environment = new TintedEnvironment();
    return model;
  }

  /// <summary>
  /// Makes the reflection of a material.
  /// </summary>
  /// <param name="specular">Specular map; null for none.</param>
  /// <param name="metal">Metalness map, which is used instead of a specular map; null for none.</param>
  /// <param name="number">Metalness without any map; null for something that isn't metal.</param>
  /// <returns>Feature; without any map it has the number for metalness.</returns>
  public static IMaterialSpecularFeature CreateReflection(Texture? specular, Texture? metal, float? number = null)
  {
    if (metal != null) return new MaterialMetalnessMapFeature(Values(metal));
    if (specular == null) return new MaterialMetalnessMapFeature(new ComputeFloat(number ?? Metalness));
    return new MaterialSpecularMapFeature
    {
      // The map is the intensity: as the color it would be red, since its texture has only that channel.
      SpecularMap = new ComputeColor(new Color4(MaxReflection, MaxReflection, MaxReflection, 1f).ToSRgb()),
      Intensity = Values(specular),
    };
  }

  /// <summary>
  /// Makes the roughness of a material.
  /// </summary>
  /// <param name="roughness">Roughness map; null for none.</param>
  /// <param name="number">Roughness without a map; null for that of an ordinary, rather matt surface.</param>
  /// <returns>Feature; without a map it has a number, as glossiness.</returns>
  public static IMaterialMicroSurfaceFeature CreateMicroSurface(Texture? roughness, float? number = null) => roughness == null
    ? new MaterialGlossinessMapFeature(new ComputeFloat(MathF.Round(1f - (number ?? Roughness), Digits)))
    // Stride wants glossiness, the opposite of roughness.
    : new MaterialGlossinessMapFeature(Values(roughness)) { Invert = true };

  /// <summary>
  /// Makes the ambient occlusion of a material.
  /// </summary>
  /// <param name="occlusion">Map.</param>
  /// <returns>Feature.</returns>
  public static IMaterialOcclusionFeature CreateOcclusion(Texture occlusion) => new MaterialOcclusionMapFeature
  {
    AmbientOcclusionMap = Values(occlusion),
    DirectLightingFactor = new ComputeFloat(DirectOcclusion),
    CavityMap = null,
  };

  /// <summary>
  /// Makes the glow of a material. It only looks bright and lights nothing else; that is what the light of an asset is for.
  /// </summary>
  /// <param name="emissive">Emissive map, a color image.</param>
  /// <returns>Feature.</returns>
  public static IMaterialEmissiveFeature CreateGlow(Texture emissive) =>
    new MaterialEmissiveMapFeature(new ComputeTextureColor(emissive)) { Intensity = new ComputeFloat(EmissiveIntensity) };

  /// <summary>
  /// Makes the glow of a material that glows in its own color.
  /// </summary>
  /// <param name="color">Its color map; null for none. The glow has the same picture, for example the weave of a lampshade.</param>
  /// <param name="glow">How strongly, as the catalog says it, 0 to 1.</param>
  /// <param name="canWear">Whether the editor can damage it.</param>
  /// <returns>Feature, whose color the editor can tint.</returns>
  public static IMaterialEmissiveFeature CreateOwnGlow(Texture? color, float glow, bool canWear)
  {
    MaterialEmissiveMapFeature feature = canWear ? new GlowingWearFeature() : new MaterialEmissiveMapFeature();
    IComputeColor tint = new ComputeColor(Color4.White);
    feature.EmissiveMap = color == null ? tint : new ComputeBinaryColor(new ComputeTextureColor(color), tint, BinaryOperator.Multiply);
    feature.Intensity = new ComputeFloat(MathF.Round(OwnGlowIntensity * glow, Digits));
    return feature;
  }

  /// <summary>
  /// Makes a material transparent, in the same way as the glass that the editor draws on simple shapes. Reflections stay as strong as they are.
  /// </summary>
  /// <param name="opacity">How little shows through, 0 to 1.</param>
  /// <returns>Feature.</returns>
  public static IMaterialTransparencyFeature CreateTransparency(float opacity) =>
    new MaterialTransparencyBlendFeature { Alpha = new ComputeFloat(opacity), Tint = new ComputeColor(Color4.White) };

  /// <summary>
  /// Whether a material has a specular map.
  /// </summary>
  /// <param name="feature">Its reflection.</param>
  /// <returns>True when it has.</returns>
  public static bool HasSpecularMap(IMaterialSpecularFeature? feature) =>
    feature is MaterialSpecularMapFeature specular && (specular.SpecularMap is not (null or ComputeColor) || IsMap(specular.Intensity));

  /// <summary>
  /// Whether a material has a metalness map.
  /// </summary>
  /// <param name="feature">Its reflection.</param>
  /// <returns>True when it has.</returns>
  public static bool HasMetalMap(IMaterialSpecularFeature? feature) => feature is MaterialMetalnessMapFeature metalness && IsMap(metalness.MetalnessMap);

  /// <summary>
  /// Whether a material has a roughness map. A map used as glossiness doesn't count: rough and smooth would be swapped.
  /// </summary>
  /// <param name="feature">Its micro surface.</param>
  /// <returns>True when it has.</returns>
  public static bool HasRoughnessMap(IMaterialMicroSurfaceFeature? feature) =>
    feature is MaterialGlossinessMapFeature { Invert: true } gloss && IsMap(gloss.GlossinessMap);

  /// <summary>
  /// Whether a material has an occlusion map.
  /// </summary>
  /// <param name="feature">Its occlusion.</param>
  /// <returns>True when it has.</returns>
  public static bool HasOcclusionMap(IMaterialOcclusionFeature? feature) => feature is MaterialOcclusionMapFeature occlusion && IsMap(occlusion.AmbientOcclusionMap);

  /// <summary>
  /// Whether a material has an emissive map.
  /// </summary>
  /// <param name="feature">Its glow.</param>
  /// <returns>True when it has.</returns>
  public static bool HasEmissiveMap(IMaterialEmissiveFeature? feature) =>
    feature is MaterialEmissiveMapFeature { EmissiveMap: { } map } && !IsOwnGlow(map);

  /// <summary>
  /// Reads how strongly a material glows in its own color.
  /// </summary>
  /// <param name="feature">Its glow.</param>
  /// <returns>Glow, as the catalog says it; null when it doesn't glow so, or when that is no plain number.</returns>
  public static float? OwnGlow(IMaterialEmissiveFeature? feature) =>
    feature is MaterialEmissiveMapFeature { EmissiveMap: { } map, Intensity: ComputeFloat intensity } && IsOwnGlow(map)
      ? MathF.Round(intensity.Value / OwnGlowIntensity, Digits)
      : null;

  /// <summary>
  /// Whether something glows in a color that the editor can tint, instead of with an image alone.
  /// </summary>
  /// <param name="map">Color of the glow.</param>
  /// <returns>True when it does.</returns>
  private static bool IsOwnGlow(IComputeColor map) =>
    map is ComputeColor or ComputeBinaryColor { Operator: BinaryOperator.Multiply, LeftChild: ComputeTextureColor, RightChild: ComputeColor };

  /// <summary>
  /// Whether a value comes from more than a number.
  /// </summary>
  /// <param name="value">Value.</param>
  /// <returns>True when it does.</returns>
  private static bool IsMap(IComputeScalar? value) => value is not (null or ComputeFloat);

  /// <summary>
  /// Reads numbers from a texture.
  /// </summary>
  /// <param name="texture">Texture.</param>
  /// <returns>Numbers.</returns>
  private static ComputeTextureScalar Values(Texture texture) => new(texture, TextureCoordinate.Texcoord0, Vector2.One, Vector2.Zero);
}
