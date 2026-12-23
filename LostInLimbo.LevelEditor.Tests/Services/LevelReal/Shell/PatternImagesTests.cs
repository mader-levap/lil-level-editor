using LostInLimbo.LevelEditor.Services.LevelReal.Shell;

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
    bool isRead = PatternImages.TryRead(path, out IReadOnlyList<MipmapLevel>? levels, out string? problem);

    // Assert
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
    byte[] real = File.ReadAllBytes(PatternImages.ResolvePath("Plain.png"));

    // Act + Assert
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

    // Act + Assert
    AssertRefused(Write("Odd.png", odd));
  }

  /// <summary>
  /// The path is absolute and lies in the content folder.
  /// </summary>
  [Fact]
  public void ResolvePath_IsInTheContentFolder()
  {
    // Act
    string path = PatternImages.ResolvePath("Plain.png");

    // Assert
    Assert.True(Path.IsPathFullyQualified(path));
    Assert.Equal(Path.Combine(AppContext.BaseDirectory, "LevelContent", "AdvPlaceholder", "Geometry", "Plain.png"), path);
  }

  /// <summary>White PNG of 3 × 1 pixels.</summary>
  private const string OddPng = "iVBORw0KGgoAAAANSUhEUgAAAAMAAAABCAIAAACUgoPjAAAAC0lEQVR4nGP4DwMALN0I+N7pE4kAAAAASUVORK5CYII=";
}
