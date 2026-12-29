using Stride.Core;
using Stride.Core.Annotations;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Makes a transparent material frosted: what is behind it is blurred, the more the farther away it is (shader <c>FrostedGlass</c>).
/// </summary>
/// <remarks>
/// The blurred image comes from <c>BackdropBlurFeature</c>. Like <see cref="WearFeature"/> it takes the place for glow, but it runs after
/// the lighting. Materials in <c>Assets/</c> name this class by its alias, so the alias must not change. The asset tool compiles this
/// file too, because it has to read these materials; so it may use nothing else of this project.
/// </remarks>
[DataContract("FrostFeature")]
public sealed class FrostFeature : MaterialFeature, IMaterialEmissiveFeature
{
  /// <summary>How much it blurs, 0 to 1.</summary>
  /// <userdoc>How much what is behind the glass is blurred, 0 to 1.</userdoc>
  [NotNull]
  [DataMember(10)]
  [DataMemberRange(0.0, 1.0, 0.01, 0.1, 2)]
  public IComputeScalar Frost { get; set; } = new ComputeFloat(0.5f);

  /// <summary>
  /// Whether a finished material has this feature. Nothing else gives a transparent material a strength of glow, but no color of it.
  /// </summary>
  /// <param name="pass">Pass of the material.</param>
  /// <returns>True when it has.</returns>
  public static bool IsIn(MaterialPass pass) =>
    pass.HasTransparency && pass.Parameters.ContainsKey(MaterialKeys.EmissiveIntensity) && !pass.Parameters.ContainsKey(MaterialKeys.EmissiveValue);

  /// <summary>
  /// Whether another feature is the same kind. Stride asks this about features that add light.
  /// </summary>
  /// <param name="other">Another feature.</param>
  /// <returns>True for one of this class, as with Stride's own feature for glow.</returns>
  public bool Equals(IMaterialShadingModelFeature? other) => other is FrostFeature;

  /// <inheritdoc />
  public override bool Equals(object? obj) => Equals(obj as IMaterialShadingModelFeature);

  /// <inheritdoc />
  public override int GetHashCode() => nameof(FrostFeature).GetHashCode(System.StringComparison.Ordinal);

  /// <inheritdoc />
  public override void GenerateShader(MaterialGeneratorContext context)
  {
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource("FrostedGlass"));
    mixin.AddComposition("frostMap", Frost.GenerateShaderSource(context, new MaterialComputeColorKeys(MaterialKeys.EmissiveIntensityMap, MaterialKeys.EmissiveIntensity)));
    context.AddShading(this).ShaderSources.Add(mixin);
  }
}
