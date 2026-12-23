using System;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace LostInLimbo.LevelEditor.Extra.Screenshot;

/// <summary>
/// Turns drawn frames into PNG files. Needs no graphics device; any thread.
/// </summary>
public static class ScreenshotPng
{
  /// <summary>PNG compression: any level gives the same picture, a high one takes long for little.</summary>
  private const int CompressionLevel = 4;

  /// <summary>
  /// Encodes a frame, made smaller if it is wider than allowed. It is never enlarged.
  /// </summary>
  /// <param name="frame">Frame.</param>
  /// <param name="maxWidth">Largest width of the picture, in pixels; the height follows.</param>
  /// <returns>PNG file.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="frame"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxWidth"/> is not positive.</exception>
  /// <exception cref="InvalidOperationException">The picture could not be made.</exception>
  public static byte[] Encode(FramePixels frame, int maxWidth)
  {
    ArgumentNullException.ThrowIfNull(frame);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWidth);

    // Opaque: the frame's alpha holds leftovers and would make parts of the picture transparent.
    SKColorType colorType = frame.Order == EnPixelOrder.Bgra ? SKColorType.Bgra8888 : SKColorType.Rgba8888;
    var info = new SKImageInfo(frame.Width, frame.Height, colorType, SKAlphaType.Opaque);
    GCHandle pinned = GCHandle.Alloc(frame.Pixels, GCHandleType.Pinned);
    try
    {
      using var source = new SKPixmap(info, pinned.AddrOfPinnedObject(), frame.RowBytes);
      if (frame.Width <= maxWidth) return Encode(source);

      int height = Math.Max(1, (int)Math.Round((double)frame.Height * maxWidth / frame.Width));
      using var smaller = new SKBitmap(info.WithSize(maxWidth, height));
      using SKPixmap target = smaller.PeekPixels();
      // Mipmaps: without them pixels would be left out, and thin lines and text with them.
      if (!source.ScalePixels(target, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)))
        throw new InvalidOperationException("The picture could not be scaled.");
      return Encode(target);
    }
    finally
    {
      pinned.Free();
    }
  }

  /// <summary>
  /// Encodes pixels.
  /// </summary>
  /// <param name="pixels">Pixels.</param>
  /// <returns>PNG file.</returns>
  /// <exception cref="InvalidOperationException">The picture could not be encoded.</exception>
  private static byte[] Encode(SKPixmap pixels)
  {
    using SKData data = pixels.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.Sub, CompressionLevel))
      ?? throw new InvalidOperationException("The picture could not be encoded.");
    return data.ToArray();
  }
}
