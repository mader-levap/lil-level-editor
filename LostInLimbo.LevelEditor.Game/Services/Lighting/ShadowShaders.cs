using System;
using System.Collections.Generic;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.Lighting;

/// <summary>
/// Puts our shaders in the place of Stride's, for the shadows of lamps and the sun. Stride's move all surfaces a few centimeters toward the light to hide the
/// flaws of coarse shadow maps, so shadows begin too late. Ours need nearly none of that (<c>LampShadowPlane</c>, <c>SunShadowReceiver</c>). The values for them
/// still come from Stride, as they are derived from its shaders.
/// </summary>
public static class ShadowShaders
{
  /// <summary>Names of our shaders, by those of Stride's.</summary>
  private static readonly Dictionary<string, string> Ours = new()
  {
    ["ShadowMapReceiverPointCubeMap"] = "LampShadowReceiver",
    ["ShadowMapReceiverSpot"] = "LampSpotShadowReceiver",
    ["ShadowMapReceiverDirectional"] = "SunShadowReceiver",
  };

  /// <summary>
  /// Replaces Stride's shader.
  /// </summary>
  /// <param name="mixin">Shaders of a group of lights, with those of their shadows.</param>
  /// <exception cref="ArgumentNullException"><paramref name="mixin"/> is null.</exception>
  /// <exception cref="InvalidOperationException">Stride's shader isn't among them.</exception>
  public static void UseIn(ShaderMixinSource mixin)
  {
    ArgumentNullException.ThrowIfNull(mixin);
    int place = mixin.Mixins.FindIndex(shader => Ours.ContainsKey(shader.ClassName));
    if (place < 0) throw new InvalidOperationException($"The shaders of the lights have none of {string.Join(", ", Ours.Keys)}.");

    // A new object: Stride keeps the old one for itself.
    mixin.Mixins[place] = new ShaderClassSource(Ours[mixin.Mixins[place].ClassName]) { GenericArguments = mixin.Mixins[place].GenericArguments };
  }
}
