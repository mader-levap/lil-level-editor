using System.Reflection;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core.Mathematics;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Tests for <see cref="LampData"/>: the numbers must be those that Stride computes for itself, also in a later version.
/// </summary>
public sealed class LampDataTests
{
  /// <summary>
  /// A point light gets Stride's numbers, also with a range of 0.
  /// </summary>
  /// <param name="radius">Range, meters.</param>
  [Theory]
  [InlineData(5.0f)]
  [InlineData(0.0f)]
  public void OfPoint_IsAsStrideComputesIt(float radius)
  {
    // Arrange
    var point = new LightPoint { Radius = radius };
    RenderLight light = Light(point);

    // Act
    PointLightData data = LampData.OfPoint(light, point);

    // Assert
    Assert.Equal((light.Position, light.Color), (data.PositionWS, data.Color));
    Assert.Equal(Hidden(point, "InvSquareRadius"), data.InvSquareRadius);
  }

  /// <summary>
  /// A spot light gets Stride's numbers, also with equal angles, with swapped ones, and with a range of 0.
  /// </summary>
  /// <param name="range">Range, meters.</param>
  /// <param name="inner">Angle that is fully lit, degrees.</param>
  /// <param name="outer">Full angle, degrees.</param>
  [Theory]
  [InlineData(5.0f, 48.0f, 60.0f)]
  [InlineData(5.0f, 60.0f, 60.0f)]
  [InlineData(5.0f, 90.0f, 60.0f)]
  [InlineData(0.0f, 48.0f, 60.0f)]
  public void OfSpot_IsAsStrideComputesIt(float range, float inner, float outer)
  {
    // Arrange
    var spot = new LightSpot { Range = range, AngleInner = inner, AngleOuter = outer };
    RenderLight light = Light(spot);

    // Act
    SpotLightData data = LampData.OfSpot(light, spot);

    // Assert
    Assert.Equal((light.Position, light.Direction, light.Color), (data.PositionWS, data.DirectionWS, data.Color));
    Vector3 numbers = data.AngleOffsetAndInvSquareRadius;
    AssertClose(Hidden(spot, "LightAngleScale"), numbers.X);
    AssertClose(Hidden(spot, "LightAngleOffset"), numbers.Y);
    AssertClose(Hidden(spot, "InvSquareRange"), numbers.Z);
  }

  /// <summary>
  /// A spot light whose profile does the fading is fully lit up to the edge of its cone.
  /// </summary>
  [Fact]
  public void OfSpot_WithoutFading_IsFullyLitUpToTheEdge()
  {
    // Arrange
    var spot = new LightSpot { Range = 5.0f, AngleInner = 48.0f, AngleOuter = 60.0f };

    // Act: As the shader computes it from the numbers.
    Vector3 numbers = LampData.OfSpot(Light(spot), spot, fades: false).AngleOffsetAndInvSquareRadius;
    float At(float degrees) => Math.Clamp(MathF.Cos(MathUtil.DegreesToRadians(degrees)) * numbers.X + numbers.Y, 0.0f, 1.0f);

    // Assert
    Assert.Equal((1.0f, 1.0f), (At(0.0f), At(29.5f)));
    Assert.Equal(0.0f, At(30.1f));
  }

  /// <summary>
  /// Makes a light as Stride does for a frame.
  /// </summary>
  /// <param name="type">Its settings; Stride computes its hidden numbers.</param>
  /// <returns>The light.</returns>
  private static RenderLight Light(ILight type)
  {
    var light = new RenderLight { Type = type, Position = new Vector3(1, 2, 3), Direction = -Vector3.UnitY, Color = new Color3(4, 5, 6) };
    type.Update(light);
    return light;
  }

  /// <summary>
  /// Reads a number that Stride keeps to itself.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <param name="name">Name of the field.</param>
  /// <returns>Its value.</returns>
  private static float Hidden(ILight light, string name)
  {
    FieldInfo? field = light.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    Assert.True(field != null, $"Stride has no {name} any more: check whether LampData still fits its shaders.");
    return Assert.IsType<float>(field.GetValue(light));
  }

  /// <summary>
  /// Compares two numbers of any size.
  /// </summary>
  /// <param name="expected">Expected number.</param>
  /// <param name="actual">Actual number.</param>
  private static void AssertClose(float expected, float actual) =>
    Assert.True(MathF.Abs(expected - actual) <= 1e-4f * MathF.Max(1.0f, MathF.Abs(expected)), $"Expected {expected}, but it is {actual}.");
}
