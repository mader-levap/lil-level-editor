using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Tests for <see cref="FinishPatterns"/> and the pattern images themselves.
/// </summary>
public sealed class FinishPatternsTests
{
  /// <summary>Finishes of the placeholder room.</summary>
  private static readonly string[] RoomFinishes =
  [
    DebugAssetCatalog.WallpaperFinishKey, DebugAssetCatalog.CeilingFinishKey, DebugAssetCatalog.WoodFloorFinishKey,
    DebugAssetCatalog.RoofFinishKey, DebugAssetCatalog.FacadeFinishKey, DebugAssetCatalog.FundamentFinishKey,
  ];

  /// <summary>Edge length of a chunk's floor, metres.</summary>
  private const float ChunkSize = 16.0f;

  /// <summary>Least average light of a pattern, so its finish doesn't get much darker than its colour.</summary>
  private const float MinBrightness = 0.8f;

  /// <summary>
  /// Every finish of the placeholder room has a pattern of its own, none of them the plain one.
  /// </summary>
  [Fact]
  public void Of_RoomFinishes_HaveTheirOwnPatterns()
  {
    // Act
    string[] files = RoomFinishes.Select(key => FinishPatterns.Of(key).File).ToArray();

    // Assert
    Assert.Equal(["Wallpaper.png", "Ceiling.png", "FloorWood.png", "Roof.png", "Facade.png", "Fundament.png"], files);
    Assert.DoesNotContain(FinishPatterns.Plain.File, files);
  }

  /// <summary>
  /// No finish, any custom one and unknown ones get the plain pattern.
  /// </summary>
  [Theory]
  [InlineData("")]
  [InlineData("debug.fin.custom.#c3cad3")]
  [InlineData("debug.fin.custom.nonsense")]
  [InlineData("test.unknown")]
  public void Of_OtherFinishes_ArePlain(string finishKey) => Assert.Same(FinishPatterns.Plain, FinishPatterns.Of(finishKey));

  /// <summary>
  /// Every size fits into a chunk a whole number of times.
  /// </summary>
  [Fact]
  public void All_SizesDivideAChunk()
  {
    // Assert
    Assert.Equal(RoomFinishes.Length + 1, FinishPatterns.All.Count);
    Assert.All(FinishPatterns.All, pattern =>
    {
      Assert.True(pattern.SizeMetres > 0, $"{pattern.File}: size {pattern.SizeMetres}.");
      Assert.True(ChunkSize % pattern.SizeMetres == 0, $"{pattern.File}: size {pattern.SizeMetres} doesn't divide {ChunkSize}.");
    });
  }

  /// <summary>
  /// Every pattern's image is copied next to the program, square, grey and light. (Its sides are powers of two, or it couldn't
  /// be read.)
  /// </summary>
  [Fact]
  public void All_ImagesAreUsable()
  {
    foreach (FinishPattern pattern in FinishPatterns.All)
    {
      // Act
      bool isRead = PatternImages.TryRead(PatternImages.ResolvePath(pattern.File), EnImageKind.Color, out IReadOnlyList<MipmapLevel>? levels, out string? problem);

      // Assert
      Assert.True(isRead, problem);
      MipmapLevel image = levels![0], average = levels[^1];
      Assert.Equal(image.Width, image.Height);
      Assert.All(image.Pixels, pixel => Assert.True(pixel.R == pixel.G && pixel.G == pixel.B && pixel.A == byte.MaxValue, $"{pattern.File}: {pixel} isn't an opaque grey."));
      Assert.True(image.Pixels.Distinct().Count() > 2, $"{pattern.File} has no pattern.");
      float brightness = MathUtil.SRgbToLinear(average.Pixels[0].R / (float)byte.MaxValue);
      Assert.True(brightness >= MinBrightness, $"{pattern.File} is too dark: {brightness:0.00}.");
    }
  }

