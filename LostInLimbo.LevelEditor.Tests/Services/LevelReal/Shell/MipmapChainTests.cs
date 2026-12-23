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
  /// A plain image keeps its color and opacity on every level.
  /// </summary>
  [Fact]
  public void Create_PlainImage_KeepsItsColour()
  {
    // Arrange: Dark, middle and light channels, half opaque.
    var color = new Color(3, 130, 251, 128);
    var pixels = new Color[16 * 16];
    Array.Fill(pixels, color);

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(16, 16, pixels), EnImageKind.Color);

    // Assert: The same color everywhere.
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
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(8, 8, pixels), EnImageKind.Color);

    // Assert: Gray with half the light of white.
    var grey = new Color(HalfLight, HalfLight, HalfLight, byte.MaxValue);
    Assert.All(levels.Skip(1), level => Assert.All(level.Pixels, pixel => Assert.Equal(grey, pixel)));
  }

  /// <summary>
  /// Plain numbers are averaged as stored: half of 255 is 128, not the value for half the light.
  /// </summary>
  [Fact]
  public void Create_CheckerboardOfNumbers_AveragesStoredValues()
  {
    // Arrange
    Color[] pixels = Enumerable.Range(0, 4 * 4).Select(index => (index % 4 + index / 4) % 2 == 0 ? Color.Black : Color.White).ToArray();

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(4, 4, pixels), EnImageKind.Data);

    // Assert: The middle of the stored values.
    Assert.All(levels.Skip(1), level => Assert.All(level.Pixels, pixel => Assert.Equal(new Color(128, 128, 128, 255), pixel)));
  }

  /// <summary>
  /// Slopes that face each other average to a flat surface, and the average keeps length 1.
  /// </summary>
  [Fact]
  public void Create_OpposingNormals_BecomeFlat()
  {
    // Arrange: 60° to the right and 60° to the left, so that the plain average would be only half as long.
    Color right = Stored(0.866f, 0.0f, 0.5f), left = Stored(-0.866f, 0.0f, 0.5f);

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(2, 2, [right, left, right, left]), EnImageKind.Normal);

    // Assert: Straight out of the surface.
    AssertNormal(new Vector3(0, 0, 1), levels[1].Pixels[0]);
  }

  /// <summary>
  /// Two flat pixels and two that face upward average to the direction halfway between, not to a shorter vector.
  /// </summary>
  [Fact]
  public void Create_MixedNormals_KeepLengthOne()
  {
    // Arrange: Green is up.
    Color flat = Stored(0, 0, 1), up = Stored(0, 1, 0);

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(2, 2, [flat, up, up, flat]), EnImageKind.Normal);

    // Assert: Halfway between, with length 1.
    AssertNormal(new Vector3(0, 0.7071f, 0.7071f), levels[1].Pixels[0]);
  }

  /// <summary>
  /// Normals that cancel each other have no direction; the surface then counts as flat.
  /// </summary>
  [Fact]
  public void Create_CancellingNormals_BecomeFlat()
  {
    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(
      new MipmapLevel(2, 2, [Stored(1, 0, 0), Stored(-1, 0, 0), Stored(0, 1, 0), Stored(0, -1, 0)]), EnImageKind.Normal);

    // Assert: Straight out of the surface.
    AssertNormal(new Vector3(0, 0, 1), levels[1].Pixels[0]);
  }

  /// <summary>
  /// An unknown kind of image is refused.
  /// </summary>
  [Fact]
  public void Create_UnknownKind_Throws()
    => Assert.Throws<ArgumentOutOfRangeException>(() => MipmapChain.Create(new MipmapLevel(1, 1, new Color[1]), (EnImageKind)99));

  /// <summary>Stores a normal as a pixel.</summary>
  private static Color Stored(float x, float y, float z) =>
    new((byte)MathF.Round(127.5f + 127.5f * x), (byte)MathF.Round(127.5f + 127.5f * y), (byte)MathF.Round(127.5f + 127.5f * z));

  /// <summary>Asserts that a pixel holds a normal, up to rounding.</summary>
  private static void AssertNormal(Vector3 expected, Color pixel)
  {
    Vector3 actual = new Vector3(pixel.R, pixel.G, pixel.B) / 127.5f - Vector3.One;
    Assert.True((expected - actual).Length() < 0.02f, $"Expected {expected}, got {actual}.");
  }

  /// <summary>
  /// Every pixel comes from the four pixels it covers, for each channel on its own, and the first level is the image itself.
  /// </summary>
  [Fact]
  public void Create_FourSpots_StayInTheirCorners()
  {
    // Arrange: Four corners of 2 × 2 pixels, each in one plain color.
    Color[] corners = [Color.Red, Color.Lime, Color.Blue, Color.White];
    Color[] pixels = Enumerable.Range(0, 4 * 4).Select(index => corners[index / 8 * 2 + index % 4 / 2]).ToArray();

    // Act
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(4, 4, pixels), EnImageKind.Color);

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
    IReadOnlyList<MipmapLevel> levels = MipmapChain.Create(new MipmapLevel(8, 2, new Color[16]), EnImageKind.Color);

    // Assert: Each level half as large, with all its pixels; a single pixel has one level.
    Assert.Equal([(8, 2), (4, 1), (2, 1), (1, 1)], levels.Select(level => (level.Width, level.Height)));
    Assert.All(levels, level => Assert.Equal(level.Width * level.Height, level.Pixels.Length));
    Assert.Single(MipmapChain.Create(new MipmapLevel(1, 1, new Color[1]), EnImageKind.Color));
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
    => Assert.Throws<ArgumentException>(() => MipmapChain.Create(new MipmapLevel(width, height, new Color[pixelCount]), EnImageKind.Color));
}
