using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Builds the materials of the level realization in code and caches them: flat ones per kind and color, and textured ones
/// per pattern, size, tint, wear and line spacing.
/// </summary>
/// <remarks>
/// A material's color is a parameter shared by every entity using it, so each color gets its own
/// material. Each kind compiles one shader permutation on first use; further colors only add parameters.
/// See <c>Docs/Stride/STRIDE-RENDERING.md</c>, section 1, and sections 8 and 9 for the textured ones.
/// Owns the pattern textures and disposes them.
/// </remarks>
public sealed class LevelMaterials : IDisposable
{
  /// <summary>Glossiness of standard materials (0 = matte, 1 = mirror).</summary>
  private const float StandardGlossiness = 0.3f;

  /// <summary>Metalness of flat materials, and of patterns without a metalness image (non-metallic).</summary>
  private const float Metalness = 0.0f;

  /// <summary>
  /// How much the ambient occlusion of patterns also dims lamps and the sun, 0 to 1. None: relief already shades the sides
  /// that face away from them.
  /// </summary>
  private const float DirectOcclusion = 0.0f;

  /// <summary>Glossiness of unlit materials: low, so the faint dielectric highlight stays negligible.</summary>
  private const float UnlitGlossiness = 0.0f;

  /// <summary>Emissive intensity of unlit materials.</summary>
  private const float UnlitIntensity = 1.0f;

  /// <summary>Emissive intensity of <see cref="EnMaterialKind.Emissive"/> materials (glowing bodies such as lamps).</summary>
  private const float EmissiveIntensity = 2.0f;

  /// <summary>Glossiness of glass materials.</summary>
  private const float GlassGlossiness = 0.9f;

  /// <summary>Opacity of translucent overlay materials (0 = invisible, 1 = opaque).</summary>
  private const float OverlayAlpha = 0.25f;

  /// <summary>Graphics device the materials are created for.</summary>
  private readonly GraphicsDevice _graphicsDevice;

  /// <summary>Content manager passed to material creation.</summary>
  private readonly ContentManager _content;

  /// <summary>Created materials by kind, color and opacity.</summary>
  private readonly Dictionary<(EnMaterialKind Kind, Color Color, float GlassOpacity), Material> _cache = [];

  /// <summary>Created textured materials by image, size, tint, wear and distance of its lines.</summary>
  private readonly Dictionary<(string File, float SizeMetres, Color Tint, WearSet? Wear, float LineSpacing), Material> _texturedCache = [];

  /// <summary>Created textured materials for models by image, size, tint and wear.</summary>
  private readonly Dictionary<(string File, float SizeMetres, Color Tint, WearSet? Wear), Material> _modelCache = [];

  /// <summary>Textures of the textured materials.</summary>
  private readonly PatternTextures _textures;

  /// <summary>Damages the textured materials.</summary>
  private readonly WearMaterials _wear;

