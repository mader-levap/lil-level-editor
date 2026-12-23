using System;
using System.Linq;
using Stride.Rendering.Compositing;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Switches the effects applied to the finished image of the 3D view.
/// </summary>
public interface IRenderingEffectsService
{
  /// <summary>
  /// Effects in use. Setting it changes the next frame.
  /// </summary>
  /// <exception cref="ArgumentNullException">Set to null.</exception>
  RenderingEffects Effects { get; set; }
}

/// <summary>
/// Default <see cref="IRenderingEffectsService"/>: sets the post effects of the graphics compositor.
/// </summary>
/// <remarks>
/// The compositor asset stays as it is, so nothing is applied before <see cref="Effects"/> is set for the first time. Values not set
/// here are those of the asset, which are Stride's defaults. Game thread only.
/// </remarks>
public sealed class RenderingEffectsService : GameServiceBase, IRenderingEffectsService
{
  /// <summary>
  /// Strength of screen-space ambient occlusion, half of Stride's default. On wide images Stride darkens corners between walls more
  /// than those at floors and ceilings (see <c>Docs/Stride/Issues/STRIDE-ISSUE-SSAO-ASPECT.md</c>); this makes it less noticeable.
  /// </summary>
  private const float OcclusionIntensity = 0.1f;

  /// <summary>Returns the compositor's root renderer; null while there is none.</summary>
  private readonly Func<ISceneRenderer?> _getRenderer;

  /// <summary>Backing field of <see cref="Effects"/>.</summary>
  private RenderingEffects _effects = RenderingEffects.Default;

  /// <summary>Whether <see cref="_effects"/> was applied to the compositor.</summary>
  private bool _isApplied;

  /// <summary>Whether missing post effects were reported.</summary>
  private bool _isMissingReported;

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="getRenderer">Returns the compositor's root renderer, null while there is none. Called when effects are set.</param>
  /// <exception cref="ArgumentNullException"><paramref name="getRenderer"/> is null.</exception>
  public RenderingEffectsService(Func<ISceneRenderer?> getRenderer)
  {
    _getRenderer = getRenderer ?? throw new ArgumentNullException(nameof(getRenderer));
  }

  /// <inheritdoc />
  public RenderingEffects Effects
  {
    get => _effects;
    set
    {
      ArgumentNullException.ThrowIfNull(value);
      if (_isApplied && _effects == value) return;
      _effects = value;
      Apply();
    }
  }

  /// <summary>
  /// Finds the post effects below a renderer. Gum puts the compositor's renderer into a collection of its own, so their place
  /// isn't fixed.
  /// </summary>
  /// <param name="renderer">Renderer to search, with everything below it; null gives null.</param>
  /// <returns>Post effects of the first forward renderer that has any; null if there are none.</returns>
  private static PostProcessingEffects? FindPostEffects(ISceneRenderer? renderer) => renderer switch
  {
    ForwardRenderer forward => forward.PostEffects as PostProcessingEffects,
    SceneCameraRenderer camera => FindPostEffects(camera.Child),
    SceneRendererCollection list => list.Children.Select(FindPostEffects).FirstOrDefault(found => found != null),
    _ => null,
  };

  /// <summary>
  /// Passes the effects on to the compositor. Without post effects only the first attempt is reported; the next change tries again.
  /// </summary>
  private void Apply()
  {
    if (FindPostEffects(_getRenderer()) is not { } postEffects)
    {
      if (!_isMissingReported) Log.Warning("The graphics compositor has no post effects, so rendering effects can't be switched.");
      _isMissingReported = true;
      return;
    }
    postEffects.AmbientOcclusion.ParamIntensity = OcclusionIntensity;
    postEffects.AmbientOcclusion.Enabled = _effects.ScreenSpaceAmbientOcclusion;
    _isApplied = true;
  }
}
