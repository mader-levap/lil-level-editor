using System;
using System.Collections.Generic;
using System.Numerics;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// One level of an image with mipmaps.
/// </summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Pixels">Pixels as stored (sRGB), row by row from the top.</param>
public sealed record MipmapLevel(int Width, int Height, Color[] Pixels);

/// <summary>
/// Makes the smaller versions of an image that a texture needs, so patterns don't shimmer in the distance. Engine-free.
/// </summary>
/// <remarks>
/// Pixels are averaged by the light they stand for. Averaging the stored sRGB values instead would make distant surfaces
/// slightly too dark.
/// </remarks>
public static class MipmapChain
{
  /// <summary>Light (0 to 1) of every stored channel value.</summary>
  private static readonly float[] Light = CreateLight();

  /// <summary>
  /// Creates all levels of an image, each averaging 2 × 2 pixels of the one before.
  /// </summary>
  /// <param name="image">The image; both sides must be powers of two.</param>
  /// <returns>The image itself, then its smaller versions down to 1 × 1.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
  /// <exception cref="ArgumentException">A side isn't a power of two, or the number of pixels doesn't match.</exception>
  public static IReadOnlyList<MipmapLevel> Create(MipmapLevel image)
  {
    ArgumentNullException.ThrowIfNull(image);
    if (!BitOperations.IsPow2(image.Width) || !BitOperations.IsPow2(image.Height))
      throw new ArgumentException($"The sides must be powers of two, not {image.Width} × {image.Height}.", nameof(image));
    if (image.Pixels.Length != image.Width * image.Height)
      throw new ArgumentException($"{image.Width} × {image.Height} pixels expected, not {image.Pixels.Length}.", nameof(image));

    var levels = new List<MipmapLevel> { image };
    while (levels[^1] is { Width: > 1 } or { Height: > 1 }) levels.Add(Halve(levels[^1]));
    return levels;
  }

  /// <summary>
  /// Averages 2 × 2 pixels into one. A side of 1 stays 1.
  /// </summary>
  /// <param name="source">Level to shrink.</param>
  /// <returns>The next smaller level.</returns>
  private static MipmapLevel Halve(MipmapLevel source)
  {
    int width = Math.Max(1, source.Width / 2), height = Math.Max(1, source.Height / 2);
    var pixels = new Color[width * height];
    for (int y = 0; y < height; y++)
    {
      int top = 2 * y * source.Width, bottom = Math.Min(2 * y + 1, source.Height - 1) * source.Width;
      for (int x = 0; x < width; x++)
      {
        int left = 2 * x, right = Math.Min(2 * x + 1, source.Width - 1);
        pixels[y * width + x] = Average(source.Pixels[top + left], source.Pixels[top + right],
                                        source.Pixels[bottom + left], source.Pixels[bottom + right]);
      }
    }
    return new MipmapLevel(width, height, pixels);
  }

  /// <summary>
  /// Averages four pixels.
  /// </summary>
  /// <param name="a">First pixel.</param>
  /// <param name="b">Second pixel.</param>
  /// <param name="c">Third pixel.</param>
  /// <param name="d">Fourth pixel.</param>
  /// <returns>The average, as stored.</returns>
  private static Color Average(Color a, Color b, Color c, Color d) => new(
    ToStored((Light[a.R] + Light[b.R] + Light[c.R] + Light[d.R]) / 4.0f),
    ToStored((Light[a.G] + Light[b.G] + Light[c.G] + Light[d.G]) / 4.0f),
    ToStored((Light[a.B] + Light[b.B] + Light[c.B] + Light[d.B]) / 4.0f),
    (byte)((a.A + b.A + c.A + d.A + 2) / 4)); // opacity isn't light; + 2 rounds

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
