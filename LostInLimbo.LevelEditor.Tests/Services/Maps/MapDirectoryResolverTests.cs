using LostInLimbo.LevelEditor.Services.Maps;

namespace LostInLimbo.LevelEditor.Tests.Services.Maps;

/// <summary>
/// Headless tests for <see cref="MapDirectoryResolver"/> over a made-up set of existing directories.
/// </summary>
public sealed class MapDirectoryResolverTests
{
  /// <summary>Default directory.</summary>
  private const string DefaultDirectory = @"C:\Users\me\Maps";

  /// <summary>Directories that exist in the made-up file system.</summary>
  private static readonly HashSet<string> Existing = new(StringComparer.OrdinalIgnoreCase)
  {
    @"D:\", @"D:\aa", @"D:\aa\bb", DefaultDirectory,
  };

  /// <summary>
  /// Resolves text against <see cref="Existing"/>.
  /// </summary>
  /// <param name="text">Typed text.</param>
  /// <returns>Resolution.</returns>
  private static MapDirectoryResolution Resolve(string? text) =>
    MapDirectoryResolver.Resolve(text, DefaultDirectory, Existing.Contains);

  /// <summary>
  /// An existing directory is used as is; quotes, a trailing separator and a bare drive are understood.
  /// </summary>
  /// <param name="text">Typed text.</param>
  /// <param name="expected">Expected directory.</param>
  [Theory]
  [InlineData(@"D:\aa\bb", @"D:\aa\bb")]
  [InlineData(@"  ""D:\aa\bb""  ", @"D:\aa\bb")]
  [InlineData(@"D:\aa\bb\", @"D:\aa\bb")]
  [InlineData(@"D:\aa\.\bb", @"D:\aa\bb")]
  [InlineData("D:", @"D:\")]
  [InlineData(@"D:\", @"D:\")]
  public void Resolve_Existing_NotCorrected(string text, string expected)
  {
    // Act
    MapDirectoryResolution result = Resolve(text);

    // Assert: Same directory, not corrected.
    Assert.Equal(new MapDirectoryResolution(expected, false), result);
  }

  /// <summary>
  /// A missing directory leads to its closest existing parent, however many levels are missing (also for a file path).
  /// </summary>
  /// <param name="text">Typed text.</param>
  /// <param name="expected">Expected directory.</param>
  [Theory]
  [InlineData(@"D:\aa\bb\cc", @"D:\aa\bb")]
  [InlineData(@"D:\aa\bb\cc\dd\ee", @"D:\aa\bb")]
  [InlineData(@"D:\aa\bb\level.lilmap", @"D:\aa\bb")]
  [InlineData(@"D:\zz", @"D:\")]
  public void Resolve_Missing_ClosestParent(string text, string expected)
  {
    // Act
    MapDirectoryResolution result = Resolve(text);

    // Assert: Parent, corrected.
    Assert.Equal(new MapDirectoryResolution(expected, true), result);
  }

  /// <summary>
  /// Text that leads to nothing (blank, relative, rooted without a drive, missing drive) gives the default directory.
  /// </summary>
  /// <param name="text">Typed text.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  [InlineData("maps")]
  [InlineData(@"aa\bb")]
  [InlineData(@"\aa")]
  [InlineData(@"Q:\aa\bb")]
  [InlineData("\"\"")]
  public void Resolve_Unusable_Default(string? text)
  {
    // Act
    MapDirectoryResolution result = Resolve(text);

    // Assert: The default directory, corrected.
    Assert.Equal(new MapDirectoryResolution(DefaultDirectory, true), result);
  }

  /// <summary>
  /// Environment variables in the text are expanded.
  /// </summary>
  [Fact]
  public void Resolve_EnvironmentVariable_Expanded()
  {
    // Arrange: The system drive root, typed through a variable every Windows machine has.
    string systemRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows))!;
    var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { systemRoot };

    // Act
    MapDirectoryResolution result = MapDirectoryResolver.Resolve(@"%SystemDrive%\", DefaultDirectory, existing.Contains);

    // Assert: The expanded root.
    Assert.Equal(new MapDirectoryResolution(systemRoot, false), result);
  }
}
