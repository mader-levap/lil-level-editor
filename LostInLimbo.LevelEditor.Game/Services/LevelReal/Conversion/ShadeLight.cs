using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What a lamp shines through.
/// </summary>
/// <param name="Color">Color of the undamaged material, sRGB.</param>
/// <param name="Wear">How it wears out; null when it can only be corrupted.</param>
public sealed record ShadeMaterial(Color Color, WearSet? Wear);

/// <summary>
/// Calculates how much light a damaged shade still lets through. Engine-free.
/// </summary>
/// <remarks>
/// This is the average over the whole shade of what the shaders <c>WearSurface</c> and <c>WearGlow</c> do to each of its pixels, so that the light
/// gets darker together with the shade. As there, damage only takes light away. Marks of edges and corners aren't known here and don't count.
/// </remarks>
public static class ShadeLight
{
  /// <summary>Smallest share of the brightness that is left: a lamp that is on has to light its room.</summary>
  public const float LeastBrightness = 0.3f;

  /// <summary>Edge length of places that are worse or better than others, meters. <c>PlaceSize</c> of the shader.</summary>
  private const float PlaceSize = 2.7f;

  /// <summary>Darkest color that is divided by.</summary>
  private const float Darkest = 0.001f;

  /// <summary>How strongly the surface itself ages on average, as a share of the strength: between 0.5 and 1 in the shader.</summary>
  private const float AgeShare = 0.75f;

  /// <summary>
  /// Calculates the share of the light that gets through, compared to an undamaged shade. A test picture on it (<see cref="LevelWear.DebugUv"/>) takes none away.
  /// </summary>
  /// <param name="shade">Material of the shade.</param>
  /// <param name="wear">How damaged the level is shown.</param>
  /// <param name="place">Place of the lamp's model in the level, Stride coordinates.</param>
  /// <returns>Linear red, green and blue, each 0 to 1; together at least <see cref="LeastBrightness"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="shade"/> or <paramref name="wear"/> is null.</exception>
  public static Color3 Through(ShadeMaterial shade, LevelWear wear, Vector3 place)
  {
    ArgumentNullException.ThrowIfNull(shade);
    ArgumentNullException.ThrowIfNull(wear);
    if (wear.DebugUv != EnDebugUv.None) return new Color3(1.0f);
    Color3 surface = Color3.Max(shade.Color.ToColor3().ToLinear(), new Color3(Darkest)), through = new(1.0f);
    Vector2 strength = StrengthAt(wear, place);
    if (shade.Wear != null) through *= Damage(shade.Wear, strength.X, ref surface);
    if (WearSets.FindCorruption(wear.CorruptionSet) is { } corruption) through *= Damage(corruption, strength.Y, ref surface);

    float brightness = 0.2126f * through.R + 0.7152f * through.G + 0.0722f * through.B;
    return brightness >= LeastBrightness ? through : Color3.Min(through * (LeastBrightness / brightness), new Color3(1.0f));
  }

  /// <summary>
  /// Calculates how strong wear and corruption are for a whole object.
  /// </summary>
  /// <param name="wear">How damaged the level is shown.</param>
  /// <param name="place">Place of the object, Stride coordinates.</param>
  /// <returns>Wear (X) and corruption (Y), 0 to 2.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="wear"/> is null.</exception>
  public static Vector2 StrengthAt(LevelWear wear, Vector3 place)
  {
    ArgumentNullException.ThrowIfNull(wear);
    Vector3 noise = SoftNoise(place / PlaceSize);
    return new Vector2(wear.Wear * FactorOf(noise.X), wear.Corruption * FactorOf(noise.Y));

    float FactorOf(float value) => MathUtil.Lerp(1.0f, 2.0f * MathUtil.SmoothStep((value - 0.15f) / 0.7f), wear.Unevenness);
  }

