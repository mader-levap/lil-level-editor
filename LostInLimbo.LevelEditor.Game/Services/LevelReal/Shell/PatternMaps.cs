using System;
using System.IO;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Names and properties of the images a pattern is made of. All are named after the color image: <c>Facade.png</c> has
/// <c>Facade_N.png</c>, <c>Facade_R.png</c>, <c>Facade_AO.png</c>, <c>Facade_S.png</c> and optionally <c>Facade_M.png</c>.
/// Engine-free.
/// </summary>
public static class PatternMaps
{
  /// <summary>
  /// File of one image of a pattern.
  /// </summary>
  /// <param name="colorFile">File of the pattern's color image, with or without folders, for example <c>Home/Geometry/Paint.png</c>.</param>
  /// <param name="map">Image.</param>
  /// <returns>The file, in the same folder.</returns>
  /// <exception cref="ArgumentException"><paramref name="colorFile"/> is null, empty or whitespace.</exception>
  /// <exception cref="ArgumentOutOfRangeException">Unknown image.</exception>
  public static string FileOf(string colorFile, EnPatternMap map)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(colorFile);
    string extension = Path.GetExtension(colorFile);
    return colorFile[..^extension.Length] + SuffixOf(map) + extension;
  }

  /// <summary>
  /// What the pixels of an image stand for.
  /// </summary>
  /// <param name="map">Image.</param>
  /// <returns>Kind of image.</returns>
  public static EnImageKind KindOf(EnPatternMap map) => map switch
  {
    EnPatternMap.Color => EnImageKind.Color,
    EnPatternMap.Normal => EnImageKind.Normal,
    _ => EnImageKind.Data,
  };

  /// <summary>
  /// Pixel that stands in for a whole image that can't be used: the surface then looks like a flat, untextured one in this
  /// respect.
  /// </summary>
  /// <param name="map">Image.</param>
  /// <returns>Pixel as stored; null for the images without a stand-in, color and metalness.</returns>
  public static Color? NeutralOf(EnPatternMap map) => map switch
  {
    EnPatternMap.Normal => new Color(128, 128, 255),
    EnPatternMap.Roughness => new Color(179, 179, 179), // 0.7, the counterpart of the flat materials' glossiness of 0.3
    EnPatternMap.Occlusion => Color.White,
    EnPatternMap.Specular => new Color(64, 64, 64), // 2 %, as the flat materials
    _ => null,
  };

  /// <summary>
  /// What an image's file name has after the name of the pattern.
  /// </summary>
  /// <param name="map">Image.</param>
  /// <returns>Suffix; empty for the color image.</returns>
  /// <exception cref="ArgumentOutOfRangeException">Unknown image.</exception>
  private static string SuffixOf(EnPatternMap map) => map switch
  {
    EnPatternMap.Color => "",
    EnPatternMap.Normal => "_N",
    EnPatternMap.Roughness => "_R",
    EnPatternMap.Occlusion => "_AO",
    EnPatternMap.Specular => "_S",
    EnPatternMap.Metalness => "_M",
    _ => throw new ArgumentOutOfRangeException(nameof(map), map, "Unknown image of a pattern."),
  };
}
