using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Tests for <see cref="ShadeLight"/>.
/// </summary>
public sealed class ShadeLightTests
{
  /// <summary>A beige lampshade.</summary>
  private static readonly ShadeMaterial Shade = new(new Color(221, 191, 140), TestCatalogs.Wear(TestCatalogs.ClothWear));

  /// <summary>Damage that is the same everywhere.</summary>
  private static LevelWear Even(float wear, float corruption, string? set = null) =>
    LevelWear.None with { Wear = wear, Corruption = corruption, CorruptionSet = set ?? WearSets.Meat.Name, Unevenness = 0.0f };

  /// <summary>Brightness of a color, linear.</summary>
  private static float Brightness(Color3 color) => 0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B;

  /// <summary>
  /// Without damage, all light gets through. What can only be corrupted doesn't wear out.
  /// </summary>
  [Fact]
  public void Through_NoDamage_IsAll()
  {
    // Act + Assert
    Assert.Equal(new Color3(1.0f), ShadeLight.Through(Shade, Even(0, 0), Vector3.One));
    Assert.Equal(new Color3(1.0f), ShadeLight.Through(Shade with { Wear = null }, Even(1, 0), Vector3.One));
    // A test picture is no damage, and hides what there is.
    foreach (EnDebugUv debugUv in new[] { EnDebugUv.Wear, EnDebugUv.Corruption })
      Assert.Equal(new Color3(1.0f), ShadeLight.Through(Shade, Even(1, 1) with { DebugUv = debugUv }, Vector3.One));
  }

  /// <summary>
  /// The more damage, the less light, and never less than the limit nor more than all. Wear makes the light yellower.
  /// </summary>
  [Fact]
  public void Through_MoreDamage_IsDarker()
  {
    foreach ((WearSet? wear, string corruption) in new[] { (TestCatalogs.Wear(TestCatalogs.ClothWear), WearSets.Meat.Name), (TestCatalogs.Wear(TestCatalogs.CeramicWear), WearSets.Veins.Name) })
    {
      // Arrange
      ShadeMaterial shade = Shade with { Wear = wear };
      foreach (Func<float, LevelWear> damage in new Func<float, LevelWear>[] { amount => Even(amount, 0), amount => Even(0, amount, corruption), amount => Even(amount, amount, corruption) })
      {
        // Act
        Color3[] steps = [.. Enumerable.Range(0, 11).Select(i => ShadeLight.Through(shade, damage(i / 10.0f), Vector3.One))];

        // Assert
        for (int i = 1; i < steps.Length; i++) Assert.True(Brightness(steps[i]) <= Brightness(steps[i - 1]) + 1e-5f, $"Step {i} is brighter: {steps[i - 1]}, {steps[i]}.");
        Assert.InRange(Brightness(steps[^1]), ShadeLight.LeastBrightness - 1e-4f, 0.75f);
        Assert.All(steps, step => Assert.All(new[] { step.R, step.G, step.B }, share => Assert.InRange(share, 0.0f, 1.0f)));
      }
      Color3 worn = ShadeLight.Through(shade, Even(0.7f, 0), Vector3.One);
      Assert.True(worn.R > worn.B, $"The light isn't yellower: {worn}.");
    }
  }

  /// <summary>
  /// The calculation agrees with the damage of single pixels, as the shader has it, averaged over all values that the masks can have.
  /// </summary>
  /// <param name="strength">Strength of the wear.</param>
  [Theory]
  [InlineData(0.2f)]
  [InlineData(0.5f)]
  [InlineData(1.0f)]
  public void Through_IsAverageOfPixels(float strength)
  {
    // Arrange: What the shader does for red, without marks and without the limit, which isn't reached here.
    WearSet set = TestCatalogs.Wear(TestCatalogs.ClothWear);
    float clean = Linear(Shade.Color).R, total = 0.0f;
    const int steps = 200;
    for (int i = 0; i < steps; i++)
    for (int j = 0; j < steps; j++)
    {
      float lostOrder = (i + 0.5f) / steps, order = (j + 0.5f) / steps;
      float color = clean * MathUtil.Lerp(1.0f, Linear(set.AgeTint).R, strength * (0.5f + 0.5f * order));
      float level = MathF.Max(strength - set.DepositStart, 0) / (1 - set.DepositStart) * set.DepositShare;
      color = MathUtil.Lerp(color, Linear(set.DepositColor).R, MathUtil.SmoothStep((level - order) / set.DepositSoftness) * set.DepositOpacity);
      if (lostOrder < MathF.Max(strength - set.LossStart, 0) / (1 - set.LossStart) * set.LossShare) color = Linear(set.BeneathColor).R;
      total += MathF.Min(color / clean, 1.0f);
    }

    // Act
    Color3 through = ShadeLight.Through(Shade, Even(strength, 0), Vector3.One);

    // Assert
    Assert.Equal(total / (steps * steps), through.R, 0.02f);

    static Color3 Linear(Color color) => color.ToColor3().ToLinear();
  }

  /// <summary>
  /// What is lost darkens the light only as far as it has the color of the image: not at all when it has that of the surface.
  /// </summary>
  [Fact]
  public void Through_OwnColor_KeepsLight()
  {
    // Arrange: A surface that only loses something, down to something darker.
    WearSet set = new("test", 1.0f) { BeneathColor = new Color(20, 20, 20), LossShare = 0.5f };
    Color3 With(float ownColor) => ShadeLight.Through(Shade with { Wear = set with { OwnColor = ownColor } }, Even(1, 0), Vector3.One);

    // Act
    Color3 none = With(0.0f), half = With(0.5f), all = With(1.0f);

    // Assert
    Assert.True(Brightness(none) < Brightness(half) && Brightness(half) < Brightness(all), $"{none}, {half}, {all}");
    Assert.Equal(1.0f, all.R, 1e-4f);
    Assert.Equal(1.0f, all.G, 1e-4f);
    Assert.Equal(1.0f, all.B, 1e-4f);
  }

  /// <summary>
  /// With unevenness lamps differ from each other, one stays the same, and on average the damage is as strong as without.
  /// </summary>
  [Fact]
  public void StrengthAt_Uneven_DiffersFromPlaceToPlace()
  {
    // Arrange
    LevelWear wear = Even(0.5f, 0.3f) with { Unevenness = 1.0f };
    Vector3[] places = [.. Enumerable.Range(0, 8000).Select(i => new Vector3(i % 20 * 3.1f - 30, i / 20 % 20 * 3.3f - 30, i / 400 * 3.7f - 30))];

    // Act
    Vector2[] strengths = [.. places.Select(place => ShadeLight.StrengthAt(wear, place))];

    // Assert
    Assert.All(strengths, strength => Assert.InRange(strength.X, 0.0f, 1.0f));
    Assert.All(strengths, strength => Assert.InRange(strength.Y, 0.0f, 0.6f));
    Assert.Equal(0.5f, strengths.Average(strength => strength.X), 0.03f);
    Assert.Equal(0.3f, strengths.Average(strength => strength.Y), 0.03f);
    Assert.True(strengths.Max(strength => strength.X) - strengths.Min(strength => strength.X) > 0.7f);
    Assert.Equal(strengths[7], ShadeLight.StrengthAt(wear, places[7]));
    Assert.Equal(new Vector2(0.5f, 0.3f), ShadeLight.StrengthAt(wear with { Unevenness = 0.0f }, places[7]));
  }
}
