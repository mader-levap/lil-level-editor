using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting;

/// <summary>
/// Tests for <see cref="ShadowShaders"/>, with the shaders that Stride really asks for. They fail when a new version of Stride does it
/// differently.
/// </summary>
public sealed class ShadowShadersTests
{
  /// <summary>
  /// Our shader takes the place of Stride's for the shadow of a light, with the same arguments. All else stays.
  /// </summary>
  /// <param name="light">Kind of light.</param>
  /// <param name="strides">Stride's shader.</param>
  /// <param name="expected">Ours.</param>
  [Theory]
  [InlineData("point", "ShadowMapReceiverPointCubeMap", "LampShadowReceiver")]
  [InlineData("spot", "ShadowMapReceiverSpot", "LampSpotShadowReceiver")]
  [InlineData("sun", "ShadowMapReceiverDirectional", "SunShadowReceiver")]
  public void UseIn_ShadersOfLight_ReplacesOnlyStridesReceiver(string light, string strides, string expected)
  {
    // Arrange: The light and its shadow, as in LampLights and SunLightRenderer.
    ShaderMixinSource mixin = light switch { "point" => PointLight(), "spot" => SpotLight(), _ => Sun() };
    string[] before = Names(mixin);
    string[] arguments = Arguments(mixin, strides);
    Assert.NotEmpty(arguments);

    // Act
    ShadowShaders.UseIn(mixin);

    // Assert: The same shaders in the same order, but for one.
    Assert.Equal(before.Select(name => name == strides ? expected : name), Names(mixin));
    Assert.Equal(arguments, Arguments(mixin, expected));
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
    Assert.Throws<InvalidOperationException>(() => ShadowShaders.UseIn(mixin));
    Assert.Throws<ArgumentNullException>(() => ShadowShaders.UseIn(null!));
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
  /// Makes what Stride wants for lamps that shine in a cone.
  /// </summary>
  /// <returns>The shaders.</returns>
  private static ShaderMixinSource SpotLight()
  {
    var stride = new LightSpotShadowMapRenderer();
    ILightShadowMapShaderGroupData shadows = stride.CreateShaderGroupData(stride.GetShadowType(LampShadows.OfSpot()));
    shadows.UpdateLightCount(0, LampLightRenderer.SpotPlaces);
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource("LightSpotGroup", LampLightRenderer.SpotPlaces));
    shadows.ApplyShader(mixin);
    return mixin;
  }

  /// <summary>
  /// Makes what Stride wants for the sun.
  /// </summary>
  /// <returns>The shaders.</returns>
  private static ShaderMixinSource Sun()
  {
    var stride = new LightDirectionalShadowMapRenderer();
    ILightShadowMapShaderGroupData shadows = stride.CreateShaderGroupData(stride.GetShadowType(new LightDirectionalShadowMap { Enabled = true }));
    shadows.UpdateLightCount(0, 1);
    var mixin = new ShaderMixinSource();
    mixin.Mixins.Add(new ShaderClassSource("LightDirectionalGroup", 1));
    shadows.ApplyShader(mixin);
    return mixin;
  }

  /// <summary>
  /// Tells what a shader of a mixin is made with.
  /// </summary>
  /// <param name="mixin">The mixin.</param>
  /// <param name="name">Name of the shader, which is there once.</param>
  /// <returns>Its arguments, in order.</returns>
  private static string[] Arguments(ShaderMixinSource mixin, string name) =>
    [.. mixin.Mixins.OfType<ShaderClassCode>().Single(shader => shader.ClassName == name).GenericArguments.Select(argument => argument.ToString()!)];

  /// <summary>
  /// Lists the shaders of a mixin.
  /// </summary>
  /// <param name="mixin">The mixin.</param>
  /// <returns>Their names, in order.</returns>
  private static string[] Names(ShaderMixinSource mixin) => [.. mixin.Mixins.Select(shader => shader.ClassName)];
}
