using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;
using BitOperations = System.Numerics.BitOperations;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// One level of an image with mipmaps.
/// </summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Pixels">Pixels as stored, row by row from the top. What they stand for is an <see cref="EnImageKind"/>.</param>
public sealed record MipmapLevel(int Width, int Height, Color[] Pixels);

/// <summary>
/// Makes the smaller versions of an image that a texture needs, so patterns don't shimmer in the distance. Engine-free.
/// </summary>
/// <remarks>
/// Pixels are averaged by what they stand for. Colours are averaged as light: averaging the stored sRGB values instead would
/// make distant surfaces slightly too dark. Normals are averaged as vectors and keep length 1, so relief fades into a flat
/// surface with distance.
/// </remarks>
public static class MipmapChain
{
  /// <summary>Shortest sum of four normals that still has a direction. Below it, only the rounding to bytes is left, and the surface counts as flat.</summary>
  private const float MinNormalLength = 0.05f;

  /// <summary>Light (0 to 1) of every stored channel value.</summary>
  private static readonly float[] Light = CreateLight();

  /// <summary>
  /// Creates all levels of an image, each averaging 2 × 2 pixels of the one before.
  /// </summary>
  /// <param name="image">The image; both sides must be powers of two.</param>
  /// <param name="kind">What its pixels stand for.</param>
  /// <returns>The image itself, then its smaller versions down to 1 × 1.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">Unknown kind.</exception>
  /// <exception cref="ArgumentException">A side isn't a power of two, or the number of pixels doesn't match.</exception>
  public static IReadOnlyList<MipmapLevel> Create(MipmapLevel image, EnImageKind kind)
  {
    ArgumentNullException.ThrowIfNull(image);
    if (!BitOperations.IsPow2(image.Width) || !BitOperations.IsPow2(image.Height))
      throw new ArgumentException($"The sides must be powers of two, not {image.Width} × {image.Height}.", nameof(image));
    if (image.Pixels.Length != image.Width * image.Height)
      throw new ArgumentException($"{image.Width} × {image.Height} pixels expected, not {image.Pixels.Length}.", nameof(image));

    Func<Color, Color, Color, Color, Color> average = kind switch
    {
      EnImageKind.Color => AverageColor,
      EnImageKind.Data => AverageData,
      EnImageKind.Normal => AverageNormal,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of image."),
    };
    var levels = new List<MipmapLevel> { image };
    while (levels[^1] is { Width: > 1 } or { Height: > 1 }) levels.Add(Halve(levels[^1], average));
    return levels;
  }

  /// <summary>
  /// Averages 2 × 2 pixels into one. A side of 1 stays 1.
  /// </summary>
  /// <param name="source">Level to shrink.</param>
  /// <param name="average">Averages four pixels.</param>
  /// <returns>The next smaller level.</returns>
  private static MipmapLevel Halve(MipmapLevel source, Func<Color, Color, Color, Color, Color> average)
  {
    int width = Math.Max(1, source.Width / 2), height = Math.Max(1, source.Height / 2);
    var pixels = new Color[width * height];
    for (int y = 0; y < height; y++)
    {
      int top = 2 * y * source.Width, bottom = Math.Min(2 * y + 1, source.Height - 1) * source.Width;
      for (int x = 0; x < width; x++)
      {
        int left = 2 * x, right = Math.Min(2 * x + 1, source.Width - 1);
        pixels[y * width + x] = average(source.Pixels[top + left], source.Pixels[top + right],
                                        source.Pixels[bottom + left], source.Pixels[bottom + right]);
      }
    }
    return new MipmapLevel(width, height, pixels);
  }

  /// <summary>
  /// Averages four colours by their light.
  /// </summary>
  /// <param name="a">First pixel.</param>
  /// <param name="b">Second pixel.</param>
  /// <param name="c">Third pixel.</param>
  /// <param name="d">Fourth pixel.</param>
  /// <returns>The average, as stored.</returns>
  private static Color AverageColor(Color a, Color b, Color c, Color d) => new(
    ToStored((Light[a.R] + Light[b.R] + Light[c.R] + Light[d.R]) / 4.0f),
    ToStored((Light[a.G] + Light[b.G] + Light[c.G] + Light[d.G]) / 4.0f),
    ToStored((Light[a.B] + Light[b.B] + Light[c.B] + Light[d.B]) / 4.0f),
    AverageByte(a.A, b.A, c.A, d.A)); // opacity isn't light

  /// <summary>
  /// Averages four pixels of plain numbers.
  /// </summary>
  /// <param name="a">First pixel.</param>
  /// <param name="b">Second pixel.</param>
  /// <param name="c">Third pixel.</param>
  /// <param name="d">Fourth pixel.</param>
  /// <returns>The average, as stored.</returns>
  private static Color AverageData(Color a, Color b, Color c, Color d) =>
    new(AverageByte(a.R, b.R, c.R, d.R), AverageByte(a.G, b.G, c.G, d.G), AverageByte(a.B, b.B, c.B, d.B), AverageByte(a.A, b.A, c.A, d.A));

  /// <summary>
  /// Averages four normals.
  /// </summary>
  /// <param name="a">First pixel.</param>
  /// <param name="b">Second pixel.</param>
  /// <param name="c">Third pixel.</param>
  /// <param name="d">Fourth pixel.</param>
  /// <returns>The average direction with length 1, as stored; straight out of the surface if they cancel each other.</returns>
  private static Color AverageNormal(Color a, Color b, Color c, Color d)
  {
    Vector3 sum = ToVector(a) + ToVector(b) + ToVector(c) + ToVector(d);
    Vector3 normal = sum.Length() >= MinNormalLength ? Vector3.Normalize(sum) : Vector3.UnitZ;
    Vector3 stored = (normal + Vector3.One) * (byte.MaxValue / 2.0f);
    return new Color((byte)MathF.Round(stored.X), (byte)MathF.Round(stored.Y), (byte)MathF.Round(stored.Z), AverageByte(a.A, b.A, c.A, d.A));
  }

  /// <summary>
  /// Turns a stored normal into a vector.
  /// </summary>
  /// <param name="pixel">Pixel.</param>
  /// <returns>Vector, each component −1 to 1.</returns>
  private static Vector3 ToVector(Color pixel) => new Vector3(pixel.R, pixel.G, pixel.B) * (2.0f / byte.MaxValue) - Vector3.One;

  /// <summary>
  /// Averages four stored values.
  /// </summary>
  /// <param name="a">First value.</param>
  /// <param name="b">Second value.</param>
  /// <param name="c">Third value.</param>
  /// <param name="d">Fourth value.</param>
  /// <returns>The average, rounded.</returns>
  private static byte AverageByte(byte a, byte b, byte c, byte d) => (byte)((a + b + c + d + 2) / 4); // + 2 rounds

  /// <summary>
  /// Turns light into a stored channel value.
  /// </summary>
  /// <param name="light">Light, 0 to 1.</param>
  /// <returns>sRGB value.</returns>
  private static byte ToStored(float light) =>
    (byte)MathF.Round(Math.Clamp(MathUtil.LinearToSRgb(light), 0.0f, 1.0f) * byte.MaxValue);

  /// <summary>
  /// Fills <see cref="Light"/>.
  /// </summary>
  /// <returns>Table of 256 values.</returns>
  private static float[] CreateLight()
  {
    var light = new float[byte.MaxValue + 1];
    for (int value = 0; value < light.Length; value++) light[value] = MathUtil.SRgbToLinear(value / (float)byte.MaxValue);
    return light;
  }
}
