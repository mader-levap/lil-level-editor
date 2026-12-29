using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core.Mathematics;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Tests for <see cref="LampProfile"/>.
/// </summary>
public sealed class LampProfileTests
{
  /// <summary>Full angle of the cone that is fully lit without a profile, degrees.</summary>
  private const float InnerAngle = 80.0f;

  /// <summary>Full angle of the cone, degrees.</summary>
  private const float OuterAngle = 100.0f;

  /// <summary>Values like those of a lamp with a shade: bright below and above, dim at the sides.</summary>
  private static readonly float[] Shade = [1, 1, 0.75f, 0.25f, 0.25f, 0.25f, 0.9f];

  /// <summary>
  /// An even profile is as bright everywhere as no profile, however large its values are.
  /// </summary>
  /// <param name="value">Every value.</param>
  [Theory]
  [InlineData(1.0f)]
  [InlineData(1e-30f)]
  [InlineData(1e30f)]
  public void ForPoint_Even_IsAllOnes(float value)
  {
    // Act
    LampProfile profile = LampProfile.ForPoint([value, value, value]);

    // Assert
    Assert.Equal(LampProfile.AngleCount, profile.Values.Count);
    Assert.All(profile.Values, brightness => Assert.Equal(1.0f, brightness, 1e-5f));
    Assert.Equal(MathF.PI, profile.EndAngle);
  }

  /// <summary>
  /// A lamp that shines in all directions gives as much light in total as without a profile.
  /// </summary>
  [Fact]
  public void ForPoint_Uneven_KeepsTotalLight()
  {
    // Act
    LampProfile profile = LampProfile.ForPoint(Shade);

    // Assert: Without a profile the light, added up over the sphere, is 2 (without the constant 2π).
    Assert.Equal(2.0, TotalLight(profile), 1e-3);
  }

  /// <summary>
  /// A lamp that shines in a cone gives as much light in total as with Stride's fading, computed here on its own.
  /// </summary>
  [Fact]
  public void ForSpot_KeepsTotalLightOfTheFadingCone()
  {
    // Arrange: Stride fades with the square of a straight line over the cosine of the angle.
    const int steps = 100_000;
    double inner = Math.Cos(double.DegreesToRadians(InnerAngle / 2)), outer = Math.Cos(double.DegreesToRadians(OuterAngle / 2)), end = double.DegreesToRadians(OuterAngle / 2), expected = 0;
    for (int i = 0; i < steps; i++)
    {
      double angle = (i + 0.5) / steps * end, fade = Math.Clamp((Math.Cos(angle) - outer) / (inner - outer), 0, 1);
      expected += fade * fade * Math.Sin(angle) * end / steps;
    }

    // Act
    LampProfile profile = LampProfile.ForSpot([1, 0.6f, 0.2f, 0], InnerAngle, OuterAngle);

    // Assert: The same total, brighter in the middle, dark at the edge.
    Assert.Equal((float)end, profile.EndAngle, 1e-6f);
    Assert.Equal(expected, TotalLight(profile), 1e-3);
    Assert.True(profile.Values[0] > 1.0f, $"The middle isn't brighter than before: {profile.Values[0]}.");
    Assert.Equal(0.0f, profile.Values[^1]);
  }

  /// <summary>
  /// A wide cone is as bright as without one in its middle, fades as a spot light of Stride does, and is dark behind.
  /// </summary>
  [Fact]
  public void ForWideSpot_NoValues_IsStridesFadingCone()
  {
    // Arrange: Stride's own numbers for the cone, which it computes also above 180 degrees.
    const float inner = 232.0f, outer = 290.0f;
    var spot = new LightSpot { Range = 5.0f, AngleInner = inner, AngleOuter = outer };
    Vector3 numbers = LampData.OfSpot(new RenderLight { Type = spot }, spot).AngleOffsetAndInvSquareRadius;

    // Act
    LampProfile profile = LampProfile.ForWideSpot(null, inner, outer);

    // Assert
    Assert.Equal(MathF.PI, profile.EndAngle);
    Assert.Equal((1.0f, 0.0f), (profile.Values[0], profile.Values[^1]));
    for (int i = 0; i < LampProfile.AngleCount; i++)
    {
      float fade = Math.Clamp(MathF.Cos(MathF.PI * i / (LampProfile.AngleCount - 1)) * numbers.X + numbers.Y, 0.0f, 1.0f);
      Assert.Equal(fade * fade, profile.Values[i], 1e-4f);
    }
  }

