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
/// See <c>Docs/STRIDE-RENDERING.md</c>, section 1, and section 8 for the textured ones.
/// Owns the pattern textures and disposes them.
/// </remarks>
public sealed class LevelMaterials : IDisposable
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

  /// <summary>Created textured materials by image, size and tint.</summary>
  private readonly Dictionary<(string File, float SizeMetres, Color Tint), Material> _texturedCache = [];

  /// <summary>Textures of the textured materials.</summary>
  private readonly PatternTextures _textures;

  /// <summary>
  /// Creates the material cache.
  /// </summary>
  /// <param name="graphicsDevice">Graphics device.</param>
  /// <param name="content">Content manager.</param>
  /// <param name="warn">Called once for each pattern image that can't be used.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public LevelMaterials(GraphicsDevice graphicsDevice, ContentManager content, Action<string> warn)
  {
    _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));
    _content = content ?? throw new ArgumentNullException(nameof(content));
    _textures = new PatternTextures(graphicsDevice, warn);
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
  /// Gets a lit material like <see cref="EnMaterialKind.Standard"/> with a tinted pattern, creating it on first request.
  /// The pattern follows the world position, so it runs on across surfaces of any size; they must be aligned with the world's
  /// axes.
  /// </summary>
  /// <param name="file">File name of the pattern image (see <see cref="PatternImages"/>).</param>
  /// <param name="sizeMetres">Edge length of one repeat, metres.</param>
  /// <param name="tint">Colour (sRGB) the pattern is multiplied by.</param>
  /// <returns>Shared material, do not change its parameters; the flat one of the tint when the image can't be used.</returns>
  /// <exception cref="ObjectDisposedException">The cache was disposed.</exception>
  public Material GetTextured(string file, float sizeMetres, Color tint)
  {
    if (_textures.Get(file) is not { } texture) return Get(EnMaterialKind.Standard, tint);
    if (_texturedCache.TryGetValue((file, sizeMetres, tint), out Material? material)) return material;

    var descriptor = new MaterialDescriptor { Attributes = StandardAttributes(TiledPattern(texture, tint)) };
    material = Material.New(_graphicsDevice, descriptor, _content);
    // A parameter, not part of the shader: every other size would compile a shader of its own.
    foreach (MaterialPass pass in material.Passes) pass.Parameters.Set(ComputeColorWorldTiledKeys.TextureSize, sizeMetres);
    _texturedCache[(file, sizeMetres, tint)] = material;
    return material;
  }

  /// <summary>
  /// Disposes the pattern textures. Nothing drawn may use the textured materials any more.
  /// </summary>
  public void Dispose() => _textures.Dispose();

  /// <summary>
  /// Creates the colour of a tinted pattern, placed by the shader <c>ComputeColorWorldTiled</c>.
  /// </summary>
  /// <param name="texture">Pattern.</param>
  /// <param name="tint">Colour (sRGB).</param>
  /// <returns>The colour source.</returns>
  private static ComputeBinaryColor TiledPattern(Texture texture, Color tint)
  {
    var parameter = new ComputeColorParameterTexture();
    parameter.Texture.Texture = texture;
    var pattern = new ComputeShaderClassColor { MixinReference = "ComputeColorWorldTiled" };
    // In the order of the shader's parameters.
    pattern.Generics.Add("TTexture", parameter);
    pattern.Generics.Add("TSampler", new ComputeColorParameterSampler());
    return new ComputeBinaryColor(pattern, new ComputeColor(tint), BinaryOperator.Multiply);
  }

  /// <summary>
  /// Creates the attributes of a lit, non-metallic surface.
  /// </summary>
  /// <param name="color">Colour of the surface.</param>
  /// <returns>Material attributes.</returns>
  private static MaterialAttributes StandardAttributes(IComputeColor color) => new()
  {
    Diffuse = new MaterialDiffuseMapFeature(color),
    DiffuseModel = new MaterialDiffuseLambertModelFeature(),
    MicroSurface = new MaterialGlossinessMapFeature(new ComputeFloat(StandardGlossiness)),
    Specular = new MaterialMetalnessMapFeature(new ComputeFloat(Metalness)),
    SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
  };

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
      EnMaterialKind.Standard => StandardAttributes(new ComputeColor(color)),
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
