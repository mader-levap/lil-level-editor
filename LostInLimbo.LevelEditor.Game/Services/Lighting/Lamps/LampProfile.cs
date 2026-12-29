using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// How bright a lamp is at each angle from its axis, compared to the same lamp without a profile. All around the axis it is the same.
/// Engine-free and immutable.
/// </summary>
/// <remarks>
/// A profile only moves light around: the lamp gives as much light in total as without one. Two profiles with the same values are equal.
/// </remarks>
public sealed class LampProfile : IEquatable<LampProfile>
{
  /// <summary>Number of values, at equal steps from the axis to <see cref="EndAngle"/>. The shader <c>LampProfileReader</c> knows it too.</summary>
  public const int AngleCount = 64;

  /// <summary>Steps in which the light between two neighboring values is added up.</summary>
  private const int StepsPerValue = 16;

  /// <summary>The values.</summary>
  private readonly float[] _values;

  /// <summary>Hash code of the values.</summary>
  private readonly int _hash;

  /// <summary>
  /// Creates a profile.
  /// </summary>
  /// <param name="values">The finished values; <see cref="AngleCount"/> of them.</param>
  /// <param name="endAngle">Angle from the axis at which the profile ends, radians.</param>
  private LampProfile(IEnumerable<double> values, float endAngle)
  {
    EndAngle = endAngle;
    _values = [.. values.Select(value => (float)value)];

    var hash = new HashCode();
    foreach (float value in _values) hash.Add(value);
    _hash = hash.ToHashCode();
  }

  /// <summary>The brightness: 1 is as bright as without a profile (<see cref="ForPoint"/>), or as the middle of the cone without one.</summary>
  public IReadOnlyList<float> Values => _values;

  /// <summary>Angle from the axis at which the last value lies, radians.</summary>
  public float EndAngle { get; }

  /// <summary>
  /// Makes the profile of a lamp that shines in all directions.
  /// </summary>
  /// <param name="values">Brightness at equal steps of angle from the axis to the opposite direction; only the ratios count.</param>
  /// <returns>The profile.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
  /// <exception cref="ArgumentException">The values make no sense (<see cref="IsValid"/>).</exception>
  public static LampProfile ForPoint(IReadOnlyList<float> values) => new(KeepLight(values, MathF.PI, _ => 1.0), MathF.PI);

  /// <summary>
  /// Makes the profile of a lamp that shines in a cone. It takes the place of the cone's own fading, whose total light it keeps.
  /// </summary>
  /// <param name="values">Brightness at equal steps of angle from the axis to the edge of the cone; only the ratios count.</param>
  /// <param name="innerAngle">Full angle that is fully lit without a profile, degrees.</param>
  /// <param name="outerAngle">Full angle of the cone, degrees; above <paramref name="innerAngle"/>, at most 180.</param>
  /// <returns>The profile.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
  /// <exception cref="ArgumentException">The values make no sense (<see cref="IsValid"/>).</exception>
  /// <exception cref="ArgumentOutOfRangeException">The angles make no sense.</exception>
  public static LampProfile ForSpot(IReadOnlyList<float> values, float innerAngle, float outerAngle)
  {
    CheckCone(innerAngle, outerAngle, 180.0f);
    float endAngle = float.DegreesToRadians(outerAngle / 2.0f);
    return new LampProfile(KeepLight(values, endAngle, angle => Fade(angle, innerAngle, outerAngle)), endAngle);
  }