  /// <summary>
  /// Damages a surface with a set, as the shader's function of the same name, but on average.
  /// </summary>
  /// <param name="set">The set.</param>
  /// <param name="strength">How strong the damage is.</param>
  /// <param name="surface">Average color of the surface before and after, linear.</param>
  /// <returns>Share of the light that is left.</returns>
  private static Color3 Damage(WearSet set, float strength, ref Color3 surface)
  {
    if (strength <= 0.0f) return new Color3(1.0f);
    Color3 aged = Color3.Lerp(new Color3(1.0f), Linear(set.AgeTint), AgeShare * MathF.Min(strength, 1.0f));
    float settled = set.DepositOpacity * Covered(Reached(strength, set.DepositStart) * set.DepositShare, set.DepositSoftness);
    float lost = Covered(Reached(strength, set.LossStart) * set.LossShare, softness: 0.0f);

    Color3 before = surface, deposit = Linear(set.DepositColor), beneath = Color3.Lerp(Linear(set.BeneathColor), before, set.OwnColor);
    surface = Color3.Max(Color3.Lerp(Color3.Lerp(before * aged, deposit, settled), beneath, lost), new Color3(Darkest));
    // What is brighter than the surface lets no more light through.
    return Color3.Lerp(Color3.Lerp(aged, ShareOf(deposit, before), settled), ShareOf(beneath, before), lost);
  }

  /// <summary>Brightness of a color compared to another one, each channel at most 1.</summary>
  private static Color3 ShareOf(Color3 color, Color3 of) => new(MathF.Min(color.R / of.R, 1.0f), MathF.Min(color.G / of.G, 1.0f), MathF.Min(color.B / of.B, 1.0f));

  /// <summary>Share of the range from a start to 1 that a strength has reached.</summary>
  private static float Reached(float strength, float start) => MathF.Max((strength - start) / MathF.Max(1.0f - start, 0.001f), 0.0f);

  /// <summary>
  /// Calculates how much is covered at a level: the average of <c>smoothstep(order, order + softness, level)</c> over all orders from 0 to 1, which
  /// the images of the sets have equally often.
  /// </summary>
  private static float Covered(float level, float softness)
  {
    return Sum(level) - Sum(level - 1.0f);

    // The same over all orders below 1, however low.
    float Sum(float to)
    {
      if (to <= 0.0f) return 0.0f;
      if (to >= softness) return to - softness / 2.0f;
      float share = to / softness;
      return softness * share * share * share * (1.0f - share / 2.0f);
    }
  }

  /// <summary>Light of a color.</summary>
  private static Color3 Linear(Color color) => color.ToColor3().ToLinear();

  /// <summary>Three independent soft noises between 0 and 1, as in the shader: their places are one unit large.</summary>
  private static Vector3 SoftNoise(Vector3 position)
  {
    var corner = new Vector3(MathF.Floor(position.X), MathF.Floor(position.Y), MathF.Floor(position.Z));
    Vector3 t = position - corner;
    t = new Vector3(MathUtil.SmoothStep(t.X), MathUtil.SmoothStep(t.Y), MathUtil.SmoothStep(t.Z));
    return Vector3.Lerp(Layer(0.0f), Layer(1.0f), t.Z);

    Vector3 Layer(float z) => Vector3.Lerp(Vector3.Lerp(HashAt(corner + new Vector3(0, 0, z)), HashAt(corner + new Vector3(1, 0, z)), t.X),
                                           Vector3.Lerp(HashAt(corner + new Vector3(0, 1, z)), HashAt(corner + new Vector3(1, 1, z)), t.X), t.Y);
  }

  /// <summary>Three numbers between 0 and 1 for a point with whole coordinates, the same as in the shader.</summary>
  private static Vector3 HashAt(Vector3 corner)
  {
    var p = new Vector3(Fraction(corner.X * 0.1031f), Fraction(corner.Y * 0.1030f), Fraction(corner.Z * 0.0973f));
    p += new Vector3(Vector3.Dot(p, new Vector3(p.Y, p.X, p.Z) + new Vector3(33.33f)));
    return new Vector3(Fraction((p.X + p.Y) * p.Z), Fraction((p.X + p.X) * p.Y), Fraction((p.Y + p.X) * p.X));
  }

  /// <summary>What is behind the point; also for numbers below 0 from 0 to 1.</summary>
  private static float Fraction(float value) => value - MathF.Floor(value);
}
