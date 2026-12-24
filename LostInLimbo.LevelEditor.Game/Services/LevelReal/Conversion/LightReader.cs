using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// The light of a placed piece, in Stride's coordinates and units.
/// </summary>
/// <param name="Position">Where it is.</param>
/// <param name="Color">Its color (sRGB).</param>
/// <param name="Range">How far it reaches, meters.</param>
/// <param name="Intensity">Its brightness, in Stride's unit.</param>
/// <param name="Cone">Its cone; null when it shines in all directions.</param>
/// <param name="CastsShadows">
/// Whether things block it. False when it lies inside a body that casts shadows and would swallow it all.
/// </param>
public sealed record LightData(Vector3 Position, Color Color, float Range, float Intensity, LightCone? Cone, bool CastsShadows);

/// <summary>
/// Cone of a spot light.
/// </summary>
/// <param name="Direction">Direction it shines in; not zero.</param>
/// <param name="Angle">Full angle, degrees.</param>
public sealed record LightCone(Vector3 Direction, float Angle);

/// <summary>
/// Reads the light that the asset of a piece describes. Engine-free: the shell makes the light. One that makes no sense is
/// reported with a reason, as the catalog of a loaded world may never have been checked.
/// </summary>
/// <remarks>
/// A bulb often lies inside its lamp's box. The body of an entity that gives light therefore casts no shadows. Anything else
/// does also with a light, as walls must stay tight around it; there, a light inside the asset's box casts none.
/// </remarks>
public static class LightReader
{
  /// <summary>Stride's intensity for a light of the catalog's brightness 1, a household bulb.</summary>
  public const float IntensityOfBulb = 3.0f;

  /// <summary>End of the range of a cone's full angle, degrees.</summary>
  private const float MaxAngle = 180.0f;

  /// <summary>
  /// Reads the light of a piece.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="light">The light; null when the asset has none, or one that lights nothing.</param>
  /// <param name="problem">What is wrong with the light; otherwise null.</param>
  /// <returns>False when the light makes no sense.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryRead(LilPiece piece, ThmAsset asset, out LightData? light, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    light = null;
    problem = null;
    if (asset.Light is not { } source) return true;

    if (!MaterialColors.TryParse(source.Color, out Color color)) problem = $"the light's color \"{source.Color}\" is not #RRGGBB";
    else if (!IsAmount(source.Range) || !IsAmount(source.Intensity)) problem = $"the light's range {source.Range} or intensity {source.Intensity} makes no sense";
    if (problem != null) return false;

    // The offset belongs to the model, so it is stretched and turned with it.
    NumVector3 position = piece.Position + NumVector3.Transform(source.Offset * piece.Scale, piece.Rotation);
    if (!IsFinite(position))
    {
      problem = $"the light's offset {source.Offset} at scale {piece.Scale} is not finite";
      return false;
    }

    LightCone? cone = null;
    switch (source.Kind)
    {
      case EnThmLightKind.Point:
        break;
      case EnThmLightKind.Spot:
        if (source.Direction is not { } direction || !IsFinite(direction) || direction == NumVector3.Zero || source.Angle is not (> 0.0f and < MaxAngle))
        {
          problem = $"the spot light's direction {source.Direction} or angle {source.Angle} makes no sense";
          return false;
        }
        cone = new LightCone(LevelCoordinates.ToStridePosition(NumVector3.Transform(NumVector3.Normalize(direction), piece.Rotation)), source.Angle.Value);
        break;
      default:
        problem = $"the light's kind {source.Kind} is unknown";
        return false;
    }

    if (source.Range > 0.0f && source.Intensity > 0.0f)
      light = new LightData(LevelCoordinates.ToStridePosition(position), color, source.Range, source.Intensity * IntensityOfBulb, cone, asset.Kind == EnThmAssetKind.Entity || !IsInBox(asset, source.Offset));
    return true;
  }

  /// <summary>Whether a point lies in or on the box of an asset that has one.</summary>
  private static bool IsInBox(ThmAsset asset, NumVector3 point) =>
    asset is { BoxMin: { } min, BoxMax: { } max } && NumVector3.Clamp(point, min, max) == point;

  /// <summary>Whether a value is finite and not below 0.</summary>
  private static bool IsAmount(float value) => float.IsFinite(value) && value >= 0.0f;

  /// <summary>Whether every component is finite.</summary>
  private static bool IsFinite(NumVector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
