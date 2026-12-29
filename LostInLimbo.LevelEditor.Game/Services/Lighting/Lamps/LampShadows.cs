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
  /// How far a surface is moved along its normal before it is compared with a lamp's shadow map, in units of about 0.5 mm and
  /// less the straighter the light falls on it. Stride's default of 10 leaves stripes on walls a lamp shines along; much more
  /// draws thin lines where two sides of a cube map meet.
  /// </summary>
  private const float NormalOffset = 40.0f;

  /// <summary>How far a surface is moved toward a point light before it is compared with its shadow map, meters.</summary>
  private const float PointBias = 0.03f;

  /// <summary>
  /// The same for a spot light, where Stride takes it from the projected depth: in units of its near plane, 1 cm. So this
  /// moves a surface by 1 % of its distance; Stride's default of 0.01 loses the shadows of things past half the way.
  /// </summary>
  private const float SpotBias = 0.0001f;

  /// <summary>
  /// Makes the shadow of a lamp that shines in all directions.
  /// </summary>
  /// <returns>New settings, switched on.</returns>
  public static LightPointShadowMap OfPoint() => WithSettings(new LightPointShadowMap { Type = LightPointShadowMapType.CubeMap }, PointBias);

  /// <summary>
  /// Makes the shadow of a lamp that shines in a cone.
  /// </summary>
  /// <returns>New settings, switched on.</returns>
  public static LightStandardShadowMap OfSpot() => WithSettings(new LightStandardShadowMap(), SpotBias);

  /// <summary>
  /// Sets what all lamps have in common.
  /// </summary>
  /// <typeparam name="T">Kind of shadow.</typeparam>
  /// <param name="shadow">The shadow to set.</param>
  /// <param name="depthBias">Bias of its kind.</param>
  /// <returns>The same shadow.</returns>
  private static T WithSettings<T>(T shadow, float depthBias) where T : LightShadowMap
  {
    shadow.Enabled = true;
    shadow.Size = Size;
    shadow.Filter = new LightShadowMapFilterTypePcf { FilterSize = LightShadowMapFilterTypePcfSize.Filter3x3 };
    shadow.BiasParameters.DepthBias = depthBias;
    shadow.BiasParameters.NormalOffsetScale = NormalOffset;
    return shadow;
  }
}
