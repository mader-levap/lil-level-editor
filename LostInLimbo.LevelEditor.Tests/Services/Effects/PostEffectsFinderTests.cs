using LostInLimbo.LevelEditor.Services.Effects;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Tests.Services.Effects;

/// <summary>
/// Headless tests for <see cref="PostEffectsFinder"/>, with renderers that never draw.
/// </summary>
public sealed class PostEffectsFinderTests
{
  /// <summary>
  /// Post effects and the transparent stage are found below a camera renderer and in nested collections (as Gum makes them), past
  /// renderers without any.
  /// </summary>
  [Fact]
  public void Nested_AreFound()
  {
    // Arrange: Collection > [nothing, camera > collection > forward renderer].
    var postEffects = new PostProcessingEffects();
    var stage = new RenderStage("Transparent", "Main");
    var inner = new SceneRendererCollection();
    inner.Children.Add(new ForwardRenderer { PostEffects = postEffects, TransparentRenderStage = stage });
    var outer = new SceneRendererCollection();
    outer.Children.Add(new ForwardRenderer { PostEffects = null });
    outer.Children.Add(new SceneCameraRenderer { Child = inner });

    // Act + Assert
    Assert.Same(postEffects, PostEffectsFinder.Find(outer));
    Assert.Same(stage, PostEffectsFinder.FindTransparentStage(outer));
  }

  /// <summary>
  /// Without a renderer, or with renderers that have neither, nothing is found.
  /// </summary>
  [Fact]
  public void Missing_GiveNull()
  {
    // Arrange
    var list = new SceneRendererCollection();
    list.Children.Add(new SceneCameraRenderer());
    list.Children.Add(new ForwardRenderer { PostEffects = null });

    // Act + Assert
    foreach (ISceneRenderer? renderer in new ISceneRenderer?[] { null, list })
    {
      Assert.Null(PostEffectsFinder.Find(renderer));
      Assert.Null(PostEffectsFinder.FindTransparentStage(renderer));
    }
  }
}
