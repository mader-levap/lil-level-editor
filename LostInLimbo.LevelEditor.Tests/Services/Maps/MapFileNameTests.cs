using LostInLimbo.LevelEditor.Services.Maps;

namespace LostInLimbo.LevelEditor.Tests.Services.Maps;

/// <summary>
/// Headless tests for <see cref="MapFileName"/>.
/// </summary>
public sealed class MapFileNameTests
{
  /// <summary>
  /// Usable names get exactly one extension; a typed one (any case) and surrounding spaces are dropped.
  /// </summary>
  /// <param name="text">Typed name.</param>
  /// <param name="expected">Expected file name.</param>
  [Theory]
  [InlineData("level", "level.lilmap")]
  [InlineData("  level  ", "level.lilmap")]
  [InlineData("level.lilmap", "level.lilmap")]
  [InlineData("level.LILMAP", "level.lilmap")]
  [InlineData("my level.v2", "my level.v2.lilmap")]
  [InlineData("console", "console.lilmap")]
  public void TryCreate_UsableName_AddsOneExtension(string text, string expected)
  {
    // Act
    bool usable = MapFileName.TryCreate(text, out string? fileName, out string? problem);

    // Assert: Usable, no problem, one extension.
    Assert.True(usable);
    Assert.Equal(expected, fileName);
    Assert.Null(problem);
  }

  /// <summary>
  /// Blank names, names with invalid characters and names reserved by Windows are refused with a reason.
  /// </summary>
  /// <param name="text">Typed name.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData(".lilmap")]
  [InlineData("a/b")]
  [InlineData("a:b")]
  [InlineData("what?")]
  [InlineData("CON")]
  [InlineData("nul.txt")]
  [InlineData("com1.lilmap")]
  [InlineData("Lpt9")]
  public void TryCreate_UnusableName_ReportsProblem(string? text)
  {
    // Act
    bool usable = MapFileName.TryCreate(text, out string? fileName, out string? problem);

    // Assert: Refused with a reason.
    Assert.False(usable);
    Assert.Null(fileName);
    Assert.False(string.IsNullOrWhiteSpace(problem));
  }

  /// <summary>
  /// Map files are recognized by extension, ignoring case; the extension is dropped only when present.
  /// </summary>
  [Fact]
  public void IsMapFileAndWithoutExtension()
  {
    // Act + Assert: Recognition.
    Assert.True(MapFileName.IsMapFile("a.lilmap"));
    Assert.True(MapFileName.IsMapFile("a.LilMap"));
    Assert.False(MapFileName.IsMapFile("a.lilmap.tmp"));
    Assert.False(MapFileName.IsMapFile("a.txt"));

    // Act + Assert: Extension removal.
    Assert.Equal("a", MapFileName.WithoutExtension("a.LILMAP"));
    Assert.Equal("a.txt", MapFileName.WithoutExtension("a.txt"));
  }
}
