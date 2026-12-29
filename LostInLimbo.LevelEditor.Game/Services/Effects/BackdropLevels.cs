using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Sizes of the blurred images behind frosted glass (<see cref="BackdropBlurFeature"/>). Needs no graphics device.
/// </summary>
public static class BackdropLevels
{
  /// <summary>Most images. The last one is 1/128 of the screen, and blurs as wide as the strongest frost needs at 1080 lines.</summary>
  public const int MaxCount = 7;

  /// <summary>Smallest height or width of an image, pixels. A smaller one would have only a few colors.</summary>
  private const int SmallestSize = 4;

  /// <summary>
  /// Gets the size of the first and largest image: half of the screen.
  /// </summary>
  /// <param name="screen">Size of the screen, pixels.</param>
  /// <returns>Size, at least 1 × 1.</returns>
  public static Size2 FirstSize(Size2 screen) => new(Math.Max(screen.Width / 2, 1), Math.Max(screen.Height / 2, 1));

  /// <summary>
  /// Counts the images; each is half as large as the one before.
  /// </summary>
  /// <param name="first">Size of the first one, pixels.</param>
  /// <returns>Count, 2 to <see cref="MaxCount"/>, or 1 when the first one can't be halved any more.</returns>
  public static int Count(Size2 first)
  {
    int size = Math.Min(first.Width, first.Height), count = 1;
    while (count < MaxCount && size / 2 >= SmallestSize)
    {
      size /= 2;
      count++;
    }
    return count;
  }
}
