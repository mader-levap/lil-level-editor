using LostInLimbo.LevelEditor.Services.Lighting.Sun;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Sun;

/// <summary>
/// Headless tests for <see cref="SunLightRenderer"/>, with renderers that never draw.
/// </summary>
public sealed class SunLightRendererTests
{
  /// <summary>
  /// Our renderer takes the place of Stride's, and the others stay in their order.
  /// </summary>
  [Fact]
  public void AddTo_StridesRenderer_IsReplacedInPlace()
  {
    // Arrange: The sun between two others, as in our compositor.
    var ambient = new LightAmbientRenderer();
    var sky = new LightSkyboxRenderer();
    var lighting = new ForwardLightingRenderFeature { LightRenderers = { ambient, new LightDirectionalGroupRenderer(), sky } };

    // Act
    bool isAdded = SunLightRenderer.AddTo(Compositor(lighting));

    // Assert
    Assert.True(isAdded);
    Assert.Equal([typeof(LightAmbientRenderer), typeof(SunLightRenderer), typeof(LightSkyboxRenderer)], lighting.LightRenderers.Select(renderer => renderer.GetType()));
    Assert.Equal([typeof(LightDirectional)], lighting.LightRenderers[1].LightTypes);
  }

  /// <summary>
  /// Without a sun nothing is changed, and null is refused.
  /// </summary>
  [Fact]
  public void AddTo_NoSun_ReturnsFalse()
  {
    // Arrange
    var lighting = new ForwardLightingRenderFeature { LightRenderers = { new LightAmbientRenderer() } };

    // Act + Assert
    Assert.False(SunLightRenderer.AddTo(Compositor(lighting)));
    Assert.IsType<LightAmbientRenderer>(Assert.Single(lighting.LightRenderers));
    Assert.False(SunLightRenderer.AddTo(new GraphicsCompositor()));
    Assert.Throws<ArgumentNullException>(() => SunLightRenderer.AddTo(null!));
  }

  /// <summary>
  /// Makes a compositor that draws models with some lights.
  /// </summary>
  /// <param name="lighting">Draws the lights.</param>
  /// <returns>The compositor.</returns>
  private static GraphicsCompositor Compositor(ForwardLightingRenderFeature lighting) =>
    new() { RenderFeatures = { new MeshRenderFeature { RenderFeatures = { lighting } } } };
}
