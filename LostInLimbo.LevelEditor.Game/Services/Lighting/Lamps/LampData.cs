using System;
using Stride.Core.Mathematics;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// Describes a light in the way Stride's shaders want it. Stride keeps the numbers computed here to itself.
/// </summary>
public static class LampData
{
  /// <summary>Smallest range, and smallest difference of a cone's angles, that is divided by.</summary>
  private const float Smallest = 0.001f;

  /// <summary>
  /// Describes a light that shines in all directions.
  /// </summary>
  /// <param name="light">Where it is, and its color with its intensity.</param>
  /// <param name="point">Its settings.</param>
  /// <returns>Data for the shader.</returns>
  public static PointLightData OfPoint(RenderLight light, LightPoint point) =>
    new() { PositionWS = light.Position, InvSquareRadius = InverseSquare(point.Radius), Color = light.Color };

  /// <summary>
  /// Describes a light that shines in a cone.
  /// </summary>
  /// <param name="light">Where it is, its direction, and its color with its intensity.</param>
  /// <param name="spot">Its settings.</param>
  /// <param name="fades">Whether it fades towards the edge of the cone. False when a light profile does that.</param>
  /// <returns>Data for the shader.</returns>
  public static SpotLightData OfSpot(RenderLight light, LightSpot spot, bool fades = true)
  {
    // The light fades between the two angles: scale * cos(angle) + offset is 1 at the inner and 0 at the outer one.
    float outer = CosineOfHalf(MathF.Max(spot.AngleInner, spot.AngleOuter));
    float inner = fades ? CosineOfHalf(MathF.Min(spot.AngleInner, spot.AngleOuter)) : outer;
    float scale = 1.0f / MathF.Max(Smallest, inner - outer);
    return new SpotLightData
    {
      PositionWS = light.Position,
      DirectionWS = light.Direction,
      AngleOffsetAndInvSquareRadius = new Vector3(scale, -outer * scale, InverseSquare(spot.Range)),
      Color = light.Color,
    };
  }

  /// <summary>
  /// Computes 1 / range².
  /// </summary>
  /// <param name="range">Range of a light, meters.</param>
  /// <returns>A finite number, also for a range of 0.</returns>
  private static float InverseSquare(float range)
  {
    float used = MathF.Max(Smallest, range);
    return 1.0f / (used * used);
  }

  /// <summary>
  /// Computes the cosine of half an angle.
  /// </summary>
  /// <param name="degrees">The full angle, degrees.</param>
  /// <returns>Cosine.</returns>
  private static float CosineOfHalf(float degrees) => MathF.Cos(MathUtil.DegreesToRadians(degrees / 2.0f));
}
