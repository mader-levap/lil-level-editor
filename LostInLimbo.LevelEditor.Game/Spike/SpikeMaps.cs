using System;
using System.IO;
using System.Runtime.InteropServices;
using Stride.Core.Mathematics;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>TEMPORARY spike code: what the pixels of an image stand for.</summary>
internal enum EnSpikeMap
{
  /// <summary>sRGB colour.</summary>
  Color,

  /// <summary>Plain values.</summary>
  Data,

  /// <summary>Normals; mipmaps are averaged as vectors and normalized.</summary>
  Normal,
}

/// <summary>TEMPORARY spike code: textures with mipmaps averaged by the kind of image.</summary>
internal static class SpikeMaps
{
  /// <summary>Bytes per pixel.</summary>
  private const int PixelBytes = 4;

  /// <summary>Loads a square PNG whose side is a power of two.</summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="path">File.</param>
  /// <param name="kind">Kind of image.</param>
  /// <param name="change">Changes each pixel first; null = none.</param>
  /// <returns>Texture; the caller disposes it.</returns>
  public static Texture Load(GraphicsDevice device, string path, EnSpikeMap kind, Func<Color, Color>? change = null)
  {
    using FileStream stream = File.OpenRead(path);
    using Image image = Image.Load(stream, loadAsSRGB: kind == EnSpikeMap.Color);
    PixelBuffer buffer = image.PixelBuffer[0];
    Color[] pixels = buffer.GetPixels<Color>();
    bool isBgra = buffer.Format is PixelFormat.B8G8R8A8_UNorm or PixelFormat.B8G8R8A8_UNorm_SRgb;
    if (!isBgra && buffer.Format is not (PixelFormat.R8G8B8A8_UNorm or PixelFormat.R8G8B8A8_UNorm_SRgb))
      throw new InvalidDataException($"Unexpected pixel format {buffer.Format} in {path}.");
    for (int index = 0; index < pixels.Length; index++)
    {
      Color pixel = pixels[index];
      if (isBgra) pixel = new Color(pixel.B, pixel.G, pixel.R, pixel.A);
      pixels[index] = change?.Invoke(pixel) ?? pixel;
    }
    return Create(device, pixels, buffer.Width, kind);
  }

  /// <summary>Creates a 4 × 4 texture of one value.</summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="value">Value as stored.</param>
  /// <param name="kind">Kind of image.</param>
  /// <returns>Texture; the caller disposes it.</returns>
  public static Texture Plain(GraphicsDevice device, Color value, EnSpikeMap kind)
  {
    var pixels = new Color[16];
    Array.Fill(pixels, value);
    return Create(device, pixels, 4, kind);
  }

  /// <summary>Creates a texture with all mipmaps.</summary>
  /// <param name="device">Graphics device.</param>
  /// <param name="pixels">Pixels as stored.</param>
  /// <param name="size">Side in pixels.</param>
  /// <param name="kind">Kind of image.</param>
  /// <returns>Texture.</returns>
  private static Texture Create(GraphicsDevice device, Color[] pixels, int size, EnSpikeMap kind)
  {
    int count = BitOperationsLog2(size) + 1;
    var handles = new GCHandle[count];
    var boxes = new DataBox[count];
    try
    {
      for (int index = 0, side = size; index < count; index++, side /= 2)
      {
        if (index > 0) pixels = Halve(pixels, side, kind);
        handles[index] = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        boxes[index] = new DataBox(handles[index].AddrOfPinnedObject(), side * PixelBytes, pixels.Length * PixelBytes);
      }
      PixelFormat format = kind == EnSpikeMap.Color ? PixelFormat.R8G8B8A8_UNorm_SRgb : PixelFormat.R8G8B8A8_UNorm;
      return Texture.New2D(device, size, size, count, format, boxes, TextureFlags.ShaderResource, 1, GraphicsResourceUsage.Immutable);
    }
    finally
    {
      foreach (GCHandle handle in handles)
        if (handle.IsAllocated) handle.Free();
    }
  }

  /// <summary>Exponent of a power of two.</summary>
  /// <param name="size">Power of two.</param>
  /// <returns>Exponent.</returns>
  private static int BitOperationsLog2(int size) => System.Numerics.BitOperations.IsPow2(size)
    ? System.Numerics.BitOperations.Log2((uint)size) : throw new ArgumentException("Size must be a power of two.");

  /// <summary>Averages 2 × 2 pixels into one.</summary>
  /// <param name="source">Pixels of the larger level.</param>
  /// <param name="side">Side of the smaller level.</param>
  /// <param name="kind">Kind of image.</param>
  /// <returns>Pixels of the smaller level.</returns>
  private static Color[] Halve(Color[] source, int side, EnSpikeMap kind)
  {
    var result = new Color[side * side];
    for (int y = 0; y < side; y++)
      for (int x = 0; x < side; x++)
      {
        int at = 2 * y * 2 * side + 2 * x;
        Vector3 sum = Decode(source[at], kind) + Decode(source[at + 1], kind) + Decode(source[at + 2 * side], kind) + Decode(source[at + 2 * side + 1], kind);
        result[y * side + x] = Encode(sum / 4.0f, kind);
      }
    return result;
  }

  /// <summary>Value a stored pixel stands for.</summary>
  /// <param name="pixel">Stored pixel.</param>
  /// <param name="kind">Kind of image.</param>
  /// <returns>Value.</returns>
  private static Vector3 Decode(Color pixel, EnSpikeMap kind)
  {
    Vector3 value = new Vector3(pixel.R, pixel.G, pixel.B) / byte.MaxValue;
    return kind switch
    {
      EnSpikeMap.Color => new Vector3(MathUtil.SRgbToLinear(value.X), MathUtil.SRgbToLinear(value.Y), MathUtil.SRgbToLinear(value.Z)),
      EnSpikeMap.Normal => value * 2.0f - Vector3.One,
      _ => value,
    };
  }

  /// <summary>Stored pixel of a value.</summary>
  /// <param name="value">Value.</param>
  /// <param name="kind">Kind of image.</param>
  /// <returns>Stored pixel.</returns>
  private static Color Encode(Vector3 value, EnSpikeMap kind)
  {
    if (kind == EnSpikeMap.Color)
      value = new Vector3(MathUtil.LinearToSRgb(value.X), MathUtil.LinearToSRgb(value.Y), MathUtil.LinearToSRgb(value.Z));
    else if (kind == EnSpikeMap.Normal) value = Vector3.Normalize(value) * 0.5f + new Vector3(0.5f);
    return new Color(Byte(value.X), Byte(value.Y), Byte(value.Z), byte.MaxValue);
  }

  /// <summary>Rounds a value to a byte.</summary>
  /// <param name="value">Value, 0 to 1.</param>
  /// <returns>Byte.</returns>
  private static byte Byte(float value) => (byte)MathF.Round(Math.Clamp(value, 0.0f, 1.0f) * byte.MaxValue);
}
