using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelEditor.Tests.Services.Lighting.Sky;
using Stride.Core.Diagnostics;
using Stride.Rendering.Images;
using Stride.Rendering.Shadows;

namespace LostInLimbo.LevelEditor.Tests.Services.Effects;

/// <summary>
/// Headless tests for <see cref="RenderingEffectsService"/>, with an effect that never draws.
/// </summary>
public sealed class RenderingEffectsServiceTests
{
  /// <summary>Effects with screen-space ambient occlusion switched off.</summary>
  private static readonly RenderingEffects OcclusionOff = new() { ScreenSpaceAmbientOcclusion = false };

  /// <summary>Shadows and light profiles of lamps, which are never drawn.</summary>
  private static LampLighting Lamps => new(new LampShadowMaps(new ShadowMapRenderer()), new LampProfiles());

  /// <summary>What dims the sky's light, which never draws.</summary>
  private static SkyLightRenderer SkyLight => SkyLightRendererTests.Renderer();

  /// <summary>
  /// A new service has every effect on, but doesn't ask for the effect yet: the compositor may not be loaded.
  /// </summary>
  [Fact]
  public void NewService_AllOn_DoesNotAskForEffect()
  {
    // Arrange + Act: A service that counts how often it asks for the effect.
    int calls = 0;
    var service = new RenderingEffectsService(() => { calls++; return null; }, () => { calls++; return null; },
                                              () => { calls++; return null; }, () => { calls++; return null; });

    // Assert: On, and nothing asked for.
    Assert.True(service.Effects.ScreenSpaceAmbientOcclusion, "Screen-space ambient occlusion must be on by default.");
    Assert.True(service.Effects.LensFlare, "The lens flare must be on by default.");
    Assert.Equal(RenderingEffects.Default, service.Effects);
    Assert.Equal(0, calls);
  }

  /// <summary>
  /// The first value is applied even if it equals the default, since the effect is off at first.
  /// </summary>
  [Fact]
  public void Effects_SetToDefaultFirst_IsApplied()
  {
    // Arrange: The effect is off, as in OcclusionFeature.
    var occlusion = new AmbientOcclusion { Enabled = false };
    var service = new RenderingEffectsService(() => occlusion, () => new LensFlare(), () => Lamps, () => SkyLight);

    // Act: Set the value the service already has.
    service.Effects = RenderingEffects.Default;

    // Assert: Switched on.
    Assert.True(occlusion.Enabled, "The first value must reach the effect.");
  }

  /// <summary>
  /// Screen-space ambient occlusion gets half of Stride's default strength.
  /// </summary>
  [Fact]
  public void Effects_Set_HalvesOcclusionStrength()
  {
    // Arrange: An effect with Stride's default strength.
    var occlusion = new AmbientOcclusion { Enabled = false };
    float defaultStrength = new AmbientOcclusion().ParamIntensity;
    var service = new RenderingEffectsService(() => occlusion, () => new LensFlare(), () => Lamps, () => SkyLight);

    // Act: Apply, change, apply again, so repeated changes can't halve it again.
    service.Effects = RenderingEffects.Default;
    service.Effects = OcclusionOff;
    service.Effects = RenderingEffects.Default;

    // Assert: Half of the default, although the effect was applied more than once.
    Assert.Equal(defaultStrength / 2, occlusion.ParamIntensity, precision: 4);
  }

  /// <summary>
  /// Every change reaches the effect; setting an equal value again does nothing.
  /// </summary>
  [Fact]
  public void Effects_Changed_ReachEffectOncePerChange()
  {
    // Arrange: A service that counts how often it applies.
    var occlusion = new AmbientOcclusion { Enabled = false };
    int calls = 0;
    var service = new RenderingEffectsService(() => { calls++; return occlusion; }, () => new LensFlare(), () => Lamps, () => SkyLight);
    service.Effects = RenderingEffects.Default;

    // Act + Assert: Off.
    service.Effects = OcclusionOff;
    Assert.False(occlusion.Enabled, "Off must reach the effect.");
    Assert.Equal(OcclusionOff, service.Effects);

    // Act + Assert: An equal value isn't applied again.
    service.Effects = OcclusionOff with { };
    Assert.Equal(2, calls);

    // Act + Assert: On again.
    service.Effects = RenderingEffects.Default;
    Assert.True(occlusion.Enabled, "On must reach the effect.");
    Assert.Equal(3, calls);
  }

