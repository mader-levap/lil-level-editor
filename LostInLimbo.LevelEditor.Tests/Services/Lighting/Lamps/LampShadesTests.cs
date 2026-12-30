using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core.Mathematics;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Tests for <see cref="LampShades"/> and how <see cref="LampProfiles"/> uses them, without a texture.
/// </summary>
public sealed class LampShadesTests
{
  /// <summary>Pixels of a white picture.</summary>
  private static readonly byte[] White = MakeWhite();

  /// <summary>
  /// Makes the pixels of a white picture.
  /// </summary>
  /// <returns>Pixels.</returns>
  private static byte[] MakeWhite()
  {
    var pixels = new byte[LampPicture.Width * LampPicture.Height * LampPicture.Channels];
    Array.Fill(pixels, byte.MaxValue);
    return pixels;
  }

  /// <summary>
  /// Makes a lamp with a shade.
  /// </summary>
  /// <param name="picture">Picture of the shade.</param>
  /// <returns>The light.</returns>
  private static LightPoint Lamp(LampPicture picture)
  {
    var light = new LightPoint();
    LampShades.Attach(light, new LampShade(picture, -Vector3.UnitY, Vector3.UnitX));
    return light;
  }

  /// <summary>
  /// Lamps with the same picture share its place. A light without a shade has none.
  /// </summary>
  [Fact]
  public void PlaceOf_SamePicture_IsShared()
  {
    // Arrange
    var shades = new LampShades();
    LampPicture first = LampPicture.FromImage(White)!, second = LampPicture.FromImage(White)!;
    LightPoint lamp = Lamp(first);

    // Act + Assert
    Assert.Equal(0, shades.PlaceOf(lamp, out LampShade? shade));
    Assert.Same(LampShades.Of(lamp), shade);
    Assert.Equal(1, shades.PlaceOf(Lamp(second), out _));
    Assert.Equal(0, shades.PlaceOf(Lamp(first), out _));
    Assert.Equal(LampShades.None, shades.PlaceOf(new LightPoint(), out shade));
    Assert.Null(shade);
  }

  /// <summary>
  /// When there is no room for one more picture, a lamp shines as without a shade; the others keep theirs.
  /// </summary>
  [Fact]
  public void PlaceOf_Full_IsNoneForNewPictures()
  {
    // Arrange
    var shades = new LampShades();
    LightPoint first = Lamp(LampPicture.FromImage(White)!);
    Assert.Equal(0, shades.PlaceOf(first, out _));
    for (int i = 1; i < LampShades.Capacity; i++) Assert.Equal(i, shades.PlaceOf(Lamp(LampPicture.FromImage(White)!), out _));

    // Act + Assert
    Assert.Equal(LampShades.None, shades.PlaceOf(Lamp(LampPicture.FromImage(White)!), out LampShade? shade));
    Assert.Null(shade);
    Assert.Equal(0, shades.PlaceOf(first, out _));
  }

  /// <summary>
  /// Shades are switched off together with profiles. A lamp with only one of them is shaped as well.
  /// </summary>
  [Fact]
  public void PlaceOfShade_OnlyWhileOn()
  {
    // Arrange
    var profiles = new LampProfiles();
    LightPoint shaded = Lamp(LampPicture.FromImage(White)!), profiled = new();
    LampProfiles.Attach(profiled, LampProfile.ForPoint([1, 0]));

    // Act + Assert: On.
    Assert.Equal(0, profiles.PlaceOfShade(shaded, out LampShade? shade));
    Assert.NotNull(shade);
    Assert.True(profiles.IsShaped(shaded));
    Assert.True(profiles.IsShaped(profiled));
    Assert.False(profiles.IsShaped(new LightPoint()));

    // Act + Assert: Off.
    profiles.IsOn = false;
    Assert.Equal(LampShades.None, profiles.PlaceOfShade(shaded, out shade));
    Assert.Null(shade);
    Assert.False(profiles.IsShaped(shaded));
    Assert.False(profiles.IsShaped(profiled));
  }
}
