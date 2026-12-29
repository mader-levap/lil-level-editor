using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Lights;
using Stride.Rendering.Shadows;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Headless tests for <see cref="LampLightRenderer"/>, with a compositor that never draws.
/// </summary>
public sealed class LampLightRendererTests
{
  /// <summary>
  /// The renderers for lamps come after the sun's, which loses its light otherwise, and before all of Stride's for the same kinds
  /// of light, which would take the lamps first. The room for shadow maps is shared out by ours; Stride's drawing, which may hold the old
  /// renderer already, tells both its views.
  /// </summary>
  [Fact]
  public void AddTo_OrderOfOurCompositor_LampsAreBetweenSunAndStridesOwn()
  {
    // Arrange: As in GraphicsCompositor.sdgfxcomp.
    var sun = new LightDirectionalGroupRenderer();
    var clustered = new LightClusteredPointSpotGroupRenderer();
    var points = new LightPointGroupRenderer();
    var spots = new LightSpotGroupRenderer();
    (GraphicsCompositor compositor, ForwardLightingRenderFeature lighting) = Compositor(sun, clustered, points, spots);
    var shadowMaps = new ShadowMapRenderer { Renderers = { new LightSpotShadowMapRenderer(), new LightPointShadowMapRendererCubeMap() } };
    lighting.ShadowMapRenderer = shadowMaps;

    // Act
    LampShadowMaps? added = LampLightRenderer.AddTo(compositor);

    // Assert
    Assert.NotNull(added);
    Assert.Same(added, lighting.ShadowMapRenderer);
    Assert.Same(shadowMaps.RenderViewsWithShadows, added.RenderViewsWithShadows);
    Assert.Equal(6, lighting.LightRenderers.Count);
    Assert.Same(sun, lighting.LightRenderers[0]);
    Assert.Equal([typeof(LightPoint)], Assert.IsType<LampLightRenderer>(lighting.LightRenderers[1]).LightTypes);
    Assert.Equal([typeof(LightSpot)], Assert.IsType<LampLightRenderer>(lighting.LightRenderers[2]).LightTypes);
    Assert.Equal([clustered, points, spots], lighting.LightRenderers.Skip(3));
  }

  /// <summary>
  /// A compositor that can't draw the shadows of all lamps stays as it is.
  /// </summary>
  /// <param name="hasShadowMaps">Whether it draws shadow maps at all; those of spot lights only.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void AddTo_MissingShadowMaps_ChangesNothing(bool hasShadowMaps)
  {
    // Arrange
    (GraphicsCompositor compositor, ForwardLightingRenderFeature lighting) = Compositor(new LightPointGroupRenderer());
    if (hasShadowMaps) lighting.ShadowMapRenderer = new ShadowMapRenderer { Renderers = { new LightSpotShadowMapRenderer() } };

    // Act
    IShadowMapRenderer? before = lighting.ShadowMapRenderer;
    LampShadowMaps? added = LampLightRenderer.AddTo(compositor);

    // Assert
    Assert.Null(added);
    Assert.Same(before, lighting.ShadowMapRenderer);
    Assert.Single(lighting.LightRenderers);
  }

  /// <summary>
  /// A compositor without lighting is no error.
  /// </summary>
  [Fact]
  public void AddTo_NoLighting_ReturnsNull() => Assert.Null(LampLightRenderer.AddTo(new GraphicsCompositor()));

  /// <summary>
  /// Makes a compositor that lights meshes.
  /// </summary>
  /// <param name="renderers">Its renderers of lights, in order.</param>
  /// <returns>The compositor and its lighting.</returns>
  private static (GraphicsCompositor Compositor, ForwardLightingRenderFeature Lighting) Compositor(params LightGroupRendererBase[] renderers)
  {
    var lighting = new ForwardLightingRenderFeature();
    foreach (LightGroupRendererBase renderer in renderers) lighting.LightRenderers.Add(renderer);
    var compositor = new GraphicsCompositor();
    compositor.RenderFeatures.Add(new MeshRenderFeature { RenderFeatures = { lighting } });
    return (compositor, lighting);
  }
}
