using Stride.Core;
using Stride.Rendering.Materials;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Lets a material glow and be damaged as with <see cref="WearFeature"/> (shader <c>WearGlow</c>). Damage also takes light away. At 0
/// it glows as with Stride's own feature.
/// </summary>
/// <remarks>
/// Both need the place for glow in a material, so one class does both. Only for models: the shader reads their vertex colors.
/// Materials in <c>Assets/</c> name this class by its alias, so the alias must not change. The asset tool compiles this file too,
/// because it has to read these materials; so it may use nothing else of this project but <see cref="WearFeature"/>.
/// </remarks>
[DataContract("GlowingWearFeature")]
public sealed class GlowingWearFeature : MaterialEmissiveMapFeature
{
  /// <inheritdoc />
  public override void GenerateShader(MaterialGeneratorContext context)
  {
    base.GenerateShader(context);
    foreach (string stream in WearFeature.Streams) context.UseStream(MaterialShaderStage.Pixel, stream);
    context.AddShaderSource(MaterialShaderStage.Pixel, new ShaderClassSource("WearGlow"));
  }
}