  /// <summary>
  /// Makes the profile with which a lamp that shines in all directions shines in a cone only, faded as Stride does for a spot light.
  /// For cones too wide for the single shadow map of a spot light.
  /// </summary>
  /// <param name="values">Brightness at equal steps of angle from the axis to the edge of the cone, as for <see cref="ForSpot"/>; null for a cone that only fades.</param>
  /// <param name="innerAngle">Full angle that is fully lit without values, degrees.</param>
  /// <param name="outerAngle">Full angle of the cone, degrees; above <paramref name="innerAngle"/>, at most 360.</param>
  /// <returns>The profile. It goes around to the opposite direction and is 0 outside of the cone.</returns>
  /// <exception cref="ArgumentException">The values make no sense (<see cref="IsValid"/>).</exception>
  /// <exception cref="ArgumentOutOfRangeException">The angles make no sense.</exception>
  public static LampProfile ForWideSpot(IReadOnlyList<float>? values, float innerAngle, float outerAngle)
  {
    CheckCone(innerAngle, outerAngle, 360.0f);
    double edge = double.DegreesToRadians(outerAngle / 2.0);
    double[]? inCone = values == null ? null : KeepLight(values, edge, angle => Fade(angle, innerAngle, outerAngle));
    IEnumerable<double> angles = Enumerable.Range(0, AngleCount).Select(i => Math.PI * i / (AngleCount - 1));
    return new LampProfile(angles.Select(angle => angle >= edge ? 0.0 : inCone == null ? Fade(angle, innerAngle, outerAngle) : Between(inCone, angle / edge)), MathF.PI);
  }

  /// <summary>
  /// Tells whether values can be a profile.
  /// </summary>
  /// <param name="values">Brightness at equal steps of angle.</param>
  /// <returns>True for at least 2 finite values, none negative and at least one above 0.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="values"/> is null.</exception>
  public static bool IsValid(IReadOnlyList<float> values)
  {
    ArgumentNullException.ThrowIfNull(values);
    return values.Count >= 2 && values.All(value => float.IsFinite(value) && value >= 0.0f) && values.Any(value => value > 0.0f);
  }

  /// <inheritdoc />
  public bool Equals(LampProfile? other) =>
    other != null && (ReferenceEquals(this, other) || _hash == other._hash && EndAngle.Equals(other.EndAngle) && _values.AsSpan().SequenceEqual(other._values));

  /// <inheritdoc />
  public override bool Equals(object? obj) => Equals(obj as LampProfile);

  /// <inheritdoc />
  public override int GetHashCode() => _hash;

  /// <summary>
  /// Checks the angles of a cone.
  /// </summary>
  /// <param name="innerAngle">Full angle that is fully lit, degrees.</param>
  /// <param name="outerAngle">Full angle, degrees.</param>
  /// <param name="widest">Largest full angle, degrees.</param>
  /// <exception cref="ArgumentOutOfRangeException">The angles make no sense.</exception>
  private static void CheckCone(float innerAngle, float outerAngle, float widest)
  {
    if (!(outerAngle > 0.0f && outerAngle <= widest)) throw new ArgumentOutOfRangeException(nameof(outerAngle), outerAngle, $"Must be above 0 and at most {widest}.");
    if (!(innerAngle >= 0.0f && innerAngle < outerAngle)) throw new ArgumentOutOfRangeException(nameof(innerAngle), innerAngle, "Must be at least 0 and below the outer angle.");
  }

  /// <summary>
  /// Computes Stride's fading of a spot light toward the edge of its cone (<c>GetAngularAttenuation</c> in <c>LightUtil.sdsl</c>).
  /// </summary>
  /// <param name="angle">Angle from the axis, radians.</param>
  /// <param name="innerAngle">Full angle that is fully lit, degrees.</param>
  /// <param name="outerAngle">Full angle of the cone, degrees.</param>
  /// <returns>Brightness, 0 to 1.</returns>
  private static double Fade(double angle, float innerAngle, float outerAngle)
  {
    double inner = Math.Cos(double.DegreesToRadians(innerAngle / 2.0)), outer = Math.Cos(double.DegreesToRadians(outerAngle / 2.0));
    double fade = Math.Clamp((Math.Cos(angle) - outer) / (inner - outer), 0.0, 1.0);
    return fade * fade;
  }

