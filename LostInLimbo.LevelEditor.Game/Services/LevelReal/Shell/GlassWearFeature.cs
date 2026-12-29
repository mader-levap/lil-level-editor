using Stride.Core;
using Stride.Rendering.Materials;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Lets a transparent material get dirty and scratched (shader <c>WearGlass</c>), by the same parameters as <see cref="WearFeature"/>.
/// Without wear it looks as without this.
/// </summary>
/// <remarks>
/// Dirt hides what is behind the glass, so the shader has to change the opacity. Of all features of a material, only the one for clear
/// coat runs after the opacity is set and before the lighting. So this takes that place, and leaves the one for glow to
/// <see cref="FrostFeature"/>. Materials in <c>Assets/</c> name this class by its alias, so the alias must not change. The asset tool
/// compiles this file too, because it has to read these materials; so it may use nothing else of this project.
/// </remarks>
[DataContract("GlassWearFeature")]
public sealed class GlassWearFeature : MaterialFeature, IMaterialClearCoatFeature
{
  /// <inheritdoc />
  public override void GenerateShader(MaterialGeneratorContext context)
  {
    foreach (string stream in new[] { "matDiffuse", "matNormal", "matGlossiness", "matSpecular", "matDiffuseSpecularAlphaBlend" })
      context.UseStream(MaterialShaderStage.Pixel, stream);
    context.AddShaderSource(MaterialShaderStage.Pixel, new ShaderClassSource("WearGlass"));
  }
}
