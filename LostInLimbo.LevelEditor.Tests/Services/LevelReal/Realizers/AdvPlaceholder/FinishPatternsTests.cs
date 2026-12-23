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
      bool isRead = PatternImages.TryRead(PatternImages.ResolvePath(pattern.File), out IReadOnlyList<MipmapLevel>? levels, out string? problem);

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
}
