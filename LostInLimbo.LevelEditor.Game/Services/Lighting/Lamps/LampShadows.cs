using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// Shadows that the lamps of a level cast. All lamps of a kind have the same filter, as each filter needs shaders of its own.
/// </summary>
public static class LampShadows
{
  /// <summary>
  /// Largest size of a lamp's shadow map. Stride makes it smaller when the light covers little of the screen.
  /// </summary>
  private const LightShadowMapSize Size = LightShadowMapSize.Medium;

  /// <summary>
  /// How far a surface is moved toward the lamp before it is compared with the shadow map, meters. Only for our shaders
  /// (<see cref="ShadowShaders"/>), which use it for spot lights in the same way; Stride's need ten times as much, or walls get stripes.
  /// </summary>
  private const float Offset = 0.003f;

  /// <summary>
  /// Makes the shadow of a lamp that shines in all directions.
  /// </summary>
  /// <returns>New settings, switched on.</returns>
  public static LightPointShadowMap OfPoint() => WithSettings(new LightPointShadowMap { Type = LightPointShadowMapType.CubeMap });

  /// <summary>
  /// Makes the shadow of a lamp that shines in a cone.
  /// </summary>
  /// <returns>New settings, switched on.</returns>
  public static LightStandardShadowMap OfSpot() => WithSettings(new LightStandardShadowMap());

  /// <summary>
  /// Sets what all lamps have in common.
  /// </summary>
  /// <typeparam name="T">Kind of shadow.</typeparam>
  /// <param name="shadow">The shadow to set.</param>
  /// <returns>The same shadow.</returns>
  private static T WithSettings<T>(T shadow) where T : LightShadowMap
  {
    shadow.Enabled = true;
    shadow.Size = Size;
    shadow.Filter = new LightShadowMapFilterTypePcf { FilterSize = LightShadowMapFilterTypePcfSize.Filter3x3 };
    shadow.BiasParameters.DepthBias = Offset;
    shadow.BiasParameters.NormalOffsetScale = 0.0f;
    return shadow;
  }
}
