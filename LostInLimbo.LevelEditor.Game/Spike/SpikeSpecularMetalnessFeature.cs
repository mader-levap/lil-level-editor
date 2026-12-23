using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY spike code: a specular and a metalness map in one material. Stride has one slot for the two and offers only one or the other.
/// </summary>
/// <param name="specular">Reflection of non-metals, 0 to 1 for 0 to 8 %.</param>
/// <param name="metalness">Metalness, 0 to 1; a constant needs no texture.</param>
internal sealed class SpikeSpecularMetalnessFeature(IComputeScalar specular, IComputeScalar metalness) : MaterialFeature, IMaterialSpecularFeature
{
  /// <inheritdoc />
  public override void GenerateShader(MaterialGeneratorContext context)
  {
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource("SpikeSurfaceSpecularMetalness"));
    mixin.AddComposition("specularMap", specular.GenerateShaderSource(context, new MaterialComputeColorKeys(MaterialKeys.SpecularMap, MaterialKeys.SpecularValue)));
    mixin.AddComposition("metalnessMap", metalness.GenerateShaderSource(context, new MaterialComputeColorKeys(MaterialKeys.MetalnessMap, MaterialKeys.MetalnessValue)));
    context.UseStream(MaterialShaderStage.Pixel, "matSpecular");
    context.AddShaderSource(MaterialShaderStage.Pixel, mixin);
  }
}
