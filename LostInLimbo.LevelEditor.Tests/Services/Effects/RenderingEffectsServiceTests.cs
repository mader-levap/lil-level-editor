using LostInLimbo.LevelEditor.Services.Effects;
using Stride.Core.Diagnostics;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Tests.Services.Effects;

/// <summary>
/// Headless tests for <see cref="RenderingEffectsService"/>, with a compositor's renderers that never draw.
/// </summary>
public sealed class RenderingEffectsServiceTests
{
  /// <summary>Effects with screen-space ambient occlusion switched off.</summary>
  private static readonly RenderingEffects OcclusionOff = new() { ScreenSpaceAmbientOcclusion = false };

  /// <summary>
  /// A new service has every effect on, but doesn't touch the compositor yet, which may not be loaded.
  /// </summary>
  [Fact]
  public void NewService_AllOn_DoesNotAskForRenderer()
  {
    // Arrange + Act: A service that counts how often it asks for the renderer.
    int calls = 0;
    var service = new RenderingEffectsService(() => { calls++; return null; });

    // Assert: On, and nothing asked for.
    Assert.True(service.Effects.ScreenSpaceAmbientOcclusion, "Screen-space ambient occlusion must be on by default.");
    Assert.Equal(RenderingEffects.Default, service.Effects);
    Assert.Equal(0, calls);
  }

  /// <summary>
  /// The first value is applied even if it equals the default, since the compositor asset has the effect off.
  /// </summary>
  [Fact]
  public void Effects_SetToDefaultFirst_IsApplied()
  {
    // Arrange: Post effects with the effect off, as in the asset.
    PostProcessingEffects postEffects = CreatePostEffects();
    var service = new RenderingEffectsService(() => new ForwardRenderer { PostEffects = postEffects });

    // Act: Set the value the service already has.
    service.Effects = RenderingEffects.Default;

    // Assert: Switched on.
    Assert.True(postEffects.AmbientOcclusion.Enabled, "The first value must reach the post effects.");
  }

  /// <summary>
  /// Screen-space ambient occlusion gets half of Stride's default strength.
  /// </summary>
  [Fact]
  public void Effects_Set_HalvesOcclusionStrength()
  {
    // Arrange: Post effects with Stride's default strength.
    PostProcessingEffects postEffects = CreatePostEffects();
    float defaultStrength = new AmbientOcclusion().ParamIntensity;
    var service = new RenderingEffectsService(() => new ForwardRenderer { PostEffects = postEffects });

    // Act: Apply, change, apply again, so repeated changes can't halve it again.
    service.Effects = RenderingEffects.Default;
    service.Effects = OcclusionOff;
    service.Effects = RenderingEffects.Default;

    // Assert: Half of the default, although the effect was applied more than once.
    Assert.Equal(defaultStrength / 2, postEffects.AmbientOcclusion.ParamIntensity, precision: 4);
  }

  /// <summary>
  /// Every change reaches the post effects; setting an equal value again does nothing.
  /// </summary>
  [Fact]
  public void Effects_Changed_ReachPostEffectsOncePerChange()
  {
    // Arrange: A service that counts how often it applies.
    PostProcessingEffects postEffects = CreatePostEffects();
    int calls = 0;
    var service = new RenderingEffectsService(() => { calls++; return new ForwardRenderer { PostEffects = postEffects }; });
    service.Effects = RenderingEffects.Default;

    // Act + Assert: Off.
    service.Effects = OcclusionOff;
    Assert.False(postEffects.AmbientOcclusion.Enabled, "Off must reach the post effects.");
    Assert.Equal(OcclusionOff, service.Effects);

    // Act + Assert: An equal value isn't applied again.
    service.Effects = OcclusionOff with { };
    Assert.Equal(2, calls);

    // Act + Assert: On again.
    service.Effects = RenderingEffects.Default;
    Assert.True(postEffects.AmbientOcclusion.Enabled, "On must reach the post effects.");
    Assert.Equal(3, calls);
  }

  /// <summary>
  /// Null is rejected, for the effects and for the constructor's function.
  /// </summary>
  [Fact]
  public void Null_Throws()
  {
    // Arrange
    var service = new RenderingEffectsService(() => null);

    // Act + Assert: Both refuse null.
    Assert.Throws<ArgumentNullException>(() => service.Effects = null!);
    Assert.Throws<ArgumentNullException>(() => new RenderingEffectsService(null!));
  }

  /// <summary>
  /// Without post effects the value is kept and one warning is logged, however often it changes. Once there are post effects,
  /// setting the same value applies it.
  /// </summary>
  /// <param name="hasRenderers">Whether there are renderers, but none with post effects; false for no renderer at all.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Effects_WithoutPostEffects_KeepsValueWarnsOnceAndTriesAgain(bool hasRenderers)
  {
    // Arrange: No post effects at first; count this service's warnings.
    ISceneRenderer? renderer = null;
    if (hasRenderers)
    {
      var list = new SceneRendererCollection();
      list.Children.Add(new SceneCameraRenderer());
      list.Children.Add(new ForwardRenderer { PostEffects = null });
      renderer = list;
    }
    var service = new RenderingEffectsService(() => renderer);
    int warnings = 0;
    void OnLogged(ILogMessage message)
    {
      if (message.Module == nameof(RenderingEffectsService) && message.Type == LogMessageType.Warning) warnings++;
    }
    GlobalLogger.GlobalMessageLogged += OnLogged;

    try
    {
      // Act: Change twice.
      service.Effects = OcclusionOff;
      service.Effects = RenderingEffects.Default;
    }
    finally
    {
      GlobalLogger.GlobalMessageLogged -= OnLogged;
    }

    // Assert: Kept, one warning.
    Assert.Equal(RenderingEffects.Default, service.Effects);
    Assert.Equal(1, warnings);

    // Act: The same value again, now with post effects.
    PostProcessingEffects postEffects = CreatePostEffects();
    renderer = new ForwardRenderer { PostEffects = postEffects };
    service.Effects = RenderingEffects.Default;

    // Assert: Applied.
    Assert.True(postEffects.AmbientOcclusion.Enabled, "A value that couldn't be applied must be applied when set again.");
  }

  /// <summary>
  /// The post effects are found below a camera renderer and in nested collections (as Gum makes them), past renderers without any.
  /// </summary>
  [Fact]
  public void Effects_NestedRenderers_ReachPostEffects()
  {
    // Arrange: Collection > [no post effects, camera > collection > forward renderer].
    PostProcessingEffects postEffects = CreatePostEffects();
    var inner = new SceneRendererCollection();
    inner.Children.Add(new ForwardRenderer { PostEffects = postEffects });
    var outer = new SceneRendererCollection();
    outer.Children.Add(new ForwardRenderer { PostEffects = null });
    outer.Children.Add(new SceneCameraRenderer { Child = inner });

    var service = new RenderingEffectsService(() => outer);

    // Act
    service.Effects = RenderingEffects.Default;

    // Assert: Found and switched on.
    Assert.True(postEffects.AmbientOcclusion.Enabled, "The nested post effects must be found.");
  }

  /// <summary>
  /// Creates post effects with screen-space ambient occlusion off, as in the compositor asset.
  /// </summary>
  /// <returns>Post effects.</returns>
  private static PostProcessingEffects CreatePostEffects()
  {
    var postEffects = new PostProcessingEffects();
    postEffects.AmbientOcclusion.Enabled = false;
    return postEffects;
  }
}
