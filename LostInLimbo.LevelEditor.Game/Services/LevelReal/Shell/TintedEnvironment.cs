using Stride.Core;
using Stride.Rendering.Materials;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Choice for <c>Environment</c> in the specular model of a material: the surroundings are reflected in the color of the metal
/// at flat angles too, instead of in white (shader <c>TintedEnvironment</c>). For round metal parts, which otherwise get a pale outline from the sky.
/// </summary>
/// <remarks>
/// Materials in <c>Assets/</c> name this class by its alias, so the alias must not change. The asset tool compiles this file too,
/// because it has to read these materials; so it may use nothing else of this project.
/// </remarks>
[DataContract("TintedEnvironment")]
public sealed class TintedEnvironment : IMaterialSpecularMicrofacetEnvironmentFunction
{
  /// <inheritdoc />
  public ShaderSource Generate(MaterialGeneratorContext context) => new ShaderClassSource("TintedEnvironment");
}