  /// <summary>
  /// Creates the material cache.
  /// </summary>
  /// <param name="graphicsDevice">Graphics device.</param>
  /// <param name="content">Content manager.</param>
  /// <param name="warn">Called once for each pattern image that can't be used.</param>
  /// <param name="wear">Damages the textured materials; not owned.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public LevelMaterials(GraphicsDevice graphicsDevice, ContentManager content, Action<string> warn, WearMaterials wear)
  {
    _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));
    _content = content ?? throw new ArgumentNullException(nameof(content));
    _wear = wear ?? throw new ArgumentNullException(nameof(wear));
    _textures = new PatternTextures(graphicsDevice, content, warn);
  }

  /// <summary>
  /// Gets the material of a kind and color, creating it on first request.
  /// </summary>
  /// <param name="kind">Material kind.</param>
  /// <param name="color">Color (sRGB).</param>
  /// <param name="glassOpacity">Opacity of <see cref="EnMaterialKind.Glass"/>, 0 (invisible) to 1. Other kinds ignore it, so leave it out there.</param>
  /// <returns>Shared material; do not change its parameters.</returns>
  public Material Get(EnMaterialKind kind, Color color, float glassOpacity = MaterialOpacity.Default)
  {
    if (_cache.TryGetValue((kind, color, glassOpacity), out Material? material)) return material;

    material = Material.New(_graphicsDevice, CreateDescriptor(kind, color, glassOpacity), _content);
    _cache[(kind, color, glassOpacity)] = material;
    return material;
  }

  /// <summary>
  /// Gets a lit material like <see cref="EnMaterialKind.Standard"/> with a tinted pattern, creating it on first request.
  /// The pattern has relief, roughness, ambient occlusion and strength of reflection from images of its own, and metalness if
  /// there is one (<see cref="PatternMaps"/>). It follows the world position, so it runs on across surfaces of any size.
  /// They must be aligned with the world's axes and drawn as instances of <see cref="LevelMeshes.UnitRectangle"/>.
  /// </summary>
  /// <param name="file">File name of the pattern's color image (see <see cref="PatternMaps"/>).</param>
  /// <param name="sizeMetres">Edge length of one repeat, meters.</param>
  /// <param name="tint">Color (sRGB) the pattern is multiplied by.</param>
  /// <param name="wear">How it wears out; null when it can only be corrupted.</param>
  /// <param name="lineSpacing">
  /// For strips with lines along them, the distance of the lines, meters: the pattern is moved so that one lies in the middle of
  /// every strip. The image's right runs along the longer side. 0 for any other surface.
  /// </param>
  /// <returns>Shared material, do not change its parameters; the flat one of the tint when the color image can't be used.</returns>
  /// <exception cref="ObjectDisposedException">The cache was disposed.</exception>
  public Material GetTextured(string file, float sizeMetres, Color tint, WearSet? wear, float lineSpacing = 0.0f)
  {
    if (_textures.Get(file, EnPatternMap.Color) is not { } color) return Get(EnMaterialKind.Standard, tint);
    if (_texturedCache.TryGetValue((file, sizeMetres, tint, wear, lineSpacing), out Material? material)) return material;

    var descriptor = new MaterialDescriptor { Attributes = PatternAttributes(file, color, tint, new WorldTiling()) };
    material = Material.New(_graphicsDevice, descriptor, _content);
    // Parameters, not part of the shader: every other value would compile a shader of its own.
    foreach (MaterialPass pass in material.Passes)
    {
      pass.Parameters.Set(WorldTilingKeys.TextureSize, sizeMetres);
      pass.Parameters.Set(WorldTilingKeys.LineSpacing, lineSpacing);
    }
    _wear.Add(material, wear, isWorldTiled: true);
    _texturedCache[(file, sizeMetres, tint, wear, lineSpacing)] = material;
    return material;
  }

  /// <summary>
  /// Gets the material of <see cref="GetTextured"/> for a model that is covered like a wall, creating it on first request. The pattern follows the
  /// texture coordinates of the model, which are in meters, instead of the world position.
  /// </summary>
  /// <param name="file">File name of the pattern's color image (see <see cref="PatternMaps"/>).</param>
  /// <param name="sizeMetres">Edge length of one repeat, meters.</param>
  /// <param name="tint">Color (sRGB) the pattern is multiplied by.</param>
  /// <param name="wear">How it wears out; null when it can only be corrupted.</param>
  /// <returns>Shared material, do not change its parameters; the flat one of the tint when the color image can't be used.</returns>
  /// <exception cref="ObjectDisposedException">The cache was disposed.</exception>
  public Material GetTexturedForModel(string file, float sizeMetres, Color tint, WearSet? wear)
  {
    if (_textures.Get(file, EnPatternMap.Color) is not { } color) return Get(EnMaterialKind.Standard, tint);
    if (_modelCache.TryGetValue((file, sizeMetres, tint, wear), out Material? material)) return material;

    material = Material.New(_graphicsDevice, new MaterialDescriptor { Attributes = PatternAttributes(file, color, tint, new ModelTiling(1.0f / sizeMetres)) }, _content);
    _wear.Add(material, wear, isWorldTiled: false);
    _modelCache[(file, sizeMetres, tint, wear)] = material;
    return material;
  }

  /// <summary>
  /// Disposes the pattern textures. Nothing drawn may use the textured materials any more.
  /// </summary>
  public void Dispose() => _textures.Dispose();

  /// <summary>
  /// Creates the attributes of a lit surface with all images of a pattern.
  /// </summary>
  /// <param name="file">File name of the pattern's color image.</param>
  /// <param name="color">Texture of the color image.</param>
  /// <param name="tint">Color (sRGB) it is multiplied by.</param>
  /// <param name="tiling">How the images are laid on the surface.</param>
  /// <returns>Material attributes.</returns>
  private MaterialAttributes PatternAttributes(string file, Texture color, Color tint, ITiling tiling)
  {
    IComputeScalar metalness = _textures.Get(file, EnPatternMap.Metalness) is { } map ? tiling.Value(map) : new ComputeFloat(Metalness);
    return new MaterialAttributes
    {
      Diffuse = new MaterialDiffuseMapFeature(new ComputeBinaryColor(tiling.Color(color), new ComputeColor(tint), BinaryOperator.Multiply)),
      DiffuseModel = new MaterialDiffuseLambertModelFeature(),
      Surface = tiling.Normal(RequiredMap(file, EnPatternMap.Normal)),
      MicroSurface = new MaterialGlossinessMapFeature(tiling.Value(RequiredMap(file, EnPatternMap.Roughness))) { Invert = true },
      Specular = new SpecularMetalnessFeature { SpecularMap = tiling.Value(RequiredMap(file, EnPatternMap.Specular)), MetalnessMap = metalness },
      SpecularModel = new MaterialSpecularMicrofacetModelFeature(),
      Occlusion = new MaterialOcclusionMapFeature
      {
        AmbientOcclusionMap = tiling.Value(RequiredMap(file, EnPatternMap.Occlusion)),
        DirectLightingFactor = new ComputeFloat(DirectOcclusion),
        CavityMap = null,
      },
      Emissive = new WearFeature { IsWorldTiled = tiling is WorldTiling },
    };
  }

  /// <summary>
  /// Gets an image of a pattern that has a stand-in.
  /// </summary>
  /// <param name="file">File name of the pattern's color image.</param>
  /// <param name="map">Image.</param>
  /// <returns>The shared texture.</returns>
  /// <exception cref="InvalidOperationException">The image has no stand-in and can't be used.</exception>
  private Texture RequiredMap(string file, EnPatternMap map) =>
    _textures.Get(file, map) ?? throw new InvalidOperationException($"{map} of {file} has no stand-in.");

  /// <summary>How the images of a pattern are laid on a surface.</summary>
  private interface ITiling
  {
    /// <summary>Creates a color that is read from a texture.</summary>
    /// <param name="texture">Texture.</param>
    /// <returns>The source.</returns>
    IComputeColor Color(Texture texture);

    /// <summary>Creates a number that is read from a texture's red channel.</summary>
    /// <param name="texture">Texture.</param>
    /// <returns>The source.</returns>
    IComputeScalar Value(Texture texture);

    /// <summary>Creates the relief that is read from a normal map.</summary>
    /// <param name="texture">Texture.</param>
    /// <returns>The feature.</returns>
    MaterialNormalMapFeature Normal(Texture texture);
  }

  /// <summary>Images that follow the world position, on instanced rectangles.</summary>
  private sealed class WorldTiling : ITiling
  {
    /// <inheritdoc />
    public IComputeColor Color(Texture texture) => TiledColor("ComputeColorWorldTiled", texture);

    /// <inheritdoc />
    public IComputeScalar Value(Texture texture)
    {
      var source = new ComputeShaderClassScalar { MixinReference = "ComputeColorWorldTiled" };
      AddTexture(source.Generics, texture);
      return source;
    }

    /// <inheritdoc />
    /// <remarks>The shader returns the finished normal.</remarks>
    public MaterialNormalMapFeature Normal(Texture texture) => new(TiledColor("ComputeNormalWorldTiled", texture)) { ScaleAndBias = false, IsXYNormal = false };

    /// <summary>
    /// Creates a color or normal that a shader reads from a texture by world position.
    /// </summary>
    /// <param name="shader">Shader with a texture and a sampler as parameters.</param>
    /// <param name="texture">Texture.</param>
    /// <returns>The source.</returns>
    private static ComputeShaderClassColor TiledColor(string shader, Texture texture)
    {
      var source = new ComputeShaderClassColor { MixinReference = shader };
      AddTexture(source.Generics, texture);
      return source;
    }

    /// <summary>
    /// Fills in the parameters of a tiling shader, in the order of its declaration.
    /// </summary>
    /// <param name="parameters">Parameters.</param>
    /// <param name="texture">Texture.</param>
    private static void AddTexture(ComputeColorParameters parameters, Texture texture)
    {
      var parameter = new ComputeColorParameterTexture();
      parameter.Texture.Texture = texture;
      parameters.Add("TTexture", parameter);
      parameters.Add("TSampler", new ComputeColorParameterSampler());
    }
  }

  /// <summary>Images that follow the texture coordinates of a model, as in the materials made by the asset tool.</summary>
  /// <param name="repeatsPerMetre">How often an image repeats in one meter.</param>
  private sealed class ModelTiling(float repeatsPerMetre) : ITiling
  {
    /// <summary>Scale of the texture coordinates.</summary>
    private readonly Vector2 _scale = new(repeatsPerMetre);

    /// <inheritdoc />
    public IComputeColor Color(Texture texture) => new ComputeTextureColor(texture, TextureCoordinate.Texcoord0, _scale, Vector2.Zero);

    /// <inheritdoc />
    public IComputeScalar Value(Texture texture) => new ComputeTextureScalar(texture, TextureCoordinate.Texcoord0, _scale, Vector2.Zero);

    /// <inheritdoc />
    public MaterialNormalMapFeature Normal(Texture texture) => new(Color(texture));
  }

  /// <summary>
  /// Creates the attributes of a lit, non-metallic surface.
  /// </summary>
  /// <param name="color">Color of the surface.</param>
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
  /// <param name="color">Color (sRGB).</param>
  /// <param name="glassOpacity">Opacity of glass.</param>
  /// <returns>Material descriptor.</returns>
  /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
  private static MaterialDescriptor CreateDescriptor(EnMaterialKind kind, Color color, float glassOpacity)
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
          Alpha = new ComputeFloat(glassOpacity),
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
