using System;
using System.Buffers.Binary;
using System.IO;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Size of a color image.
/// </summary>
/// <param name="Name">Name of the file, without folder.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public sealed record ColorImage(string Name, int Width, int Height)
{
  /// <summary>Pixels along each side of a square with as many pixels: the root of width times height.</summary>
  public double MeanSide => Math.Sqrt((double)Width * Height);

  /// <summary>The 8 bytes that every PNG starts with.</summary>
  private static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

  /// <summary>
  /// Reads the size of a PNG from the beginning of the file.
  /// </summary>
  /// <param name="file">Path.</param>
  /// <returns>Size; null when there is no such file or it is no PNG.</returns>
  public static ColorImage? Read(string file)
  {
    ArgumentNullException.ThrowIfNull(file);
    // After the signature come length and name of the first block, 4 bytes each, and that block starts with width and height.
    const int widthAt = 16, heightAt = 20, length = 24;
    if (!File.Exists(file)) return null;
    Span<byte> start = stackalloc byte[length];
    using (FileStream stream = File.OpenRead(file))
      if (stream.ReadAtLeast(start, length, throwOnEndOfStream: false) < length) return null;
    if (!start.StartsWith(Signature)) return null;
    int width = BinaryPrimitives.ReadInt32BigEndian(start[widthAt..]), height = BinaryPrimitives.ReadInt32BigEndian(start[heightAt..]);
    return width > 0 && height > 0 ? new ColorImage(Path.GetFileName(file), width, height) : null;
  }
}
