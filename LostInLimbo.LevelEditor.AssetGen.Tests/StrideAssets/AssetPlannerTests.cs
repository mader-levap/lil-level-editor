using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.StrideAssets;

/// <summary>
/// Tests of <see cref="AssetPlanner"/> on files.
/// </summary>
public class AssetPlannerTests
{
  /// <summary>A shared material, with a texture if there is an image.</summary>
  /// <param name="repo">Repository.</param>
  private static void CreateWood(TestRepo repo) => AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood));

  /// <summary>Replaces the slots of the chair in the catalog.</summary>
  /// <param name="repo">Repository.</param>
  /// <param name="slots">Slots.</param>
  private static void SetSlots(TestRepo repo, params string[] slots) =>
    repo.SetCatalog(TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset(slots))));

  /// <summary>
  /// The lines about slots in a model asset, each slot as one text with its id.
  /// </summary>
  /// <param name="repo">Repository.</param>
  /// <returns>Slots by name.</returns>
  private static Dictionary<string, string> SlotTexts(TestRepo repo)
  {
    string text = File.ReadAllText(repo.Paths.AssetFile(TestRepo.Chair)).ReplaceLineEndings("\n");
    string slots = text[(text.IndexOf("Materials:\n", StringComparison.Ordinal) + "Materials:\n".Length)..text.IndexOf("Modifiers", StringComparison.Ordinal)];
    const int linesPerSlot = 4;
    return slots.TrimEnd('\n').Split('\n').Chunk(linesPerSlot)
      .ToDictionary(lines => lines[1].Split("Name: ")[1], lines => string.Join('\n', lines));
  }

  /// <summary>A new model gets an asset with the slots of the catalog, and a line in RootAssets; the rest of the package file stays.</summary>
  [Fact]
  public void Plan_NewModel_CreatesAsset()
  {
    // Arrange
    using var repo = new TestRepo(TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("seat", "legs"))));
    repo.ExportChair("legs", "seat");

    // Act
    repo.UpdateAssets();

    // Assert
    ModelAssetInfo asset = AssetReader.ReadModel(repo.Paths.AssetFile(TestRepo.Chair));
    Assert.Equal(["seat", "legs"], asset.Slots);
    Assert.Equal(repo.Paths.GlbFile(TestRepo.Chair), asset.Source);
    Assert.True(asset.KeepsSize);
    Assert.Contains(new RootAssetInfo(asset.Id, TestRepo.Chair.Url), AssetReader.ReadRootAssets(repo.Paths.PackageFile));
    string package = File.ReadAllText(repo.Paths.PackageFile);
    Assert.Equal(TestRepo.Package.ReplaceLineEndings("\r\n") + $"    - {asset.Id}:{TestRepo.Chair.Url}\r\n", package);
  }

  /// <summary>Without an exported file nothing is created.</summary>
  [Fact]
  public void Plan_WithoutModelFile_ChangesNothing()
  {
    // Arrange
    using var repo = new TestRepo();

    // Act, Assert
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>Planning writes nothing, and a second run finds nothing to do.</summary>
  [Fact]
  public void Plan_SecondTime_ChangesNothing()
  {
    // Arrange
    using var repo = new TestRepo();
    repo.ExportChair("body");
    IReadOnlyDictionary<string, string> before = repo.Snapshot();

    // Act, Assert: Planning only.
    Assert.Equal(2, repo.PlanAssets().Count);
    Assert.Equal(before, repo.Snapshot());

    // Act, Assert: Written once.
    repo.UpdateAssets();
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>Slots with a material that doesn't exist yet have none; those with one refer to it.</summary>
  [Fact]
  public void Plan_NewSlot_RefersToSharedMaterial()
  {
    // Arrange
    using var repo = new TestRepo();
    SetSlots(repo, "seat");
    repo.ExportChair("seat");
    repo.UpdateAssets();
    CreateWood(repo);
    SetSlots(repo, "seat", "legs");

    // Act
    repo.UpdateAssets();

    // Assert
    Dictionary<string, string> slots = SlotTexts(repo);
    Assert.EndsWith("Material: null", slots["seat"]);
    string id = AssetReader.ReadMaterial(repo.Paths.AssetFile(TestRepo.Wood)).Id;
    Assert.EndsWith($"Material: {id}:{TestRepo.Wood.Url}", slots["legs"]);
    Assert.Contains(new RootAssetInfo(id, TestRepo.Wood.Url), AssetReader.ReadRootAssets(repo.Paths.PackageFile));
  }

  /// <summary>Changed slots leave the ids and everything set in Game Studio alone, and the line endings too.</summary>
  [Fact]
  public void Plan_ChangedSlots_KeepsTheRest()
  {
    // Arrange: Settings as made in Game Studio, in a file with other line endings.
    using var repo = new TestRepo();
    CreateWood(repo);
    SetSlots(repo, "seat", "legs");
    repo.ExportChair("seat", "legs");
    repo.UpdateAssets();
    string file = repo.Paths.AssetFile(TestRepo.Chair);
    File.WriteAllText(file, File.ReadAllText(file).ReplaceLineEndings("\n"));
    TestRepo.Replace(file, "PivotPosition: {X: 0.0, Y: 0.0, Z: 0.0}", "PivotPosition: {X: 0.0, Y: 1.5, Z: 0.0}");
    TestRepo.Replace(file, "Tags: []", "Tags:\n    - mine");
    Dictionary<string, string> before = SlotTexts(repo);
    string id = AssetReader.ReadModel(file).Id;

    // Act: One renamed, another order.
    SetSlots(repo, "feet", "seat");
    AssetChange change = Assert.Single(repo.UpdateAssets());

    // Assert
    Assert.Contains("\"legs\" renamed to \"feet\"", change.What);
    ModelAssetInfo asset = AssetReader.ReadModel(file);
    Assert.Equal(["feet", "seat"], asset.Slots);
    Assert.Equal(id, asset.Id);
    string text = File.ReadAllText(file);
    Assert.DoesNotContain("\r", text);
    Assert.Contains("Y: 1.5", text);
    Assert.Contains("- mine", text);
    Dictionary<string, string> after = SlotTexts(repo);
    Assert.Equal(before["seat"], after["seat"]);
    Assert.Equal(before["legs"].Replace("legs", "feet"), after["feet"]);

    // Act, Assert: One removed.
    SetSlots(repo, "seat");
    Assert.Equal("slot \"feet\" removed", Assert.Single(repo.UpdateAssets()).What);
    Assert.Equal(before["seat"], Assert.Single(SlotTexts(repo)).Value);
  }

  /// <summary>A material can be tinted, with and without a texture.</summary>
  /// <param name="hasImage">Whether there is an image.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void PlanMaterial_IsTintable(bool hasImage)
  {
    // Arrange
    using var repo = new TestRepo();
    if (hasImage) TestRepo.Write(repo.Paths.ColorImage(TestRepo.Wood), [0]);

    // Act
    CreateWood(repo);

    // Assert
    MaterialAssetInfo material = AssetReader.ReadMaterial(repo.Paths.AssetFile(TestRepo.Wood));
    Assert.True(material.IsTintable);
    Assert.Equal(hasImage, material.IsTextured);
    Assert.Equal(hasImage, File.Exists(repo.Paths.ColorTextureFile(TestRepo.Wood)));
    if (!hasImage) return;
    TextureAssetInfo texture = AssetReader.ReadTexture(repo.Paths.ColorTextureFile(TestRepo.Wood));
    Assert.Equal(repo.Paths.ColorImage(TestRepo.Wood), texture.Source);
    Assert.Contains($"{texture.Id}:{TestRepo.Wood.UrlOf("plain_color")}", File.ReadAllText(repo.Paths.AssetFile(TestRepo.Wood)));
  }

  /// <summary>An existing material belongs to the user.</summary>
  [Fact]
  public void PlanMaterial_Existing_IsRefused()
  {
    // Arrange
    using var repo = new TestRepo();
    CreateWood(repo);

    // Act, Assert
    Assert.Throws<AssetGenException>(() => new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood));
  }

  /// <summary>
  /// A file that can't be read completely stops the plan with its path. Stride reads it without an error and leaves something out,
  /// which would be lost after saving.
  /// </summary>
  /// <param name="old">Text of the file.</param>
  /// <param name="replacement">Text that makes it wrong.</param>
  [Theory]
  [InlineData("Id: ", "Id: x")]
  [InlineData("ScaleImport: 0.5", "ScaleImport: half")]
  [InlineData("Tags: []", "<<<<<<< HEAD")]
  public void Plan_BrokenAsset_IsRefused(string old, string replacement)
  {
    // Arrange
    using var repo = new TestRepo();
    repo.ExportChair("body");
    repo.UpdateAssets();
    string file = repo.Paths.AssetFile(TestRepo.Chair);
    TestRepo.Replace(file, "Skeleton: null", "ScaleImport: 0.5\r\nSkeleton: null");
    Assert.Empty(repo.PlanAssets());

    // Act
    TestRepo.Replace(file, old, replacement);

    // Assert
    Assert.Contains("chair.sdm3d", Assert.Throws<AssetGenException>(repo.PlanAssets).Message);
  }
}
