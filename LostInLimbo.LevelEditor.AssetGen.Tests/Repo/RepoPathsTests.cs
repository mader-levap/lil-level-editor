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
    Assert.Equal("LostInLimbo.LevelEditor.Game/Assets/Game/Test/Materials/wood/plain/plain_color.sdtex", repo.Paths.Show(repo.Paths.SharedMaterial(TestRepo.Wood).Color.TextureFile));
  }

  /// <summary>A material that belongs to a model is in its folder; a slot with the name of a shared material gets that one.</summary>
  [Fact]
  public void MaterialOf_IsSharedOrOwn()
  {
    // Arrange
    using var repo = new TestRepo();

    // Act
    MaterialPlace own = repo.Paths.MaterialOf(TestRepo.Chair, "body", null)!;

    // Assert
    Assert.Equal("LostInLimbo.LevelEditor.Game/Assets/Game/Test/Models/props/chair/chair_body.sdmat", repo.Paths.Show(own.AssetFile));
    Assert.Equal("LostInLimbo.LevelEditor.Game/Resources/Game/Test/Models/props/chair/chair_body_color.png", repo.Paths.Show(own.Color.File));
    Assert.Equal(["chair_body_color.png", "chair_body_normal.png", "chair_body_specular.png", "chair_body_metal.png", "chair_body_roughness.png", "chair_body_ao.png", "chair_body_emissive.png"],
      own.Images.Select(image => Path.GetFileName(image.File)));
    Assert.Equal(own.Images.Count, RepoPaths.ImageEndings.Count);
    Assert.False(own.IsShared);
    Assert.Equal(repo.Paths.SharedMaterial(TestRepo.Wood), repo.Paths.MaterialOf(TestRepo.Chair, "body", TestCatalogs.Wood));
    Assert.Null(repo.Paths.MaterialOf(TestRepo.Chair, "../body", null));
    Assert.Null(repo.Paths.MaterialOf(TestRepo.Chair, "body", "Wrong Id"));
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
