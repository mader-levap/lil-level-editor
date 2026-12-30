using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="PatternImages"/>: files that can't be used are reported, never thrown.
/// </summary>
public sealed class PatternImagesTests : IDisposable
{
  /// <summary>Folder of the test files.</summary>
  private readonly string _folder = Directory.CreateTempSubdirectory("lil-patterns-").FullName;

  /// <summary>Deletes the test files.</summary>
  public void Dispose() => Directory.Delete(_folder, recursive: true);

  /// <summary>Writes a test file.</summary>
  private string Write(string name, byte[] content)
  {
    string path = Path.Combine(_folder, name);
    File.WriteAllBytes(path, content);
    return path;
  }

  /// <summary>Asserts that a file is refused, with a problem that names it.</summary>
  private static void AssertRefused(string path)
  {
    // Act
    bool isRead = PatternImages.TryRead(path, EnImageKind.Color, out IReadOnlyList<MipmapLevel>? levels, out string? problem);

    // Assert: No image, and a problem that names the file.
    Assert.False(isRead);
    Assert.Null(levels);
    Assert.Contains(Path.GetFileName(path), problem);
  }

  /// <summary>
  /// A missing file and a missing folder are reported.
  /// </summary>
  [Fact]
  public void TryRead_Missing_Reports()
  {
    // Act + Assert: Refused, whether only the file or its folder is missing.
    AssertRefused(Path.Combine(_folder, "Missing.png"));
    AssertRefused(Path.Combine(_folder, "nowhere", "Missing.png"));
  }

  /// <summary>
  /// An empty file, one that is no image, and one that breaks off after its header are reported.
  /// </summary>
  [Fact]
  public void TryRead_Damaged_Reports()
  {
    // Arrange: The third is a real pattern cut short.
    byte[] real = File.ReadAllBytes(PatternImages.ResolvePath("AdvPlaceholder/Geometry/Plain.png"));

    // Act + Assert: Refused.
    AssertRefused(Write("Empty.png", []));
    AssertRefused(Write("Text.png", "This is no image."u8.ToArray()));
    AssertRefused(Write("Short.png", real[..60]));
  }

  /// <summary>
  /// An image whose sides aren't powers of two is reported: it would have no complete set of mipmaps.
  /// </summary>
  [Fact]
  public void TryRead_OddSize_Reports()
  {
    // Arrange: A white PNG of 3 × 1 pixels.
    byte[] odd = Convert.FromBase64String(OddPng);

    // Act + Assert: Refused.
    AssertRefused(Write("Odd.png", odd));
  }

  /// <summary>
  /// A missing or damaged extra image is reported and replaced by one neutral pixel.
  /// </summary>
  [Theory]
  [InlineData(EnPatternMap.Normal, 128, 128, 255)]
  [InlineData(EnPatternMap.Roughness, 179, 179, 179)]
  [InlineData(EnPatternMap.Occlusion, 255, 255, 255)]
  [InlineData(EnPatternMap.Specular, 64, 64, 64)]
  public void ReadMap_UnusableExtraImage_GivesNeutralPixel(EnPatternMap map, byte red, byte green, byte blue)
  {
    foreach (string path in new[] { Path.Combine(_folder, "Missing.png"), Write("Text.png", "This is no image."u8.ToArray()) })
    {
      // Arrange
      var problems = new List<string>();

      // Act
      IReadOnlyList<MipmapLevel>? levels = PatternImages.ReadMap(path, map, problems.Add);

      // Assert: One neutral pixel, one problem that names the file.
      Assert.Equal([new Color(red, green, blue, byte.MaxValue)], Assert.Single(levels!).Pixels);
      Assert.Contains(Path.GetFileName(path), Assert.Single(problems));
    }
  }

  /// <summary>
  /// A missing color image is reported and has no stand-in, so the finish falls back to its flat color.
  /// </summary>
  [Fact]
  public void ReadMap_MissingColor_ReportsAndGivesNothing()
  {
    // Arrange
    var problems = new List<string>();

    // Act + Assert: No image, one problem.
    Assert.Null(PatternImages.ReadMap(Path.Combine(_folder, "Missing.png"), EnPatternMap.Color, problems.Add));
    Assert.Single(problems);
  }

  /// <summary>
  /// A pattern without a metalness image is normal and not reported; a damaged one is.
  /// </summary>
  [Fact]
  public void ReadMap_Metalness_IsOptional()
  {
    // Arrange
    var problems = new List<string>();

    // Act + Assert: No image either way; only the damaged one is a problem.
    Assert.Null(PatternImages.ReadMap(Path.Combine(_folder, "Missing_M.png"), EnPatternMap.Metalness, problems.Add));
    Assert.Empty(problems);
    Assert.Null(PatternImages.ReadMap(Write("Text_M.png", "This is no image."u8.ToArray()), EnPatternMap.Metalness, problems.Add));
    Assert.Single(problems);
  }

  /// <summary>
  /// The path is absolute and lies in the content folder.
  /// </summary>
  [Fact]
  public void ResolvePath_IsInTheContentFolder()
  {
    // Act
    string path = PatternImages.ResolvePath("Home/Geometry/Paint.png");

    // Assert: In the output folder of the application.
    Assert.True(Path.IsPathFullyQualified(path));
    Assert.Equal(Path.Combine(AppContext.BaseDirectory, "LevelContent", "Home", "Geometry", "Paint.png"), path);
  }

  /// <summary>White PNG of 3 × 1 pixels.</summary>
  private const string OddPng = "iVBORw0KGgoAAAANSUhEUgAAAAMAAAABCAIAAACUgoPjAAAAC0lEQVR4nGP4DwMALN0I+N7pE4kAAAAASUVORK5CYII=";
}