  /// <summary>
  /// Makes the finished values, with as much light in total as without a profile.
  /// </summary>
  /// <param name="source">Brightness at equal steps from the axis to the end; only the ratios count.</param>
  /// <param name="endAngle">Angle from the axis at which the profile ends, radians.</param>
  /// <param name="without">Brightness at an angle in radians when the lamp has no profile.</param>
  /// <returns><see cref="AngleCount"/> values.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
  /// <exception cref="ArgumentException">The values make no sense (<see cref="IsValid"/>).</exception>
  private static double[] KeepLight(IReadOnlyList<float> source, double endAngle, Func<double, double> without)
  {
    ArgumentNullException.ThrowIfNull(source);
    if (!IsValid(source)) throw new ArgumentException("A light profile needs at least 2 finite values that aren't negative, one of them above 0.", nameof(source));

    // Relative to the largest one, so that huge or tiny numbers don't get lost.
    float largest = source.Max();
    double[] smooth = Smooth([.. source.Select(value => (double)value / largest)]);
    double share = TotalLight(endAngle, without) / TotalLight(endAngle, angle => Between(smooth, angle / endAngle));
    return [.. smooth.Select(value => value * share)];
  }

  /// <summary>
  /// Adds up the light in all directions.
  /// </summary>
  /// <param name="endAngle">Angle from the axis at which the light ends, radians.</param>
  /// <param name="brightness">Brightness at an angle, radians.</param>
  /// <returns>Total light, up to a constant factor.</returns>
  private static double TotalLight(double endAngle, Func<double, double> brightness)
  {
    const int steps = (AngleCount - 1) * StepsPerValue;
    double total = 0.0;
    for (int step = 0; step < steps; step++)
    {
      // The farther from the axis, the larger the ring that is lit at that angle.
      double angle = (step + 0.5) / steps * endAngle;
      total += brightness(angle) * Math.Sin(angle);
    }
    return total / steps;
  }

  /// <summary>
  /// Reads between two neighboring values, as the shader does.
  /// </summary>
  /// <param name="values">The values.</param>
  /// <param name="place">Place from 0, the first value, to 1, the last one.</param>
  /// <returns>Value there.</returns>
  private static double Between(double[] values, double place)
  {
    double at = place * (values.Length - 1);
    int before = Math.Min((int)at, values.Length - 2);
    return double.Lerp(values[before], values[before + 1], at - before);
  }

  /// <summary>
  /// Draws a smooth curve through values, as straight lines would show as rings of light on a wall. It never goes above or below two neighbors
  /// (monotone cubic interpolation by Fritsch and Carlson).
  /// </summary>
  /// <param name="source">Values at equal steps; at least 2.</param>
  /// <returns><see cref="AngleCount"/> values of the curve at equal steps.</returns>
  private static double[] Smooth(double[] source)
  {
    int last = source.Length - 1;
    var slopes = new double[source.Length];
    slopes[0] = source[1] - source[0];
    slopes[last] = source[last] - source[last - 1];
    for (int i = 1; i < last; i++)
    {
      // Flat at a peak or dip; otherwise the harmonic mean of both sides, which can't overshoot.
      double before = source[i] - source[i - 1], after = source[i + 1] - source[i];
      slopes[i] = before * after > 0.0 ? 2.0 * before * after / (before + after) : 0.0;
    }

    var result = new double[AngleCount];
    for (int i = 0; i < AngleCount; i++)
    {
      double at = (double)i / (AngleCount - 1) * last;
      int from = Math.Min((int)at, last - 1);
      double t = at - from, left = 1.0 - t;
      double value = (1.0 + 2.0 * t) * left * left * source[from] + t * left * left * slopes[from]
        + t * t * (3.0 - 2.0 * t) * source[from + 1] - t * t * left * slopes[from + 1];
      result[i] = Math.Max(0.0, value);
    }
    return result;
  }
}
