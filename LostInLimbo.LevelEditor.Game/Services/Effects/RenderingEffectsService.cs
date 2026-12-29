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
/// Default <see cref="IRenderingEffectsService"/>: switches <see cref="OcclusionFeature"/>, the compositor's <see cref="LensFlare"/>,
/// <see cref="LampShadowMaps"/>, <see cref="LampProfiles"/> and <see cref="SkyLightRenderer"/>.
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

  /// <summary>Returns the lens flare of the 3D view; null while there is none.</summary>
  private readonly Func<LensFlare?> _getLensFlare;

  /// <summary>Returns what can be set for the lamps; null while there is nothing.</summary>
  private readonly Func<LampLighting?> _getLamps;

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
  /// <param name="getLensFlare">Returns the lens flare of the 3D view, null while there is none. Called when effects are set.</param>
  /// <param name="getLamps">Returns what can be set for the lamps, null while there is nothing. Called when effects are set.</param>
  /// <param name="getSkyLight">Returns what dims the sky's light indoors, null while there is none. Called when effects are set.</param>
  /// <exception cref="ArgumentNullException">A function is null.</exception>
  public RenderingEffectsService(
    Func<AmbientOcclusion?> getOcclusion, Func<LensFlare?> getLensFlare, Func<LampLighting?> getLamps, Func<SkyLightRenderer?> getSkyLight)
  {
    _getOcclusion = getOcclusion ?? throw new ArgumentNullException(nameof(getOcclusion));
    _getLensFlare = getLensFlare ?? throw new ArgumentNullException(nameof(getLensFlare));
    _getLamps = getLamps ?? throw new ArgumentNullException(nameof(getLamps));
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

    LensFlare? lensFlare = _getLensFlare();
    if (lensFlare != null) lensFlare.Enabled = _effects.LensFlare;

    LampLighting? lamps = _getLamps();
    if (lamps != null)
    {
      lamps.ShadowMaps.IsOn = _effects.NearLampShadowsFirst;
      lamps.Profiles.IsOn = _effects.LightProfiles;
    }

    SkyLightRenderer? skyLight = _getSkyLight();
    if (skyLight != null) skyLight.IsOn = _effects.SkyLightProbe;

    _isApplied = occlusion != null && lensFlare != null && lamps != null && skyLight != null;
    if (_isApplied || _isMissingReported) return;
    Log.Warning("The graphics compositor draws no transparent things, no lens flare, no shadows of lamps or no light of the sky, so not all rendering effects can be switched.");
    _isMissingReported = true;
  }
}