  /// <summary>
  /// Every pattern has all its other images too, as large as the colour image. (Metalness is optional.)
  /// </summary>
  [Theory]
  [InlineData(EnPatternMap.Normal)]
  [InlineData(EnPatternMap.Roughness)]
  [InlineData(EnPatternMap.Occlusion)]
  [InlineData(EnPatternMap.Specular)]
  public void All_ExtraImagesFitTheColorImage(EnPatternMap map)
  {
    foreach (FinishPattern pattern in FinishPatterns.All)
    {
      // Act
      MipmapLevel color = Read(pattern, EnPatternMap.Color), image = Read(pattern, map);

      // Assert
      Assert.Equal((color.Width, color.Height), (image.Width, image.Height));
      if (map != EnPatternMap.Normal)
        Assert.All(image.Pixels, pixel => Assert.True(pixel.R == pixel.G && pixel.G == pixel.B, $"{pattern.File}, {map}: {pixel} isn't grey."));
    }
  }

  /// <summary>
  /// Normals have length 1, point out of the surface and are flat on average, so a pattern doesn't look tilted.
  /// </summary>
  [Fact]
  public void All_NormalsAreValid()
  {
    foreach (FinishPattern pattern in FinishPatterns.All)
    {
      // Act
      Vector3[] normals = Read(pattern, EnPatternMap.Normal).Pixels
        .Select(pixel => new Vector3(pixel.R, pixel.G, pixel.B) / 127.5f - Vector3.One).ToArray();
      Vector3 average = normals.Aggregate(Vector3.Zero, (sum, normal) => sum + normal) / normals.Length;

      // Assert
      Assert.All(normals, normal => Assert.True(MathF.Abs(normal.Length() - 1.0f) < 0.02f && normal.Z > 0, $"{pattern.File}: normal {normal}."));
      Assert.True(MathF.Abs(average.X) < MaxTilt && MathF.Abs(average.Y) < MaxTilt, $"{pattern.File}: average normal {average}.");
    }
  }

  /// <summary>
  /// Green points up: walking up the image, a surface that rises has less green. Relief that rises to the right and then up
  /// must reach the same height as up and then right, which only holds for the right sign of green.
  /// </summary>
  [Fact]
  public void All_GreenPointsUp()
  {
    foreach (FinishPattern pattern in FinishPatterns.All.Where(pattern => pattern != FinishPatterns.Plain && pattern.File != "Wallpaper.png"))
    {
      // Arrange
      MipmapLevel image = Read(pattern, EnPatternMap.Normal);
      Vector2 Slope(int x, int y)
      {
        Color pixel = image.Pixels[y * image.Width + x];
        Vector3 normal = new Vector3(pixel.R, pixel.G, pixel.B) / 127.5f - Vector3.One;
        return new Vector2(-normal.X, -normal.Y) / MathF.Max(normal.Z, 0.1f);
      }

      // Act: How badly both ways disagree, with green up and with green down.
      double errorUp = 0.0, errorDown = 0.0;
      for (int y = 2; y < image.Height - 2; y++)
        for (int x = 2; x < image.Width - 2; x++)
        {
          float rightAlongUp = Slope(x, y - 2).X - Slope(x, y + 2).X, upAlongRight = Slope(x + 2, y).Y - Slope(x - 2, y).Y;
          errorUp += Math.Pow(rightAlongUp - upAlongRight, 2);
          errorDown += Math.Pow(rightAlongUp + upAlongRight, 2);
        }

      // Assert
      Assert.True(errorUp < 0.5 * errorDown, $"{pattern.File}: error {errorUp:0.0} with green up, {errorDown:0.0} with green down.");
    }
  }

  /// <summary>Greatest sideways component of a pattern's average normal.</summary>
  private const float MaxTilt = 0.05f;

  /// <summary>Reads an image of a pattern, without its smaller versions.</summary>
  private static MipmapLevel Read(FinishPattern pattern, EnPatternMap map)
  {
    string path = PatternImages.ResolvePath(PatternMaps.FileOf(pattern.File, map));
    Assert.True(PatternImages.TryRead(path, PatternMaps.KindOf(map), out IReadOnlyList<MipmapLevel>? levels, out string? problem), problem);
    return levels![0];
  }
}
