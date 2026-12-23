using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="MipmapChain"/>.
/// </summary>
public sealed class MipmapChainTests
{
  /// <summary>Stored value of half the light of white: not 128, since stored values aren't proportional to light.</summary>
  private const byte HalfLight = 188;

  /// <summary>
  /// A plain image keeps its colour and opacity on every level.
  /// </summary>
  [Fact]
  public void Create_PlainImage_KeepsItsColour()
  {
    // Arrange: Dark, middle and light channels, half opaque.
    var color = new Color(3, 130, 251, 128);
    var pixels = new Color[16 * 16];
    Array.Fill(pixels, color);

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(16, 16, pixels));

    // Assert
    Assert.All(levels, level => Assert.All(level.Pixels, pixel => Assert.Equal(color, pixel)));
  }

  /// <summary>
  /// A black and white checkerboard has half the light of white on every smaller level.
  /// </summary>
  [Fact]
  public void Create_Checkerboard_AveragesLight()
  {
    // Arrange
    Color[] pixels = Enumerable.Range(0, 8 * 8).Select(index => (index % 8 + index / 8) % 2 == 0 ? Color.Black : Color.White).ToArray();

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(8, 8, pixels));

    // Assert
    var grey = new Color(HalfLight, HalfLight, HalfLight, byte.MaxValue);
    Assert.All(levels.Skip(1), level => Assert.All(level.Pixels, pixel => Assert.Equal(grey, pixel)));
  }

  /// <summary>
  /// Every pixel comes from the four pixels it covers, for each channel on its own, and the first level is the image itself.
  /// </summary>
  [Fact]
  public void Create_FourSpots_StayInTheirCorners()
  {
    // Arrange: Four corners of 2 × 2 pixels, each in one plain colour.
    Color[] corners = [Color.Red, Color.Lime, Color.Blue, Color.White];
    Color[] pixels = Enumerable.Range(0, 4 * 4).Select(index => corners[index / 8 * 2 + index % 4 / 2]).ToArray();

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(4, 4, pixels));

    // Assert: Unchanged, then one pixel per corner, then half the light of white (two of four pixels light each channel).
    Assert.Same(pixels, levels[0].Pixels);
    Assert.Equal(corners, levels[1].Pixels);
    Assert.Equal([new Color(HalfLight, HalfLight, HalfLight, byte.MaxValue)], levels[2].Pixels);
  }

  /// <summary>
  /// The levels halve both sides down to 1 × 1; the shorter side of an oblong image stays 1 from there on.
  /// </summary>
  [Fact]
  public void Create_HasAllLevelsDownToOnePixel()
  {
    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(8, 2, new Color[16]));

    // Assert
    Assert.Equal([(8, 2), (4, 1), (2, 1), (1, 1)], levels.Select(level => (level.Width, level.Height)));
    Assert.All(levels, level => Assert.Equal(level.Width * level.Height, level.Pixels.Length));
    Assert.Single(MipmapChain.Create(new MipmapLevel(1, 1, new Color[1])));
  }

  /// <summary>
  /// Sides that aren't powers of two, and a pixel count that doesn't fit them, are refused.
  /// </summary>
  [Theory]
  [InlineData(6, 8, 48)]
  [InlineData(8, 6, 48)]
  [InlineData(0, 8, 0)]
  [InlineData(-8, 8, 64)]
  [InlineData(8, 8, 63)]
  public void Create_BadSize_Throws(int width, int height, int pixelCount)
    => Assert.Throws<ArgumentException>(() => MipmapChain.Create(new MipmapLevel(width, height, new Color[pixelCount])));
}
