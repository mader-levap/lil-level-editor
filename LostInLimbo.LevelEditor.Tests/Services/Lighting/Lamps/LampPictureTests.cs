using LostInLimbo.LevelEditor.Services.Lighting.Lamps;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Lamps;

/// <summary>
/// Tests for <see cref="LampPicture"/>.
/// </summary>
public sealed class LampPictureTests
{
  /// <summary>
  /// Makes an image.
  /// </summary>
  /// <param name="color">Stored red, green and blue for a row and a column.</param>
  /// <param name="open">Share of the light that doesn't get through the shade, 0 to 255.</param>
  /// <returns>Pixels.</returns>
  private static byte[] Image(Func<int, int, (byte Red, byte Green, byte Blue)> color, byte open = byte.MaxValue)
  {
    var pixels = new byte[LampPicture.Width * LampPicture.Height * LampPicture.Channels];
    for (int row = 0; row < LampPicture.Height; row++)
      for (int column = 0; column < LampPicture.Width; column++)
      {
        (pixels[At(row, column)], pixels[At(row, column) + 1], pixels[At(row, column) + 2]) = color(row, column);
        pixels[At(row, column) + 3] = open;
      }
    return pixels;
  }

  /// <summary>Where a pixel starts.</summary>
  private static int At(int row, int column) => (row * LampPicture.Width + column) * LampPicture.Channels;

  /// <summary>
  /// Whatever gray an even image has, the lamp shines as without a picture.
  /// </summary>
  /// <param name="gray">Stored value of all pixels.</param>
  [Theory]
  [InlineData(1)]
  [InlineData(100)]
  [InlineData(255)]
  public void FromImage_EvenGray_ChangesNothing(byte gray)
  {
    // Act
    LampPicture picture = LampPicture.FromImage(Image((_, _) => (gray, gray, gray)))!;

    // Assert
    Assert.Equal(LampPicture.Width * LampPicture.Height * LampPicture.Channels, picture.Values.Count);
    Assert.All(picture.Values, value => Assert.Equal(1.0, (double)value, 0.002));
  }

  /// <summary>
  /// The total light stays the same: a lamp with a dark upper half is twice as bright below. Rows near straight down cover less of the
  /// surroundings than those at the side.
  /// </summary>
  [Fact]
  public void FromImage_PartlyDark_KeepsTotalLight()
  {
    // Act
    LampPicture half = LampPicture.FromImage(Image((row, _) => row < LampPicture.Height / 2 ? ((byte)255, (byte)255, (byte)255) : ((byte)0, (byte)0, (byte)0)))!;
    // A cone of 60 degrees around straight down covers a quarter of all directions.
    LampPicture cone = LampPicture.FromImage(Image((row, _) => (row + 0.5) / LampPicture.Height < 1.0 / 3.0 ? ((byte)255, (byte)255, (byte)255) : ((byte)0, (byte)0, (byte)0)))!;

    // Assert
    Assert.Equal(2.0, (double)half.Values[At(0, 0)], 0.01);
    Assert.Equal(0.0, (double)half.Values[At(LampPicture.Height - 1, 0)]);
    Assert.Equal(4.0, (double)cone.Values[At(0, 0)], 0.05);
  }

  /// <summary>
  /// Colors stay, as light instead of stored values, and are as bright together as white.
  /// </summary>
  [Fact]
  public void FromImage_Color_IsLinearAndAsBrightAsWhite()
  {
    // Act: 188 is stored for half of the light.
    LampPicture picture = LampPicture.FromImage(Image((_, _) => (255, 188, 0)))!;

    // Assert
    double red = (double)picture.Values[0], green = (double)picture.Values[1], blue = (double)picture.Values[2];
    Assert.Equal(0.5, green / red, 0.01);
    Assert.Equal(0.0, blue);
    Assert.Equal(1.0, 0.2126 * red + 0.7152 * green + 0.0722 * blue, 0.002);
    Assert.Equal(1.0, (double)picture.Values[3]);
  }

  /// <summary>
  /// The share that comes out of the open ends is a plain number, and doesn't change the light.
  /// </summary>
  [Fact]
  public void FromImage_OpenShare_IsKept()
  {
    // Act
    LampPicture picture = LampPicture.FromImage(Image((_, _) => (100, 100, 100), open: 51))!;

    // Assert
    Assert.Equal(1.0, (double)picture.Values[0], 0.002);
    Assert.Equal(0.2, (double)picture.Values[3], 0.001);
  }

  /// <summary>
  /// An image that stores blue first gives the same light as one that stores red first.
  /// </summary>
  [Fact]
  public void FromImage_BlueFirst_IsTheSame()
  {
    // Arrange
    byte[] redFirst = Image((row, column) => ((byte)(row % 200), (byte)(column % 250), 40), open: 90);
    byte[] blueFirst = Image((row, column) => (40, (byte)(column % 250), (byte)(row % 200)), open: 90);

    // Act + Assert
    Assert.Equal(LampPicture.FromImage(redFirst)!.Values, LampPicture.FromImage(blueFirst, isBlueFirst: true)!.Values);
  }

  /// <summary>
  /// A black image can't be a light, and an image of another size is refused.
  /// </summary>
  [Fact]
  public void FromImage_Unusable_GivesNone()
  {
    // Act + Assert
    Assert.Null(LampPicture.FromImage(Image((_, _) => (0, 0, 0))));
    Assert.Throws<ArgumentException>(() => LampPicture.FromImage(new byte[LampPicture.Channels]));
  }
}
