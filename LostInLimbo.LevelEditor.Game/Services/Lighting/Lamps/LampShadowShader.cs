using System;
using Stride.Shaders;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// Puts our shader <c>LampShadowReceiver</c> in the place of Stride's, for the shadows of lamps that shine in all directions. Stride's
/// draws dark marks on walls close to a lamp. The values for it still come from Stride, as ours is derived from it.
/// </summary>
public static class LampShadowShader
{
  /// <summary>Name of Stride's shader.</summary>
  private const string Strides = "ShadowMapReceiverPointCubeMap";

  /// <summary>Name of ours.</summary>
  private const string Ours = "LampShadowReceiver";

  /// <summary>
  /// Replaces Stride's shader.
  /// </summary>
  /// <param name="mixin">Shaders of a group of point lights, with those of their shadows.</param>
  /// <exception cref="ArgumentNullException"><paramref name="mixin"/> is null.</exception>
  /// <exception cref="InvalidOperationException">Stride's shader isn't among them.</exception>
  public static void UseIn(ShaderMixinSource mixin)
  {
    ArgumentNullException.ThrowIfNull(mixin);
    int place = mixin.Mixins.FindIndex(shader => shader.ClassName == Strides);
    if (place < 0) throw new InvalidOperationException($"The shaders of a point light have no {Strides}.");

    // A new object: Stride keeps the old one for itself.
    mixin.Mixins[place] = new ShaderClassSource(Ours) { GenericArguments = mixin.Mixins[place].GenericArguments };
  }
}
