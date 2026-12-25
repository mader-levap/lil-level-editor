using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Repo;

/// <summary>
/// Tests of <see cref="RepoPaths"/>.
/// </summary>
public class RepoPathsTests
{
  /// <summary>Art, resources and assets mirror each other.</summary>
  [Fact]
  public void Files_MirrorEachOther()
  {
    // Arrange
    using var repo = new TestRepo();

    // Act, Assert
    Assert.Equal("Art/Test/Models/props/chair/chair.blend", repo.Paths.Show(repo.Paths.BlendFile(TestRepo.Chair)));
    Assert.Equal("LostInLimbo.LevelEditor.Game/Resources/Game/Test/Models/props/chair/chair.glb", repo.Paths.Show(repo.Paths.GlbFile(TestRepo.Chair)));
    Assert.Equal("LostInLimbo.LevelEditor.Game/Assets/Game/Test/Models/props/chair/chair.sdm3d", repo.Paths.Show(repo.Paths.AssetFile(TestRepo.Chair)));
    Assert.Equal("LostInLimbo.LevelEditor.Game/Assets/Game/Test/Materials/wood/plain/plain.sdmat", repo.Paths.Show(repo.Paths.AssetFile(TestRepo.Wood)));
    Assert.Equal("LostInLimbo.LevelEditor.Game/Assets/Game/Test/Materials/wood/plain/plain_color.sdtex", repo.Paths.Show(repo.Paths.ColorTextureFile(TestRepo.Wood)));
  }

  /// <summary>The root is found from any folder in it, and not from outside.</summary>
  [Fact]
  public void Find_GoesUp()
  {
    // Arrange
    using var repo = new TestRepo();

    // Act, Assert
    Assert.Equal(repo.Paths.Root, RepoPaths.Find(repo.Paths.Assets).Root);
    Assert.Throws<AssetGenException>(() => RepoPaths.Find(Path.GetPathRoot(repo.Paths.Root)!));
    Assert.Throws<AssetGenException>(() => new RepoPaths(repo.Paths.Assets));
  }

  /// <summary>Only files that are named after their folder are models; the others are told.</summary>
  [Fact]
  public void Locate_FindsModelsAndMisplacedFiles()
  {
    // Arrange
    using var repo = new TestRepo();
    repo.ExportChair("body");
    string wrong = Path.Combine(repo.Paths.ResourceFolder(TestRepo.Chair), "other.glb");
    TestRepo.Write(wrong, []);

    // Act
    var misplaced = new List<string>();
    IReadOnlyList<AssetLocation> found = RepoPaths.Locate(repo.Paths.ResourcesRoot, TestCatalogs.Theme, EnAssetGroup.Models, ".glb", misplaced);

    // Assert
    Assert.Equal([TestRepo.Chair], found);
    Assert.Equal([wrong], misplaced);
  }
}
