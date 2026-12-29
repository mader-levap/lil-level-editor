using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Rendering.Shadows;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Tests for <see cref="LampShadowShader"/>, with the shaders that Stride really asks for. They fail when a new version of Stride does it
/// differently.
/// </summary>
public sealed class LampShadowShaderTests
{
  /// <summary>
  /// Our shader takes the place of Stride's for the six sides of a point light's shadow, with the same number of lamps. All else stays.
  /// </summary>
  [Fact]
  public void UseIn_ShadersOfPointLight_ReplacesOnlyStridesReceiver()
  {
    // Arrange: The light and its shadow, as in LampLights.
    ShaderMixinSource mixin = PointLight();
    string[] before = Names(mixin);
    Assert.Contains("ShadowMapReceiverPointCubeMap", before);

    // Act
    LampShadowShader.UseIn(mixin);

    // Assert: The same shaders in the same order, but for one.
    Assert.Equal(before.Select(name => name == "ShadowMapReceiverPointCubeMap" ? "LampShadowReceiver" : name), Names(mixin));
    ShaderClassCode ours = mixin.Mixins.OfType<ShaderClassCode>().Single(shader => shader.ClassName == "LampShadowReceiver");
    Assert.Equal([LampLightRenderer.PointPlaces.ToString()], ours.GenericArguments.Select(argument => argument.ToString()));
  }

  /// <summary>
  /// A shader without Stride's is refused instead of being drawn with the flaw that ours removes.
  /// </summary>
  [Fact]
  public void UseIn_NoReceiver_Throws()
  {
    // Arrange
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource("LightPointGroup", LampLightRenderer.PointPlaces));

    // Act + Assert
    Assert.Throws<InvalidOperationException>(() => LampShadowShader.UseIn(mixin));
    Assert.Throws<ArgumentNullException>(() => LampShadowShader.UseIn(null!));
  }

  /// <summary>
  /// Makes what Stride wants for lamps that shine in all directions.
  /// </summary>
  /// <returns>The shaders.</returns>
  private static ShaderMixinSource PointLight()
  {
    var stride = new LightPointShadowMapRendererCubeMap();
    ILightShadowMapShaderGroupData shadows = stride.CreateShaderGroupData(stride.GetShadowType(LampShadows.OfPoint()));
    shadows.UpdateLightCount(0, LampLightRenderer.PointPlaces);
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource("LightPointGroup", LampLightRenderer.PointPlaces));
    shadows.ApplyShader(mixin);
    return mixin;
  }

  /// <summary>
  /// Lists the shaders of a mixin.
  /// </summary>
  /// <param name="mixin">The mixin.</param>
  /// <returns>Their names, in order.</returns>
  private static string[] Names(ShaderMixinSource mixin) => [.. mixin.Mixins.Select(shader => shader.ClassName)];
}
