using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Builds the debug materials of the level realization in code and caches one per kind and colour.
/// </summary>
/// <remarks>
/// A material's colour is a parameter shared by every entity using it, so each colour gets its own
/// material. Each kind compiles one shader permutation on first use; further colours only add parameters.
/// See <c>Docs/STRIDE-RENDERING.md</c>, section 1.
/// </remarks>
public sealed class LevelMaterials
{
  /// <summary>Glossiness of standard materials (0 = matte, 1 = mirror).</summary>
  private const float StandardGlossiness = 0.3f;

  /// <summary>Metalness of all materials (non-metallic).</summary>
  private const float Metalness = 0.0f;

  /// <summary>Glossiness of unlit materials: low, so the faint dielectric highlight stays negligible.</summary>
  private const float UnlitGlossiness = 0.0f;

  /// <summary>Emissive intensity of unlit materials.</summary>
  private const float UnlitIntensity = 1.0f;

  /// <summary>Emissive intensity of <see cref="EnMaterialKind.Emissive"/> materials (glowing bodies such as lamps).</summary>
  private const float EmissiveIntensity = 2.0f;

  /// <summary>Glossiness of glass materials.</summary>
  private const float GlassGlossiness = 0.9f;

  /// <summary>Opacity of glass materials (0 = invisible, 1 = opaque).</summary>
  private const float GlassAlpha = 0.3f;

  /// <summary>Opacity of translucent overlay materials (0 = invisible, 1 = opaque).</summary>
  private const float OverlayAlpha = 0.25f;

  /// <summary>Graphics device the materials are created for.</summary>
  private readonly GraphicsDevice _graphicsDevice;

  /// <summary>Content manager passed to material creation.</summary>
  private readonly ContentManager _content;

  /// <summary>Created materials by kind and colour.</summary>
  private readonly Dictionary<(EnMaterialKind Kind, Color Color), Material> _cache = [];

  /// <summary>
  /// Creates the material cache.
  /// </summary>
  /// <param name="graphicsDevice">Graphics device.</param>
  /// <param name="content">Content manager.</param>
  public LevelMaterials(GraphicsDevice graphicsDevice, ContentManager content)
  {
    _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));
    _content = content ?? throw new ArgumentNullException(nameof(content));
  }

  /// <summary>
  /// Gets the material of a kind and colour, creating it on first request.
  /// </summary>
  /// <param name="kind">Material kind.</param>
  /// <param name="color">Colour (sRGB).</param>
  /// <returns>Shared material; do not change its parameters.</returns>
  public Material Get(EnMaterialKind kind, Color color)
  {
    if (_cache.TryGetValue((kind, color), out Material? material)) return material;

    material = Material.New(_graphicsDevice, CreateDescriptor(kind, color), _content);
    _cache[(kind, color)] = material;
    return material;
  }

  /// <summary>
  /// Creates the descriptor of a material kind.
  /// </summary>
  /// <param name="kind">Material kind.</param>
  /// <param name="color">Colour (sRGB).</param>
  /// <returns>Material descriptor.</returns>
  /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
  private static MaterialDescriptor CreateDescriptor(EnMaterialKind kind, Color color)
  {
    MaterialAttributes attributes = kind switch
    {
      EnMaterialKind.Standard => new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(color)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(StandardGlossiness)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(Metalness)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
      },
      EnMaterialKind.Unlit => new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(Color.Black)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(UnlitGlossiness)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(Metalness)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
        Emissive = new MaterialEmissiveMapFeature(new ComputeColor(color)) { Intensity = new ComputeFloat(UnlitIntensity) },
      },
      EnMaterialKind.Emissive => new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(color)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(StandardGlossiness)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(Metalness)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
        Emissive = new MaterialEmissiveMapFeature(new ComputeColor(color))
        {
          Intensity = new ComputeFloat(EmissiveIntensity),
        },
      },
      EnMaterialKind.Glass => new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(color)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(GlassGlossiness)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(Metalness)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
        Transparency = new MaterialTransparencyBlendFeature
        {
          Alpha = new ComputeFloat(GlassAlpha),
          Tint = new ComputeColor(Color.White),
        },
      },
      EnMaterialKind.OverlayTranslucent => new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(Color.Black)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(UnlitGlossiness)),
        Specular = new MaterialMetalnessMapFeature(new ComputeFloat(Metalness)),
        SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
        Emissive = new MaterialEmissiveMapFeature(new ComputeColor(color)) { Intensity = new ComputeFloat(UnlitIntensity) },
        Transparency = new MaterialTransparencyBlendFeature
        {
          Alpha = new ComputeFloat(OverlayAlpha),
          Tint = new ComputeColor(Color.White),
        },
      },
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown material kind."),
    };
    return new MaterialDescriptor { Attributes = attributes };
  }
}
