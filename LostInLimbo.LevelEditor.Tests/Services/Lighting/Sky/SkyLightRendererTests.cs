using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Sky;

/// <summary>
/// Headless tests for <see cref="SkyLightRenderer"/>, with a compositor that never draws.
/// </summary>
public sealed class SkyLightRendererTests
{
  /// <summary>
  /// The renderer comes right before Stride's for the sky, which reads what it dims, and after the ambient light, which it must not dim.
  /// </summary>
  [Fact]
  public void AddTo_OrderOfOurCompositor_IsRightBeforeTheSky()
  {
    // Arrange: As in GraphicsCompositor.sdgfxcomp.
    var ambient = new LightAmbientRenderer();
    var sun = new LightDirectionalGroupRenderer();
    var sky = new LightSkyboxRenderer();
    var points = new LightPointGroupRenderer();
    (GraphicsCompositor compositor, ForwardLightingRenderFeature lighting) = Compositor(ambient, sun, sky, points);

    // Act
    SkyLightRenderer? added = SkyLightRenderer.AddTo(compositor);

    // Assert: In its place, taking no lights away from the others.
    Assert.NotNull(added);
    Assert.Equal([ambient, sun, added, sky, points], lighting.LightRenderers);
    Assert.Empty(added.LightTypes);
    Assert.True(added.IsEnvironmentLight, "Environment lights come in their own list of the shader, in the order of the renderers.");
    Assert.True(added.IsOn, "On by default.");
    Assert.Null(added.Light);
  }

  /// <summary>
  /// A compositor that draws no light of the sky stays as it is.
  /// </summary>
  [Fact]
  public void AddTo_NoSky_ChangesNothing()
  {
    // Arrange
    (GraphicsCompositor compositor, ForwardLightingRenderFeature lighting) = Compositor(new LightAmbientRenderer());

    // Act + Assert
    Assert.Null(SkyLightRenderer.AddTo(compositor));
    Assert.Single(lighting.LightRenderers);
  }

  /// <summary>
  /// A compositor without lighting is no error.
  /// </summary>
  [Fact]
  public void AddTo_NoLighting_ReturnsNull() => Assert.Null(SkyLightRenderer.AddTo(new GraphicsCompositor()));

  /// <summary>
  /// Makes a renderer that never draws.
  /// </summary>
  /// <returns>The renderer.</returns>
  internal static SkyLightRenderer Renderer() => SkyLightRenderer.AddTo(Compositor(new LightSkyboxRenderer()).Compositor)!;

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
