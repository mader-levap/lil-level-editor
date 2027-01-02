using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;

/// <summary>
/// Tests for <see cref="LampComponent"/>.
/// </summary>
public sealed class LampComponentTests
{
  /// <summary>A worn level, the same everywhere.</summary>
  private static readonly LevelWear Worn = LevelWear.None with { Wear = 0.8f, Unevenness = 0.0f };

  /// <summary>Its shade.</summary>
  private static readonly ShadeMaterial Shade = new(new Color(221, 191, 140), TestCatalogs.Wear(TestCatalogs.ClothWear));

  /// <summary>Makes a lamp.</summary>
  /// <param name="material">What its light shines through.</param>
  /// <param name="picture">Picture of its light.</param>
  private static LampComponent Make(ShadeMaterial? material, LampShade? picture = null)
  {
    var data = new LightData(new Vector3(1, 2, 3), new Color(255, 226, 184), 4.0f, 3.0f, null, true);
    return LampComponent.Create("Lamp", PlaceholderRealizer.CreateLight("Light", data, picture), material, new Vector3(1, 2.5f, 3), Quaternion.RotationY(1.0f))
      .Get<LampComponent>();
  }

  /// <summary>Color of the light, sRGB.</summary>
  private static Color3 ColorOf(LampComponent lamp) => ((IColorLight)lamp.Light!.Type).ComputeColor(Stride.Graphics.ColorSpace.Gamma, 1.0f);

  /// <summary>
  /// The light is a child of the lamp and stays where it was.
  /// </summary>
  [Fact]
  public void Create_KeepsLightInPlace()
  {
    // Act
    LampComponent lamp = Make(Shade);

    // Assert
    Entity light = Assert.Single(lamp.Entity.GetChildren());
    Assert.Same(lamp.Light, light.Get<LightComponent>());
    light.Transform.UpdateWorldMatrix();
    Assert.True(Vector3.Distance(new Vector3(1, 2, 3), light.Transform.WorldMatrix.TranslationVector) < 1e-5f);
    Assert.Equal(new Vector3(1, 2.5f, 3), lamp.Entity.Transform.Position);
    Assert.Throws<ArgumentException>(() => LampComponent.Create("Lamp", new Entity("No light"), null, Vector3.Zero, Quaternion.Identity));
  }

  /// <summary>
  /// A lamp without a picture gets darker as a whole with its shade, and is as before once the damage is gone.
  /// </summary>
  [Fact]
  public void ShowDamage_NoPicture_DimsTheLight()
  {
    // Arrange
    LampComponent lamp = Make(Shade);
    Color3 clean = ColorOf(lamp);

    // Act
    lamp.ShowDamage(Worn);

    // Assert: As light, not as stored values.
    Color3 worn = ColorOf(lamp), through = ShadeLight.Through(Shade, Worn, Vector3.Zero);
    Assert.Equal(through, lamp.Through);
    Assert.True(through.G < 0.9f);
    Assert.Equal(clean.ToLinear().G * through.G, worn.ToLinear().G, 1e-3f);
    Assert.Equal(3.0f, lamp.Light!.Intensity);

    // Act + Assert
    lamp.ShowDamage(LevelWear.None);
    Assert.Equal(clean.G, ColorOf(lamp).G, 1e-4f);
  }

  /// <summary>
  /// With a picture only the light through the shade gets darker, which the shader does. All lamps share the picture, so it stays as it is.
  /// </summary>
  [Fact]
  public void ShowDamage_Picture_TintsOnlyTheShade()
  {
    // Arrange
    var pixels = new byte[LampPicture.Width * LampPicture.Height * LampPicture.Channels];
    Array.Fill(pixels, byte.MaxValue);
    var shade = new LampShade(LampPicture.FromImage(pixels)!, -Vector3.UnitY, Vector3.UnitX);
    LampComponent lamp = Make(Shade, shade);
    Color3 clean = ColorOf(lamp);

    // Act
    lamp.ShowDamage(Worn);

    // Assert
    LampShade shown = LampShades.Of(lamp.Light!.Type)!;
    Assert.Equal(shade with { Tint = lamp.Through }, shown);
    Assert.NotEqual(new Color3(1.0f), shown.Tint);
    Assert.Equal(clean, ColorOf(lamp));
  }

  /// <summary>
  /// A lamp drawn without damage keeps its light.
  /// </summary>
  [Fact]
  public void ShowDamage_NoShade_ChangesNothing()
  {
    // Arrange
    LampComponent lamp = Make(null);
    Color3 clean = ColorOf(lamp);

    // Act
    lamp.ShowDamage(Worn);

    // Assert
    Assert.Equal(clean, ColorOf(lamp));
  }
}
