using LostInLimbo.LevelEditor.Extra.Screenshot;
using SkiaSharp;

namespace LostInLimbo.LevelEditor.Tests.Extra.Screenshot;

/// <summary>
/// Headless tests for <see cref="ScreenshotPng"/>; the pictures are decoded again.
/// </summary>
public sealed class ScreenshotPngTests
{
  /// <summary>Bytes per pixel.</summary>
  private const int PixelBytes = 4;

  /// <summary>
  /// Creates a frame.
  /// </summary>
  /// <param name="width">Width.</param>
  /// <param name="height">Height.</param>
  /// <param name="order">Channel order.</param>
  /// <param name="padding">Unused bytes at the end of each row.</param>
  /// <param name="color">Color of a pixel; its alpha is stored too.</param>
  /// <returns>Frame.</returns>
  private static FramePixels Frame(int width, int height, EnPixelOrder order, int padding, Func<int, int, SKColor> color)
  {
    int rowBytes = width * PixelBytes + padding;
    var pixels = new byte[rowBytes * height];
    Array.Fill(pixels, (byte)0x77);
    for (int y = 0; y < height; y++)
    {
      for (int x = 0; x < width; x++)
      {
        SKColor c = color(x, y);
        byte[] bytes = order == EnPixelOrder.Rgba ? [c.Red, c.Green, c.Blue, c.Alpha] : [c.Blue, c.Green, c.Red, c.Alpha];
        bytes.CopyTo(pixels, y * rowBytes + x * PixelBytes);
      }
    }
    return new FramePixels(width, height, rowBytes, order, pixels);
  }

  /// <summary>
  /// Colors arrive unchanged from both channel orders and past padded rows, and the picture is opaque whatever the alpha.
  /// </summary>
  [Theory]
  [InlineData(EnPixelOrder.Rgba, 0)]
  [InlineData(EnPixelOrder.Bgra, 0)]
  [InlineData(EnPixelOrder.Rgba, 12)]
  public void Encode_KeepsColorsAndIgnoresAlpha(EnPixelOrder order, int padding)
  {
    // Arrange: Every pixel another color; alpha holds leftovers, zero included.
    static SKColor Color(int x, int y) => new((byte)(x * 50), (byte)(y * 80), 200, (byte)(x * y * 20));
    FramePixels frame = Frame(5, 3, order, padding, Color);

    // Act
    using SKBitmap picture = SKBitmap.Decode(ScreenshotPng.Encode(frame, maxWidth: 5));

    // Assert: Every pixel has its color, with full alpha.
    Assert.Equal((5, 3), (picture.Width, picture.Height));
    for (int y = 0; y < 3; y++)
    {
      for (int x = 0; x < 5; x++) Assert.Equal(Color(x, y).WithAlpha(255), picture.GetPixel(x, y));
    }
  }

  /// <summary>
  /// A picture wider than the limit is made smaller in proportion, at least 1 pixel high; a narrower one keeps its size.
  /// </summary>
  [Theory]
  [InlineData(1920, 1080, 1600, 1600, 900)]
  [InlineData(1920, 1080, 1920, 1920, 1080)]
  [InlineData(800, 600, 1600, 800, 600)]
  [InlineData(1000, 1, 100, 100, 1)]
  public void Encode_OnlyMakesSmaller(int width, int height, int maxWidth, int expectedWidth, int expectedHeight)
  {
    // Act
    using SKBitmap picture = SKBitmap.Decode(ScreenshotPng.Encode(Frame(width, height, EnPixelOrder.Rgba, 0, (_, _) => SKColors.Teal), maxWidth));

    // Assert: Expected size, color kept.
    Assert.Equal((expectedWidth, expectedHeight), (picture.Width, picture.Height));
    Assert.Equal(SKColors.Teal, picture.GetPixel(expectedWidth / 2, expectedHeight / 2));
  }

  /// <summary>
  /// Making a picture smaller mixes neighboring pixels, or thin lines would vanish.
  /// </summary>
  [Fact]
  public void Encode_Smaller_MixesPixels()
  {
    // Arrange: Black and white columns; leaving pixels out would keep pure colors.
    FramePixels frame = Frame(64, 8, EnPixelOrder.Rgba, 0, (x, _) => x % 2 == 0 ? SKColors.Black : SKColors.White);

    // Act
    using SKBitmap picture = SKBitmap.Decode(ScreenshotPng.Encode(frame, maxWidth: 16));

    // Assert: A gray.
    Assert.InRange(picture.GetPixel(8, 1).Red, 100, 160);
  }
}
