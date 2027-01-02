using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Checks the real images of all wear sets, which the shader relies on.
/// </summary>
public sealed class WearImagesTests
{
  /// <summary>Values of one color channel.</summary>
  private const int Values = 256;

  /// <summary>Pixels along each side of the images of corruption, which are in no catalog.</summary>
  private const int CorruptionSize = 1024;

  /// <summary>All sets that have images of their own: those of the editor's own catalogs and corruption, with pixels along each side.</summary>
  private static readonly IReadOnlyDictionary<string, (WearSet Set, int Size)> All = new[] { ThemeCatalogs.HomeId, ThemeCatalogs.PlaceholderId }
    .SelectMany(id => CatalogFiles.Load(ThemeCatalogs.Find(id)!).Catalog!.Assets.WearSets)
    .Select(entry => (Set: WearSets.Read(entry.Key, entry.Value), Size: entry.Value.TextureSize))
    .Concat(WearSets.Corruptions.Select(set => (Set: set, Size: CorruptionSize)))
    .Distinct().ToDictionary(entry => entry.Set.Name);

  /// <summary>Names of all sets that have images of their own.</summary>
  public static TheoryData<string> Sets => [.. All.Keys];

  /// <summary>Reads an image of a set in full size.</summary>
  private static LevelImage Read(string name, string image) => LevelImage.Read(WearTextures.FileOf(All[name].Set, image));

  /// <summary>
  /// Every set has its three images, all square and of the same size: the shader asks only the mask for it. It is the one that the catalog says.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  [Theory]
  [MemberData(nameof(Sets))]
  public void Images_HaveSameSize(string name)
  {
    // Act
    (int Width, int Height)[] sizes = [.. new[] { WearTextures.Mask, WearTextures.Color, WearTextures.Normal }.Select(image => Read(name, image)).Select(level => (level.Width, level.Height))];

    // Assert
    Assert.All(sizes, size => Assert.Equal((All[name].Size, All[name].Size), size));
  }

  /// <summary>
  /// The average color that is calculated with is that of the image, as light.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  [Theory]
  [MemberData(nameof(Sets))]
  public void BeneathColor_IsAverageOfImage(string name)
  {
    // Arrange
    double[] light = [.. Enumerable.Range(0, Values).Select(value => (double)new Color3(value / (Values - 1.0f)).ToLinear().R)];
    Color[] pixels = Read(name, WearTextures.Color).Pixels;
    Color expected = All[name].Set.BeneathColor;

    // Act
    double red = pixels.Average(pixel => light[pixel.R]), green = pixels.Average(pixel => light[pixel.G]), blue = pixels.Average(pixel => light[pixel.B]);

    // Assert
    Assert.Equal(light[expected.R], red, 0.01);
    Assert.Equal(light[expected.G], green, 0.01);
    Assert.Equal(light[expected.B], blue, 0.01);
  }

  /// <summary>
  /// Red and green of a mask are evenly spread: at a level of 0.3, 30 % of the surface is reached.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  [Theory]
  [MemberData(nameof(Sets))]
  public void Mask_IsEvenlySpread(string name)
  {
    // Arrange
    Color[] pixels = Read(name, WearTextures.Mask).Pixels;

    foreach (float level in new[] { 0.1f, 0.3f, 0.5f, 0.9f })
    {
      // Act
      float limit = level * (Values - 1);
      double lost = pixels.Count(pixel => pixel.R < limit) / (double)pixels.Length, settled = pixels.Count(pixel => pixel.G < limit) / (double)pixels.Length;

      // Assert
      Assert.Equal(level, lost, 0.01);
      Assert.Equal(level, settled, 0.01);
    }
  }

  /// <summary>
  /// The images repeat without a seam: across the border, neighbors differ no more than inside.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  [Theory]
  [MemberData(nameof(Sets))]
  public void Images_AreSeamless(string name)
  {
    foreach (string image in new[] { WearTextures.Mask, WearTextures.Color, WearTextures.Normal })
    {
      // Arrange: Mean difference between two neighboring columns or rows.
      LevelImage level = Read(name, image);
      int size = level.Width;
      double Columns(int a, int b) => Enumerable.Range(0, size).Average(y => Difference(level.Pixels[y * size + a], level.Pixels[y * size + b]));
      double Rows(int a, int b) => Enumerable.Range(0, size).Average(x => Difference(level.Pixels[a * size + x], level.Pixels[b * size + x]));

      // Act: Inside, the largest one of many places. Their distance is odd, so that they meet each part of a pattern that repeats every
      // few pixels, as threads do.
      const int distance = 17;
      int[] places = [.. Enumerable.Range(0, (size - 1) / distance).Select(i => i * distance)];
      double insideColumns = places.Max(at => Columns(at, at + 1)), insideRows = places.Max(at => Rows(at, at + 1));

      // Assert: Twice as much would still be hard to see; a real seam has far more.
      Assert.InRange(Columns(size - 1, 0), 0.0, 2.0 * insideColumns);
      Assert.InRange(Rows(size - 1, 0), 0.0, 2.0 * insideRows);
    }

    static int Difference(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
  }
}
