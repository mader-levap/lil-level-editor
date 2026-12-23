using System.Linq;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Finds the post effects of the 3D view in the graphics compositor.
/// </summary>
internal static class PostEffectsFinder
{
  /// <summary>
  /// Finds the post effects below a renderer. Gum puts the compositor's renderer into a collection of its own, so their place
  /// isn't fixed.
  /// </summary>
  /// <param name="renderer">Renderer to search, with everything below it; null gives null.</param>
  /// <returns>Post effects of the first forward renderer that has any; null if there are none.</returns>
  public static PostProcessingEffects? Find(ISceneRenderer? renderer) => renderer switch
  {
    ForwardRenderer forward => forward.PostEffects as PostProcessingEffects,
    SceneCameraRenderer camera => Find(camera.Child),
    SceneRendererCollection list => list.Children.Select(Find).FirstOrDefault(found => found != null),
    _ => null,
  };
}