  /// <summary>
  /// Each effect is switched on its own, also when the others are missing.
  /// </summary>
  [Fact]
  public void Effects_OthersMissing_StillSwitched()
  {
    // Arrange: One service for each effect, without the others.
    LampLighting lamps = Lamps;
    SkyLightRenderer sky = SkyLight;
    var occlusion = new AmbientOcclusion { Enabled = true };
    var flare = new LensFlare { Enabled = true };
    var withLamps = new RenderingEffectsService(() => null, () => null, () => lamps, () => null);
    var withOcclusion = new RenderingEffectsService(() => occlusion, () => null, () => null, () => null);
    var withFlare = new RenderingEffectsService(() => null, () => flare, () => null, () => null);
    var withSky = new RenderingEffectsService(() => null, () => null, () => null, () => sky);

    // Act + Assert: Off.
    var off = new RenderingEffects { ScreenSpaceAmbientOcclusion = false, LensFlare = false, NearLampShadowsFirst = false, LightProfiles = false, SkyLightProbe = false };
    withLamps.Effects = off;
    withOcclusion.Effects = off;
    withFlare.Effects = off;
    withSky.Effects = off;
    Assert.Equal((false, false, false, false, false), (lamps.ShadowMaps.IsOn, lamps.Profiles.IsOn, occlusion.Enabled, flare.Enabled, sky.IsOn));

    // Act + Assert: Only the shadows and the sky's light on again.
    withLamps.Effects = off with { NearLampShadowsFirst = true };
    withSky.Effects = off with { SkyLightProbe = true };
    Assert.Equal((true, false, true), (lamps.ShadowMaps.IsOn, lamps.Profiles.IsOn, sky.IsOn));

    // Act + Assert: Only the lens flare.
    withFlare.Effects = off with { LensFlare = true };
    Assert.True(flare.Enabled, "On must reach the lens flare.");

    // Act + Assert: Only the light profiles.
    withLamps.Effects = off with { LightProfiles = true };
    Assert.Equal((false, true), (lamps.ShadowMaps.IsOn, lamps.Profiles.IsOn));
  }

  /// <summary>
  /// Null is rejected, for the effects and for the constructor's functions.
  /// </summary>
  [Fact]
  public void Null_Throws()
  {
    // Arrange
    var service = new RenderingEffectsService(() => null, () => null, () => null, () => null);

    // Act + Assert: All refuse null.
    Assert.Throws<ArgumentNullException>(() => service.Effects = null!);
    Assert.Throws<ArgumentNullException>(() => new RenderingEffectsService(null!, () => null, () => null, () => null));
    Assert.Throws<ArgumentNullException>(() => new RenderingEffectsService(() => null, null!, () => null, () => null));
    Assert.Throws<ArgumentNullException>(() => new RenderingEffectsService(() => null, () => null, null!, () => null));
    Assert.Throws<ArgumentNullException>(() => new RenderingEffectsService(() => null, () => null, () => null, null!));
  }

  /// <summary>
  /// Without the ambient occlusion the value is kept and one warning is logged, however often it changes. Once it is there, setting the
  /// same value applies it.
  /// </summary>
  [Fact]
  public void Effects_WithoutOcclusion_KeepsValueWarnsOnceAndTriesAgain()
  {
    // Arrange: No effect at first; count this service's warnings.
    AmbientOcclusion? occlusion = null;
    var service = new RenderingEffectsService(() => occlusion, () => new LensFlare(), () => Lamps, () => SkyLight);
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

    // Act: The same value again, now with the effect.
    occlusion = new AmbientOcclusion { Enabled = false };
    service.Effects = RenderingEffects.Default;

    // Assert: Applied.
    Assert.True(occlusion.Enabled, "A value that couldn't be applied must be applied when set again.");
  }
}
