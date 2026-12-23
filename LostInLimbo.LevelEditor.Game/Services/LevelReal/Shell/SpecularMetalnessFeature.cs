using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Material feature with both a strength of reflection and metalness (shader <c>SurfaceSpecularMetalness</c>). Stride's own
/// features offer only one of the two, since a material takes a single one of them. Either value can be a constant instead of a texture.
/// </summary>
public sealed class SpecularMetalnessFeature : MaterialFeature, IMaterialSpecularFeature
{
  /// <summary>Strength of reflection of non-metals, 0 to 1 for 0 to 8 %. By default 2 %, as with Stride's metalness feature.</summary>
  public IComputeScalar SpecularMap { get; set; } = new ComputeFloat(0.25f);

  /// <summary>Metalness, 0 to 1. By default none.</summary>
  public IComputeScalar MetalnessMap { get; set; } = new ComputeFloat(0.0f);

  /// <inheritdoc />
  public override void GenerateShader(MaterialGeneratorContext context)
  {
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource("SurfaceSpecularMetalness"));
    mixin.AddComposition("specularMap", SpecularMap.GenerateShaderSource(context, new MaterialComputeColorKeys(MaterialKeys.SpecularMap, MaterialKeys.SpecularValue)));
    mixin.AddComposition("metalnessMap", MetalnessMap.GenerateShaderSource(context, new MaterialComputeColorKeys(MaterialKeys.MetalnessMap, MaterialKeys.MetalnessValue)));
    context.UseStream(MaterialShaderStage.Pixel, "matSpecular");
    context.AddShaderSource(MaterialShaderStage.Pixel, mixin);
  }
}