  /// <summary>
  /// Values shape the light inside a wide cone, with the total light of the cone without them.
  /// </summary>
  [Fact]
  public void ForWideSpot_Values_KeepTotalLightAndStayInTheCone()
  {
    // Act
    LampProfile plain = LampProfile.ForWideSpot(null, 160, 200), shaped = LampProfile.ForWideSpot([1, 0.5f, 0.2f], 160, 200);

    // Assert: Nothing behind 100 degrees from the axis. The edge falls between two values, so the total is a little rough.
    Assert.InRange(TotalLight(shaped) / TotalLight(plain), 0.97, 1.03);
    Assert.True(shaped.Values[0] > 1.0f, $"The middle isn't brighter: {shaped.Values[0]}.");
    Assert.All(shaped.Values.Skip((int)(100.0 / 180.0 * (LampProfile.AngleCount - 1)) + 1), value => Assert.Equal(0.0f, value));
  }

  /// <summary>
  /// The curve goes through the values at their angles, and never above or below its two neighbors.
  /// </summary>
  [Fact]
  public void Values_AreSmoothButDoNotOvershoot()
  {
    // Arrange: As many steps as fit into the table, so that some of its places are exactly those of the source: 63 = 7 * 9.
    float[] source = [1, 1, 0.9f, 0.1f, 0.1f, 0.5f, 0.2f, 0];

    // Act
    LampProfile profile = LampProfile.ForPoint(source);

    // Assert
    float scale = profile.Values[0] / source[0];
    for (int i = 0; i < LampProfile.AngleCount; i++)
    {
      int before = Math.Min(i / 9, source.Length - 2);
      float low = MathF.Min(source[before], source[before + 1]) * scale, high = MathF.Max(source[before], source[before + 1]) * scale;
      Assert.InRange(profile.Values[i], low - 1e-5f, high + 1e-5f);
      if (i % 9 == 0) Assert.Equal(source[i / 9] * scale, profile.Values[i], 1e-5f);
    }
  }

  /// <summary>
  /// Only the ratios count: profiles that shine the same are equal, others aren't, also when only their cones differ.
  /// </summary>
  [Fact]
  public void Equals_SameLight_IsEqual()
  {
    // Arrange
    LampProfile profile = LampProfile.ForPoint([1, 0.5f, 0]);

    // Act + Assert
    Assert.Equal(profile, LampProfile.ForPoint([2, 1, 0]));
    Assert.Equal(profile.GetHashCode(), LampProfile.ForPoint([2, 1, 0]).GetHashCode());
    Assert.NotEqual(profile, LampProfile.ForPoint([1, 0.4f, 0]));
    Assert.NotEqual(LampProfile.ForSpot([1, 0], InnerAngle, OuterAngle), LampProfile.ForSpot([1, 0], InnerAngle, OuterAngle + 1));
    Assert.False(profile.Equals(null), "It equals null.");
  }

  /// <summary>
  /// Values and angles that make no sense are refused.
  /// </summary>
  [Fact]
  public void Senseless_Throws()
  {
    // Act + Assert: Values.
    foreach (float[] values in new float[][] { [], [1], [0, 0], [1, -1], [1, float.NaN], [1, float.PositiveInfinity] })
    {
      Assert.False(LampProfile.IsValid(values), $"Valid: {string.Join(" ", values)}.");
      Assert.Throws<ArgumentException>(() => LampProfile.ForPoint(values));
    }
    Assert.Throws<ArgumentNullException>(() => LampProfile.ForPoint(null!));

    // Act + Assert: Angles.
    foreach ((float inner, float outer) in new[] { (0.0f, 0.0f), (0.0f, 181.0f), (60.0f, 60.0f), (-1.0f, 60.0f), (float.NaN, 60.0f), (0.0f, float.NaN) })
      Assert.Throws<ArgumentOutOfRangeException>(() => LampProfile.ForSpot([1, 0], inner, outer));
    Assert.Throws<ArgumentOutOfRangeException>(() => LampProfile.ForWideSpot(null, 0.0f, 361.0f));
    Assert.Throws<ArgumentException>(() => LampProfile.ForWideSpot([0, 0], 160.0f, 200.0f));
  }

  /// <summary>
  /// Adds up the light of a profile over all directions, as the shader reads it: straight lines between the values.
  /// </summary>
  /// <param name="profile">The profile.</param>
  /// <returns>Total light, without the constant 2π.</returns>
  private static double TotalLight(LampProfile profile)
  {
    const int steps = 100_000;
    double total = 0;
    for (int i = 0; i < steps; i++)
    {
      double share = (i + 0.5) / steps, at = share * (profile.Values.Count - 1);
      int before = (int)at;
      total += double.Lerp(profile.Values[before], profile.Values[before + 1], at - before) * Math.Sin(share * profile.EndAngle) * profile.EndAngle / steps;
    }
    return total;
  }
}
