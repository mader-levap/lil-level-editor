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

  /// <summary>Names of all sets.</summary>
  public static TheoryData<string> Sets => [.. WearSets.All.Select(set => set.Name)];

  /// <summary>Reads an image of a set in full size.</summary>
  private static MipmapLevel Read(string name, string image, EnImageKind kind)
  {
    WearSet set = WearSets.All.Single(set => set.Name == name);
    string path = Path.Combine(AppContext.BaseDirectory, WearTextures.ContentFolder, WearTextures.FileOf(set, image));
    Assert.True(PatternImages.TryRead(path, kind, out IReadOnlyList<MipmapLevel>? levels, out string? problem), problem);
    return levels[0];
  }

  /// <summary>
  /// Every set has its three images, all of the same size: the shader reckons with one.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  [Theory]
  [MemberData(nameof(Sets))]
  public void Images_HaveSizeOfShader(string name)
  {
    // Arrange: ImageSize in WearSurface.sdsl.
    const int imageSize = 1024;

    // Act + Assert
    foreach ((string image, EnImageKind kind) in new[] { ("mask", EnImageKind.Data), ("color", EnImageKind.Color), ("normal", EnImageKind.Normal) })
    {
      MipmapLevel level = Read(name, image, kind);
      Assert.Equal((imageSize, imageSize), (level.Width, level.Height));
    }
  }

  /// <summary>
  /// Reading many sets at once keeps their order, and one without files gets stand-ins and is reported.
  /// </summary>
  [Fact]
  public void Read_ManySets_KeepsOrder()
  {
    // Arrange
    WearSet[] sets = [WearSets.Ceramic, new WearSet("missing", 1.0f), WearSets.Brick];
    int full = 1024 * 1024;

    // Act
    (IReadOnlyList<MipmapLevel>[] images, IReadOnlyList<string> problems) = WearTextures.Read(sets);

    // Assert: Mask, color and normal of each set, as when they are read one by one.
    Assert.Equal([full, full, full, 1, 1, 1, full, full, full], images.Select(levels => levels[0].Pixels.Length));
    Assert.Equal(Read("ceramic", "mask", EnImageKind.Data).Pixels, images[0][0].Pixels);
    Assert.Equal(Read("brick", "color", EnImageKind.Color).Pixels, images[7][0].Pixels);
    Assert.Equal(3, problems.Count);
    Assert.All(problems, problem => Assert.Contains("missing", problem));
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
    Color[] pixels = Read(name, "mask", EnImageKind.Data).Pixels;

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
    foreach ((string image, EnImageKind kind) in new[] { ("mask", EnImageKind.Data), ("color", EnImageKind.Color), ("normal", EnImageKind.Normal) })
    {
      // Arrange: Mean difference between two neighboring columns or rows.
      MipmapLevel level = Read(name, image, kind);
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
