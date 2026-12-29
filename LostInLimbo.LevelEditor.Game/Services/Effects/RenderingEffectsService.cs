using System;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Switches the effects with which the 3D view is drawn.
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
/// Default <see cref="IRenderingEffectsService"/>: switches <see cref="OcclusionFeature"/>, <see cref="LampShadowMaps"/> and
/// <see cref="SkyLightRenderer"/>.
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

  /// <summary>Returns what shares out the room for the shadows of lamps; null while there is none.</summary>
  private readonly Func<LampShadowMaps?> _getLampShadows;

  /// <summary>Returns what dims the sky's light indoors; null while there is none.</summary>
  private readonly Func<SkyLightRenderer?> _getSkyLight;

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
  /// <param name="getLampShadows">Returns what shares out the room for the shadows of lamps, null while there is none. Called when effects are set.</param>
  /// <param name="getSkyLight">Returns what dims the sky's light indoors, null while there is none. Called when effects are set.</param>
  /// <exception cref="ArgumentNullException">A function is null.</exception>
  public RenderingEffectsService(Func<AmbientOcclusion?> getOcclusion, Func<LampShadowMaps?> getLampShadows, Func<SkyLightRenderer?> getSkyLight)
  {
    _getOcclusion = getOcclusion ?? throw new ArgumentNullException(nameof(getOcclusion));
    _getLampShadows = getLampShadows ?? throw new ArgumentNullException(nameof(getLampShadows));
    _getSkyLight = getSkyLight ?? throw new ArgumentNullException(nameof(getSkyLight));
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
  /// Passes the effects on. Those that are there are set, whatever else is missing; the next change tries again.
  /// Only the first attempt without one is reported.
  /// </summary>
  private void Apply()
  {
    AmbientOcclusion? occlusion = _getOcclusion();
    if (occlusion != null)
    {
      occlusion.ParamIntensity = OcclusionIntensity;
      occlusion.Enabled = _effects.ScreenSpaceAmbientOcclusion;
    }

    LampShadowMaps? lampShadows = _getLampShadows();
    if (lampShadows != null) lampShadows.IsOn = _effects.NearLampShadowsFirst;

    SkyLightRenderer? skyLight = _getSkyLight();
    if (skyLight != null) skyLight.IsOn = _effects.SkyLightThroughWindows;

    _isApplied = occlusion != null && lampShadows != null && skyLight != null;
    if (_isApplied || _isMissingReported) return;
    Log.Warning("The graphics compositor draws no transparent things, no shadows of lamps or no light of the sky, so not all rendering effects can be switched.");
    _isMissingReported = true;
  }
}
