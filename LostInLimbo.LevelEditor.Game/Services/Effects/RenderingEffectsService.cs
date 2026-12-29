using System;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Switches the effects applied to the image of the 3D view.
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
/// Default <see cref="IRenderingEffectsService"/>: sets the effect of <see cref="OcclusionFeature"/>.
/// </summary>
/// <remarks>
/// Nothing is applied before <see cref="Effects"/> is set for the first time. Values not set here are Stride's defaults. The ambient
/// occlusion among the compositor's post effects stays off: it would come after glass is drawn. Game thread only.
/// </remarks>
public sealed class RenderingEffectsService : GameServiceBase, IRenderingEffectsService
{
  /// <summary>
  /// Strength of screen-space ambient occlusion, half of Stride's default. On wide images Stride darkens corners between walls more
  /// than those at floors and ceilings (see <c>Docs/Stride/Issues/STRIDE-ISSUE-SSAO-ASPECT.md</c>); this makes it less noticeable.
  /// </summary>
  private const float OcclusionIntensity = 0.1f;

  /// <summary>Returns the ambient occlusion of the 3D view; null while there is none.</summary>
  private readonly Func<AmbientOcclusion?> _getOcclusion;

  /// <summary>Backing field of <see cref="Effects"/>.</summary>
  private RenderingEffects _effects = RenderingEffects.Default;

  /// <summary>Whether <see cref="_effects"/> was applied.</summary>
  private bool _isApplied;

  /// <summary>Whether a missing effect was reported.</summary>
  private bool _isMissingReported;

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="getOcclusion">Returns the ambient occlusion of the 3D view, null while there is none. Called when effects are set.</param>
  /// <exception cref="ArgumentNullException"><paramref name="getOcclusion"/> is null.</exception>
  public RenderingEffectsService(Func<AmbientOcclusion?> getOcclusion)
  {
    _getOcclusion = getOcclusion ?? throw new ArgumentNullException(nameof(getOcclusion));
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
  /// Passes the effects on. Without an effect to set, only the first attempt is reported; the next change tries again.
  /// </summary>
  private void Apply()
  {
    if (_getOcclusion() is not { } occlusion)
    {
      if (!_isMissingReported) Log.Warning("The graphics compositor draws no transparent things, so rendering effects can't be switched.");
      _isMissingReported = true;
      return;
    }
    occlusion.ParamIntensity = OcclusionIntensity;
    occlusion.Enabled = _effects.ScreenSpaceAmbientOcclusion;
    _isApplied = true;
  }
}
