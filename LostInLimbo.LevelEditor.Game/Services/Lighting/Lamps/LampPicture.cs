using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// Color and brightness of a lamp's light in each direction, compared to the same lamp without a picture: once around the lamp from left to
/// right, and from straight down (first row) to straight up. Engine-free and immutable.
/// </summary>
/// <remarks>
/// A picture only moves light around and colors it: in total the lamp is as bright as without one. The asset tool makes them from the lampshade
/// of a model (command <c>light</c>).
/// </remarks>
public sealed class LampPicture
{
  /// <summary>Width of all pictures, pixels. The asset tool has the same in <c>LightPictureJob</c>.</summary>
  public const int Width = 512;

  /// <summary>Height of all pictures, pixels.</summary>
  public const int Height = 256;

  /// <summary>Red, green, blue and alpha.</summary>
  public const int Channels = 4;

  /// <summary>Number of different values that a channel of an image can have.</summary>
  private const int Levels = 256;

  /// <summary>Light of each stored value of an image (sRGB), 0 to 1.</summary>
  private static readonly double[] Linear = MakeLinear();

  /// <summary>Values of all pixels, row after row.</summary>
  private readonly Half[] _values;

  /// <summary>
  /// Creates a picture.
  /// </summary>
  /// <param name="values">The finished values.</param>
  private LampPicture(Half[] values) => _values = values;

  /// <summary>
  /// Red, green and blue for each pixel, row after row, where 1 is as bright as without a picture, and which share of it comes out of the lamp without
  /// having to get through its shade.
  /// </summary>
  public IReadOnlyList<Half> Values => _values;

  /// <summary>
  /// Makes a picture from an image. Only the ratios of its values count.
  /// </summary>
  /// <param name="pixels">Stored (sRGB) red, green and blue, and the share that doesn't have to get through the shade (255 for all), for each pixel, row after row.</param>
  /// <param name="isBlueFirst">Whether each pixel starts with blue instead of red: blue, green, red, share.</param>
  /// <returns>The picture; null for an image that is black all over, as no light can be made of it.</returns>
  /// <exception cref="ArgumentException">There are more or fewer pixels than a picture has.</exception>
  public static LampPicture? FromImage(ReadOnlySpan<byte> pixels, bool isBlueFirst = false)
  {
    if (pixels.Length != Width * Height * Channels) throw new ArgumentException($"A picture has {Width} x {Height} pixels of {Channels} bytes.", nameof(pixels));

    (int red, int blue) = isBlueFirst ? (2, 0) : (0, 2);

    // How bright it is on average. The closer a row is to straight down or up, the smaller the ring that it covers.
    double light = 0.0, covered = 0.0;
    for (int row = 0; row < Height; row++)
    {
      double ring = Math.Sin(Math.PI * (row + 0.5) / Height), inRow = 0.0;
      for (int at = row * Width * Channels; at < (row + 1) * Width * Channels; at += Channels)
        inRow += 0.2126 * Linear[pixels[at + red]] + 0.7152 * Linear[pixels[at + 1]] + 0.0722 * Linear[pixels[at + blue]];
      light += ring * inRow;
      covered += ring * Width;
    }
    if (light <= 0.0) return null;

    double share = covered / light;
    var values = new Half[pixels.Length];
    for (int at = 0; at < pixels.Length; at += Channels)
    {
      values[at] = (Half)(Linear[pixels[at + red]] * share);
      values[at + 1] = (Half)(Linear[pixels[at + 1]] * share);
      values[at + 2] = (Half)(Linear[pixels[at + blue]] * share);
      values[at + 3] = (Half)(pixels[at + 3] / (Levels - 1.0));
    }
    return new LampPicture(values);
  }

  /// <summary>
  /// Computes the light of all stored values of an image.
  /// </summary>
  /// <returns>Light, 0 to 1.</returns>
  private static double[] MakeLinear()
  {
    var values = new double[Levels];
    for (int i = 0; i < Levels; i++)
    {
      double stored = i / (Levels - 1.0);
      values[i] = stored <= 0.04045 ? stored / 12.92 : Math.Pow((stored + 0.055) / 1.055, 2.4);
    }
    return values;
  }
}

/// <summary>
/// The shade of a lamp that hangs or stands in the level.
/// </summary>
/// <param name="Picture">What its light looks like.</param>
/// <param name="Down">Direction of the picture's first row, Stride axes, length 1: where the lower end of the model points.</param>
/// <param name="Side">Direction of the picture's left edge, Stride axes, length 1: the X axis of the model. At a right angle to <paramref name="Down"/>.</param>
public sealed record LampShade(LampPicture Picture, Stride.Core.Mathematics.Vector3 Down, Stride.Core.Mathematics.Vector3 Side)
{
  /// <summary>Factor on the light that gets through the shade, linear red, green and blue: below 1 for a dirty one. Light from its open ends stays.</summary>
  public Stride.Core.Mathematics.Color3 Tint { get; init; } = new(1.0f);
}
