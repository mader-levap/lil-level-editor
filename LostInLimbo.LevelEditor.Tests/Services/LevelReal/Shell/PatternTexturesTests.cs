using LostInLimbo.LevelEditor.Services.LevelReal.Shell;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for reading many images at once with <see cref="PatternTextures.Read"/>. The textures themselves need a graphics device.
/// </summary>
public sealed class PatternTexturesTests
{
  /// <summary>
  /// Images keep their order, and are the same as when read one by one. A pattern without files gets stand-ins and is reported.
  /// </summary>
  [Fact]
  public void Read_ManyPatterns_KeepsOrder()
  {
    // Arrange
    string[] files = ["Home/Geometry/Paint.png", "Home/Geometry/Missing.png", "AdvPlaceholder/Geometry/Plain.png"];
    EnPatternMap[] maps = Enum.GetValues<EnPatternMap>();

    // Act
    (IReadOnlyList<PatternImage> images, IReadOnlyList<string> problems) = PatternTextures.Read(files);

    // Assert: Every image is where it belongs, with the pixels of its own file.
    Assert.Equal(files.SelectMany(file => maps.Select(map => (PatternMaps.FileOf(file, map), map))), images.Select(image => (image.File, image.Map)));
    var expectedProblems = new List<string>();
    foreach (PatternImage image in images)
    {
      IReadOnlyList<MipmapLevel>? expected = PatternImages.ReadMap(PatternImages.ResolvePath(image.File), image.Map, expectedProblems.Add);
      Assert.Equal(expected?.Count, image.Levels?.Count);
      if (expected != null) Assert.True(expected[0].Pixels.AsSpan().SequenceEqual(image.Levels![0].Pixels), image.File);
    }

    // Assert: Only the missing pattern is reported, all its images but the metalness, which may be missing.
    Assert.Equal(expectedProblems, problems);
    Assert.Equal(maps.Length - 1, problems.Count);
    Assert.All(problems, problem => Assert.Contains("Missing", problem));
  }

  /// <summary>
  /// Without patterns there is nothing to read.
  /// </summary>
  [Fact]
  public void Read_Nothing_IsEmpty()
  {
    // Act
    (IReadOnlyList<PatternImage> images, IReadOnlyList<string> problems) = PatternTextures.Read([]);

    // Assert
    Assert.Empty(images);
    Assert.Empty(problems);
  }
}
