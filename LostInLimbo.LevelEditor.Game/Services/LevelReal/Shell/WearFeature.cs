using Stride.Core;
using Stride.Rendering.Materials;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Lets a material be damaged by two numbers, wear and corruption (shader <c>WearSurface</c>). At 0, as long as nobody sets them, it
/// looks as without this.
/// </summary>
/// <remarks>
/// It has to change what the other features have set. Stride goes through the features of a material in a fixed order, and the
/// place for glow comes after color, relief, roughness and reflection. So it takes that place, and a material that glows needs <c>GlowingWearFeature</c> instead.
/// Materials in <c>Assets/</c> name this class by its alias, so the alias must not change. The asset tool compiles this file too,
/// because it has to read these materials; so it may use nothing else of this project.
/// </remarks>
[DataContract("WearFeature")]
public sealed class WearFeature : MaterialFeature, IMaterialEmissiveFeature
{
  /// <summary>Values of a pixel that damage changes.</summary>
  internal static readonly string[] Streams = ["matDiffuse", "matNormal", "matGlossiness", "matSpecular", "matSpecularIntensity", "matAmbientOcclusion"];

  /// <summary>
  /// Whether the material is for instanced rectangles whose images follow the world position, instead of for models. Only for materials
  /// made in code.
  /// </summary>
  [DataMemberIgnore]
  public bool IsWorldTiled { get; set; }

  /// <summary>
  /// Whether another feature is the same. Stride asks this about features that add light, which this one doesn't.
  /// </summary>
  /// <param name="other">Another feature.</param>
  /// <returns>True for one with the same setting.</returns>
  public bool Equals(IMaterialShadingModelFeature? other) => other is WearFeature feature && feature.IsWorldTiled == IsWorldTiled;

  /// <inheritdoc />
  public override bool Equals(object? obj) => Equals(obj as IMaterialShadingModelFeature);

  /// <inheritdoc />
  public override int GetHashCode() => nameof(WearFeature).GetHashCode(System.StringComparison.Ordinal);

  /// <inheritdoc />
  public override void GenerateShader(MaterialGeneratorContext context)
  {
    foreach (string stream in Streams)
      context.UseStream(MaterialShaderStage.Pixel, stream);
    context.AddShaderSource(MaterialShaderStage.Pixel, new ShaderClassSource(IsWorldTiled ? "WearWorldTiled" : "WearModel"));
  }
}
