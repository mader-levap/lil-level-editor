using System;
using System.IO;
using System.Runtime.InteropServices;
using Stride.Core.Mathematics;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY spike code: loads a PNG straight from disk into an sRGB texture with mipmaps made here.
/// </summary>
/// <remarks>Mipmaps are averaged in linear colour; averaging the stored sRGB values would darken far surfaces.</remarks>
internal static class SpikeTextures
{
  /// <summary>Bytes per pixel of the created textures.</summary>
  private const int PixelBytes = 4;

  /// <summary>
  /// Loads a PNG file. Width and height must be powers of two.
  /// </summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="path">PNG file.</param>
  /// <param name="withMipmaps">Whether to add mipmaps down to 1 × 1.</param>
  /// <returns>Texture; the caller disposes it.</returns>
  public static Texture Load(GraphicsDevice device, string path, bool withMipmaps)
  {
    Color[] pixels = Read(path, out int width, out int height);
    return Create(device, pixels, width, height, withMipmaps);
  }

  /// <summary>
  /// Creates a small texture filled with the average colour (in linear colour) of a PNG file.
  /// </summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="path">PNG file.</param>
  /// <returns>Texture; the caller disposes it.</returns>
  public static Texture CreateAverage(GraphicsDevice device, string path)
  {
    Color[] pixels = Read(path, out int width, out int height);
    double red = 0.0, green = 0.0, blue = 0.0;
    foreach (Color pixel in pixels)
    {
      red += ToLinear[pixel.R];
      green += ToLinear[pixel.G];
      blue += ToLinear[pixel.B];
    }
    var average = new Color(ToByte((float)(red / pixels.Length)), ToByte((float)(green / pixels.Length)), ToByte((float)(blue / pixels.Length)), byte.MaxValue);
    var filled = new Color[4 * 4];
    Array.Fill(filled, average);
    return Create(device, filled, 4, 4, withMipmaps: true);
  }

  /// <summary>
  /// Reads the pixels of a PNG file.
  /// </summary>
  /// <param name="path">PNG file.</param>
  /// <param name="width">Receives the width.</param>
  /// <param name="height">Receives the height.</param>
  /// <returns>Pixels in sRGB, row by row from the top.</returns>
  private static Color[] Read(string path, out int width, out int height)
  {
    using FileStream stream = File.OpenRead(path);
    using Image image = Image.Load(stream, loadAsSRGB: true);
    PixelBuffer buffer = image.PixelBuffer[0];
    bool isBgra = buffer.Format is PixelFormat.B8G8R8A8_UNorm or PixelFormat.B8G8R8A8_UNorm_SRgb;
    if (!isBgra && buffer.Format is not (PixelFormat.R8G8B8A8_UNorm or PixelFormat.R8G8B8A8_UNorm_SRgb))
      throw new InvalidDataException($"Unexpected pixel format {buffer.Format} in {path}.");

    Color[] pixels = buffer.GetPixels<Color>();
    if (isBgra)
      for (int index = 0; index < pixels.Length; index++)
        pixels[index] = new Color(pixels[index].B, pixels[index].G, pixels[index].R, pixels[index].A);
    width = buffer.Width;
    height = buffer.Height;
    return pixels;
  }

