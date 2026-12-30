using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Stride.Core.Mathematics;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Reads the pattern images of level surfaces from disk.
/// </summary>
/// <remarks>
/// They are plain PNG files, not Stride assets: the Game project copies <c>Resources/Game/&lt;theme&gt;/Geometry/*.png</c> to
/// <see cref="ContentFolder"/> in the output folder, each into the folder of its theme. A changed file shows after a restart.
/// </remarks>
public static class PatternImages
{
  /// <summary>Folder (relative to the application base directory) that holds the images of all themes.</summary>
  public static readonly string ContentFolder = "LevelContent";

  /// <summary>
  /// Resolves the absolute path of an image.
  /// </summary>
  /// <param name="file">File in <see cref="ContentFolder"/>, for example <c>AdvPlaceholder/Geometry/Plain.png</c>.</param>
  /// <returns>Absolute path.</returns>
  /// <exception cref="ArgumentException"><paramref name="file"/> is null, empty or whitespace.</exception>
  public static string ResolvePath(string file)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(file);
    return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ContentFolder, file));
  }

  /// <summary>
  /// Reads one image of a pattern. If it can't be used, one pixel stands in for it where there is a neutral one.
  /// </summary>
  /// <param name="path">Path of the image.</param>
  /// <param name="map">Which of a pattern's images it is.</param>
  /// <param name="warn">Told why an image can't be used. A missing metalness image is normal and not reported.</param>
  /// <returns>The image and its smaller versions, or its stand-in; null for a color or metalness image that can't be used.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static IReadOnlyList<MipmapLevel>? ReadMap(string path, EnPatternMap map, Action<string> warn)
  {
    ArgumentNullException.ThrowIfNull(path);
    ArgumentNullException.ThrowIfNull(warn);
    if (map == EnPatternMap.Metalness && !File.Exists(path)) return null;
    if (TryRead(path, PatternMaps.KindOf(map), out IReadOnlyList<MipmapLevel>? levels, out string? problem)) return levels;

    warn(problem);
    return PatternMaps.NeutralOf(map) is { } neutral ? [new MipmapLevel(1, 1, [neutral])] : null;
  }

  /// <summary>
  /// Reads an image and makes its mipmaps.
  /// </summary>
  /// <param name="path">Path of a PNG file whose sides are powers of two.</param>
  /// <param name="kind">What its pixels stand for.</param>
  /// <param name="levels">The image and its smaller versions (<see cref="MipmapChain"/>); null when it can't be used.</param>
  /// <param name="problem">Why it can't be used; null when it can.</param>
  /// <returns>Whether the image can be used.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
  public static bool TryRead(string path, EnImageKind kind, [NotNullWhen(true)] out IReadOnlyList<MipmapLevel>? levels,
                             [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(path);
    try
    {
      levels = MipmapChain.Create(Read(path), kind);
      problem = null;
      return true;
    }
    // Whatever is wrong with the file: Stride's reader throws different types depending on the damage.
    catch (Exception exception)
    {
      levels = null;
      problem = $"pattern {path} can't be used: {exception.Message}";
      return false;
    }
  }

  /// <summary>
  /// Reads the pixels of an image file, as stored.
  /// </summary>
  /// <param name="path">Image file.</param>
  /// <returns>The image.</returns>
  /// <exception cref="InvalidDataException">The file is no image, or has an unexpected pixel format.</exception>
  private static MipmapLevel Read(string path)
  {
    using FileStream stream = File.OpenRead(path);
    using Image image = Image.Load(stream, loadAsSRGB: true) ?? throw new InvalidDataException("it is no image.");
    PixelBuffer buffer = image.PixelBuffer[0];
    Color[] pixels = buffer.GetPixels<Color>();
    switch (buffer.Format)
    {
      case PixelFormat.R8G8B8A8_UNorm or PixelFormat.R8G8B8A8_UNorm_SRgb:
        break;
      case PixelFormat.B8G8R8A8_UNorm or PixelFormat.B8G8R8A8_UNorm_SRgb:
        for (int index = 0; index < pixels.Length; index++)
          pixels[index] = new Color(pixels[index].B, pixels[index].G, pixels[index].R, pixels[index].A);
        break;
      default:
        throw new InvalidDataException($"unexpected pixel format {buffer.Format}.");
    }
    return new MipmapLevel(buffer.Width, buffer.Height, pixels);
  }
}
