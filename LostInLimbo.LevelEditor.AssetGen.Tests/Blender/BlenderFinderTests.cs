using LostInLimbo.LevelEditor.AssetGen.Blender;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Blender;

/// <summary>
/// Tests of <see cref="BlenderFinder"/>.
/// </summary>
public sealed class BlenderFinderTests : IDisposable
{
  /// <summary>Folder with the versions.</summary>
  private readonly DirectoryInfo _programs = Directory.CreateTempSubdirectory("lil-assetgen-test-");

  /// <inheritdoc/>
  public void Dispose() => _programs.Delete(recursive: true);

  /// <summary>
  /// Creates a version.
  /// </summary>
  /// <param name="folder">Name of its folder.</param>
  /// <returns>Path of the program.</returns>
  private string Install(string folder)
  {
    string program = Path.Combine(_programs.FullName, folder, "blender.exe");
    TestRepo.Write(program, []);
    return program;
  }

  /// <summary>The newest version counts, compared as a version and not as text.</summary>
  [Fact]
  public void Find_TakesNewest()
  {
    // Arrange
    Install("Blender 5.3");
    string newest = Install("Blender 5.10");
    Install("Blender Launcher");
    Directory.CreateDirectory(Path.Combine(_programs.FullName, "Blender 6.0")); // uninstalled

    // Act, Assert
    Assert.Equal(newest, BlenderFinder.Find(null, _programs.FullName));
  }

  /// <summary>The variable goes first, and a wrong one is told.</summary>
  [Fact]
  public void Find_VariableGoesFirst()
  {
    // Arrange
    Install("Blender 5.3");
    string other = Install("Portable");

    // Act, Assert
    Assert.Equal(other, BlenderFinder.Find(other, _programs.FullName));
    Assert.Throws<AssetGenException>(() => BlenderFinder.Find("missing.exe", _programs.FullName));
  }

  /// <summary>Without Blender, the message says how to help.</summary>
  [Fact]
  public void Find_Nothing_IsRefused() =>
    Assert.Contains(BlenderFinder.PathVariable, Assert.Throws<AssetGenException>(() => BlenderFinder.Find("", _programs.FullName)).Message);
}