  /// <summary>
  /// Creates an sRGB texture from pixels, with mipmaps if wanted.
  /// </summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="pixels">Pixels in sRGB, row by row from the top.</param>
  /// <param name="width">Width in pixels, a power of two.</param>
  /// <param name="height">Height in pixels, a power of two.</param>
  /// <param name="withMipmaps">Whether to add mipmaps down to 1 × 1.</param>
  /// <returns>Texture; the caller disposes it.</returns>
  public static Texture Create(GraphicsDevice device, Color[] pixels, int width, int height, bool withMipmaps)
  {
    if (!MathUtil.IsPow2(width) || !MathUtil.IsPow2(height)) throw new ArgumentException("Size must be a power of two.");
    int levels = withMipmaps ? Texture.CountMipLevels(width, height, MipMapCount.Auto) : 1;
    var handles = new GCHandle[levels];
    var boxes = new DataBox[levels];
    try
    {
      Color[] level = pixels;
      int levelWidth = width, levelHeight = height;
      for (int index = 0; index < levels; index++)
      {
        if (index > 0) level = Halve(level, ref levelWidth, ref levelHeight);
        handles[index] = GCHandle.Alloc(level, GCHandleType.Pinned);
        boxes[index] = new DataBox(handles[index].AddrOfPinnedObject(), levelWidth * PixelBytes, level.Length * PixelBytes);
      }
      return Texture.New2D(device, width, height, levels, PixelFormat.R8G8B8A8_UNorm_SRgb, boxes, TextureFlags.ShaderResource, 1,
        GraphicsResourceUsage.Immutable);
    }
    finally
    {
      foreach (GCHandle handle in handles)
        if (handle.IsAllocated) handle.Free();
    }
  }

  /// <summary>
  /// Averages 2 × 2 pixels into one, in linear colour.
  /// </summary>
  /// <param name="source">Pixels in sRGB.</param>
  /// <param name="width">Width of the source; receives the width of the result.</param>
  /// <param name="height">Height of the source; receives the height of the result.</param>
  /// <returns>Pixels in sRGB of the next smaller level.</returns>
  private static Color[] Halve(Color[] source, ref int width, ref int height)
  {
    int newWidth = Math.Max(1, width / 2), newHeight = Math.Max(1, height / 2);
    var result = new Color[newWidth * newHeight];
    for (int y = 0; y < newHeight; y++)
    {
      for (int x = 0; x < newWidth; x++)
      {
        int x0 = Math.Min(2 * x, width - 1), x1 = Math.Min(2 * x + 1, width - 1);
        int y0 = Math.Min(2 * y, height - 1) * width, y1 = Math.Min(2 * y + 1, height - 1) * width;
        Color a = source[y0 + x0], b = source[y0 + x1], c = source[y1 + x0], d = source[y1 + x1];
        result[y * newWidth + x] = new Color(Average(a.R, b.R, c.R, d.R), Average(a.G, b.G, c.G, d.G), Average(a.B, b.B, c.B, d.B),
          (byte)((a.A + b.A + c.A + d.A + 2) / 4));
      }
    }
    width = newWidth;
    height = newHeight;
    return result;
  }

  /// <summary>
  /// Averages four sRGB channel values in linear colour.
  /// </summary>
  /// <param name="a">First value.</param>
  /// <param name="b">Second value.</param>
  /// <param name="c">Third value.</param>
  /// <param name="d">Fourth value.</param>
  /// <returns>Average as sRGB.</returns>
  private static byte Average(byte a, byte b, byte c, byte d) => ToByte((ToLinear[a] + ToLinear[b] + ToLinear[c] + ToLinear[d]) / 4.0f);

  /// <summary>
  /// Turns a linear value into an sRGB byte.
  /// </summary>
  /// <param name="linear">Linear value, 0 to 1.</param>
  /// <returns>sRGB value.</returns>
  private static byte ToByte(float linear) =>
    (byte)MathF.Round(MathUtil.Clamp(MathUtil.LinearToSRgb(linear), 0.0f, 1.0f) * byte.MaxValue);

  /// <summary>Linear value of every sRGB byte.</summary>
  private static readonly float[] ToLinear = CreateToLinear();

  /// <summary>
  /// Fills <see cref="ToLinear"/>.
  /// </summary>
  /// <returns>Table of 256 values.</returns>
  private static float[] CreateToLinear()
  {
    var table = new float[byte.MaxValue + 1];
    for (int value = 0; value < table.Length; value++) table[value] = MathUtil.SRgbToLinear(value / (float)byte.MaxValue);
    return table;
  }
}
