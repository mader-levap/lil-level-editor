using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Tests for <see cref="SurfacePatterns"/> and the pattern images themselves.
/// </summary>
public sealed class SurfacePatternsTests
{
  /// <summary>Finishes of the placeholder room.</summary>
  private static readonly string[] RoomFinishes =
  [
    DebugAssetCatalog.WallpaperFinishKey, DebugAssetCatalog.CeilingFinishKey, DebugAssetCatalog.WoodFloorFinishKey,
    DebugAssetCatalog.RoofFinishKey, DebugAssetCatalog.FacadeFinishKey, DebugAssetCatalog.FundamentFinishKey,
  ];

  /// <summary>Surfaces of features.</summary>
  private static readonly string[] FeatureSurfaces = [SurfacePatterns.StairsKey, SurfacePatterns.StairsEdgeKey, SurfacePatterns.LadderKey];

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
    string[] files = RoomFinishes.Select(key => SurfacePatterns.Of(key).File).ToArray();

    // Assert
    Assert.Equal(["Wallpaper.png", "Ceiling.png", "FloorWood.png", "Roof.png", "Facade.png", "Fundament.png"], files);
    Assert.DoesNotContain(SurfacePatterns.Plain.File, files);
  }

  /// <summary>
  /// Every surface of a feature has a pattern of its own.
  /// </summary>
  [Fact]
  public void Of_FeatureSurfaces_HaveTheirOwnPatterns()
  {
    // Act + Assert
    Assert.Equal(["Concrete.png", "StairsEdge.png", "PaintedSteel.png"], FeatureSurfaces.Select(key => SurfacePatterns.Of(key).File));
  }

  /// <summary>
  /// Finishes are tinted with their own colour, also those without a pattern, and stairs with that of the old realizer.
  /// </summary>
  [Fact]
  public void TintOf_IsTheSurfacesColor()
  {
    // Act + Assert
    Assert.All([.. RoomFinishes, "", "debug.fin.custom.#c3cad3", "test.unknown"],
               key => Assert.Equal(DebugAssetCatalog.FinishColor(key), SurfacePatterns.TintOf(key)));
    Assert.Equal(DebugAssetCatalog.StairsColor, SurfacePatterns.TintOf(SurfacePatterns.StairsKey));
  }

  /// <summary>
  /// The ladder is mostly paint in the ladder's colour, with some spots of brighter, bare metal.
  /// </summary>
  [Fact]
  public void Ladder_IsPaintInItsColorWithSomeMetal()
  {
    // Arrange
    SurfacePattern pattern = SurfacePatterns.Of(SurfacePatterns.LadderKey);
    Color tint = SurfacePatterns.TintOf(SurfacePatterns.LadderKey);
    Color[] color = Read(pattern, EnPatternMap.Color).Pixels, metalness = Read(pattern, EnPatternMap.Metalness).Pixels;

    // Act
    float metalShare = metalness.Count(pixel => pixel.R > byte.MaxValue / 2) / (float)metalness.Length;
    float paintShare = metalness.Count(pixel => pixel.R == 0) / (float)metalness.Length;
    float paint = (float)color.Where((_, index) => metalness[index].R == 0).Average(pixel => MathUtil.SRgbToLinear(pixel.R / 255.0f));
    float metal = (float)color.Where((_, index) => metalness[index].R == byte.MaxValue).Average(pixel => MathUtil.SRgbToLinear(pixel.R / 255.0f));

    // Assert
    Assert.InRange(metalShare, 0.002f, 0.1f);
    Assert.True(paintShare > 0.9f, $"Only {paintShare:P0} is paint.");
    Assert.True(metal > 1.5f * paint, $"Metal ({metal:0.00}) must be clearly brighter than paint ({paint:0.00}).");
    foreach ((byte actual, byte expected) in new[] { (tint.R, DebugAssetCatalog.LadderColor.R), (tint.G, DebugAssetCatalog.LadderColor.G), (tint.B, DebugAssetCatalog.LadderColor.B) })
      Assert.Equal(expected, 255.0f * MathUtil.LinearToSRgb(paint * MathUtil.SRgbToLinear(actual / 255.0f)), MaxPaintError);
  }

  /// <summary>
  /// The strip on the edge of a step has whole lines along it, the same on both halves: it is centred on the strip, whose
  /// middle is the image's upper edge.
  /// </summary>
  [Fact]
  public void StairsEdge_HasWholeLinesAlongIt()
  {
    // Arrange
    SurfacePattern pattern = SurfacePatterns.Of(SurfacePatterns.StairsEdgeKey);
    MipmapLevel image = Read(pattern, EnPatternMap.Color);
    int half = (int)MathF.Round(FeatureRectangles.EdgeDepth / 2 / pattern.SizeMetres * image.Height);

    // Act: Brightness of the rows from the front to the back of the strip.
    double[] rows = Enumerable.Range(-half, 2 * half).Select(row =>
    {
      int y = (row + image.Height) % image.Height;
      return image.Pixels.Skip(y * image.Width).Take(image.Width).Average(pixel => (double)pixel.R);
    }).ToArray();
    double middle = (rows.Min() + rows.Max()) / 2;
    int lines = rows.Zip(rows.Skip(1)).Count(pair => pair.First > middle && pair.Second <= middle);

    // Assert
    Assert.True(pattern.IsStrip, "The image must be centred on the strip.");
    Assert.Equal(3, lines);
    Assert.True(rows[0] > middle && rows[^1] > middle, "Neither edge may cut a line.");
    for (int row = 0; row < half; row++) Assert.Equal(rows[row], rows[^(row + 1)], 12.0);
  }

  /// <summary>
  /// No finish, any custom one and unknown ones get the plain pattern.
  /// </summary>
  [Theory]
  [InlineData("")]
  [InlineData("debug.fin.custom.#c3cad3")]
  [InlineData("debug.fin.custom.nonsense")]
  [InlineData("test.unknown")]
  public void Of_OtherFinishes_ArePlain(string finishKey) => Assert.Same(SurfacePatterns.Plain, SurfacePatterns.Of(finishKey));

  /// <summary>
  /// Every size fits into a chunk a whole number of times.
  /// </summary>
  [Fact]
  public void All_SizesDivideAChunk()
  {
    // Assert
    Assert.Equal(RoomFinishes.Length + FeatureSurfaces.Length + 1, SurfacePatterns.All.Count);
    Assert.All(SurfacePatterns.All, pattern =>
    {
      Assert.True(pattern.SizeMetres > 0, $"{pattern.File}: size {pattern.SizeMetres}.");
      Assert.True(ChunkSize % pattern.SizeMetres == 0, $"{pattern.File}: size {pattern.SizeMetres} doesn't divide {ChunkSize}.");
    });
  }

  /// <summary>
  /// Every pattern's image is copied next to the program, square and grey, and light unless it has a tint made for it. (Its sides are powers of two, or it couldn't
  /// be read.)
  /// </summary>
  [Fact]
  public void All_ImagesAreUsable()
  {
    foreach (SurfacePattern pattern in SurfacePatterns.All)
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
      // The tints of strip and ladder belong to their images; the ladder's colour is checked above.
      bool hasOwnTint = pattern == SurfacePatterns.Of(SurfacePatterns.LadderKey) || pattern == SurfacePatterns.Of(SurfacePatterns.StairsEdgeKey);
      Assert.True(hasOwnTint || brightness >= MinBrightness, $"{pattern.File} is too dark: {brightness:0.00}.");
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
    foreach (SurfacePattern pattern in SurfacePatterns.All)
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
    foreach (SurfacePattern pattern in SurfacePatterns.All)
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
    foreach (SurfacePattern pattern in SurfacePatterns.All.Where(pattern => pattern != SurfacePatterns.Plain && pattern.File != "Wallpaper.png"))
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

  /// <summary>How far the ladder's paint may be off its colour, 0 to 255.</summary>
  private const float MaxPaintError = 3.0f;

  /// <summary>Greatest sideways component of a pattern's average normal.</summary>
  private const float MaxTilt = 0.05f;

  /// <summary>Reads an image of a pattern, without its smaller versions.</summary>
  private static MipmapLevel Read(SurfacePattern pattern, EnPatternMap map)
  {
    string path = PatternImages.ResolvePath(PatternMaps.FileOf(pattern.File, map));
    Assert.True(PatternImages.TryRead(path, PatternMaps.KindOf(map), out IReadOnlyList<MipmapLevel>? levels, out string? problem), problem);
    return levels![0];
  }
}
