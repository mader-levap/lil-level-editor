using System.Collections.Generic;
using System.Linq;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Finds the parts of the graphics compositor that draw the 3D view.
/// </summary>
public static class PostEffectsFinder
{
  /// <summary>
  /// Finds the post effects below a renderer. Gum puts the compositor's renderer into a collection of its own, so their place
  /// isn't fixed.
  /// </summary>
  /// <param name="renderer">Renderer to search, with everything below it; null gives null.</param>
  /// <returns>Post effects of the first forward renderer that has any; null if there are none.</returns>
  public static PostProcessingEffects? Find(ISceneRenderer? renderer) =>
    ForwardRenderers(renderer).Select(forward => forward.PostEffects as PostProcessingEffects).FirstOrDefault(found => found != null);

  /// <summary>
  /// Finds the stage in which transparent things are drawn.
  /// </summary>
  /// <param name="renderer">Renderer to search, with everything below it; null gives null.</param>
  /// <returns>Stage of the first forward renderer that has one; null if there is none.</returns>
  public static RenderStage? FindTransparentStage(ISceneRenderer? renderer) =>
    ForwardRenderers(renderer).Select(forward => forward.TransparentRenderStage).FirstOrDefault(found => found != null);

  /// <summary>
  /// Finds all renderers that draw the 3D view.
  /// </summary>
  /// <param name="renderer">Renderer to search, with everything below it.</param>
  /// <returns>Renderers, in the order in which they draw.</returns>
  private static IEnumerable<ForwardRenderer> ForwardRenderers(ISceneRenderer? renderer) => renderer switch
  {
    ForwardRenderer forward => [forward],
    SceneCameraRenderer camera => ForwardRenderers(camera.Child),
    SceneRendererCollection list => list.Children.SelectMany(ForwardRenderers),
    _ => [],
  };
}
