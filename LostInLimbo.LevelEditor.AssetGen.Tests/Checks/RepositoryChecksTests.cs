using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Checks;

/// <summary>
/// Tests of <see cref="RepositoryChecks"/>: the real files of this repository, a good one, and one wrong example for each check.
/// </summary>
public class RepositoryChecksTests
{
  /// <summary>
  /// A repository in which all is well: the chair with a shared material that has a texture.
  /// </summary>
  /// <returns>Repository.</returns>
  private static TestRepo Good()
  {
    var repo = new TestRepo(TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))));
    TestRepo.Write(repo.Paths.SharedMaterial(TestRepo.Wood).Color.File, [0]);
    AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood, MaterialNumbers.None));
    repo.ExportChair("body");
    repo.UpdateAssets();
    return repo;
  }

  /// <summary>
  /// Checks a repository.
  /// </summary>
  /// <param name="repo">Repository.</param>
  /// <returns>Findings.</returns>
  private static IReadOnlyList<Finding> Check(TestRepo repo) => RepositoryChecks.CheckAll(repo.Paths, repo.Catalog()).Findings;

  /// <summary>
  /// Checks that a certain finding is there.
  /// </summary>
  /// <param name="repo">Repository.</param>
  /// <param name="isError">Whether it is an error.</param>
  /// <param name="file">End of the file's path.</param>
  /// <param name="text">Part of the message.</param>
  private static void AssertFound(TestRepo repo, bool isError, string file, string text)
  {
    IReadOnlyList<Finding> findings = Check(repo);
    Assert.True(
      findings.Any(finding => finding.IsError == isError && finding.Subject.EndsWith(file, StringComparison.Ordinal) && finding.Message.Contains(text)),
      string.Join("\n", findings));
  }

  /// <summary>The files of this repository are right. If this fails, run the command <c>check</c>.</summary>
  [Fact]
  public void ThisRepository_HasNoErrors()
  {
    // Arrange
    RepoPaths paths = RepoPaths.Find(AppContext.BaseDirectory);
    Assert.NotEmpty(paths.Themes());

    // Act
    Finding[] errors = [.. paths.Themes()
      .SelectMany(theme => RepositoryChecks.CheckAll(paths, AssetCatalog.Read(paths, theme)).Findings)
      .Concat(SurfaceChecks.CheckAll(paths))
      .Where(finding => finding.IsError)];

    // Assert
    Assert.True(errors.Length == 0, string.Join("\n", errors.Select(error => error.ToString())));
  }

  /// <summary>Checks find nothing when all is well, and change nothing.</summary>
  [Fact]
  public void Good_HasNoFindings()
  {
    // Arrange
    using TestRepo repo = Good();
    IReadOnlyDictionary<string, string> before = repo.Snapshot();

    // Act
    CheckReport report = RepositoryChecks.CheckAll(repo.Paths, repo.Catalog());

    // Assert
    Assert.Empty(report.Findings);
    Assert.Equal("props/chair: 12 triangles, slots body", report.Models[0]);
    Assert.Equal(before, repo.Snapshot());
    Assert.Empty(RepositoryChecks.CheckModels(repo.Paths, repo.Catalog(), repo.Catalog().Models).Findings);
  }

  /// <summary>A model without a triangle budget is told, also before it exists, but only if the catalog has budgets at all.</summary>
  [Fact]
  public void MissingBudget_IsFound()
  {
    // Arrange
    using TestRepo repo = Good();
    ThmAsset chair = TestCatalogs.ChairAsset("body");
    ThmCatalogMeta lamps = new() { TriangleBudget = new Dictionary<string, int> { ["t.lamp"] = 300 } };

    // Act, Assert: No budgets, a budget for others, one for its tag, and one of its own.
    Assert.Empty(CheckWith(new ThmCatalogMeta { TextureRes = 128 }, chair));
    Finding finding = Assert.Single(CheckWith(lamps, chair));
    Assert.False(finding.IsError, "only a warning");
    Assert.Contains("\"props/chair\" has no triangle budget", finding.Message);
    Assert.Empty(CheckWith(lamps, chair with { Tags = ["t.lamp"] }));
    Assert.Empty(CheckWith(lamps, chair with { Meta = new ThmAssetMeta { Triangles = 500 } }));
    // Act, Assert: Before the export.
    File.Delete(repo.Paths.GlbFile(TestRepo.Chair));
    Assert.Contains(CheckWith(lamps, chair), found => found.Message.Contains("has no triangle budget"));

    IReadOnlyList<Finding> CheckWith(ThmCatalogMeta meta, ThmAsset asset)
    {
      repo.SetCatalog(TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, asset)) with { Meta = meta });
      return Check(repo);
    }
  }

  /// <summary>The resolution is measured with the color image of a shared material and with that of the model's own.</summary>
  /// <param name="isShared">Whether the material is shared.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Resolution_IsChecked(bool isShared)
  {
    // Arrange
    using TestRepo repo = isShared ? Good() : GoodWithOwnMaterial().Repo;
    string? shared = isShared ? TestCatalogs.Wood : null;
    MaterialPlace place = repo.Paths.MaterialOf(TestRepo.Chair, "body", shared)!;
    TestRepo.Write(place.Color.File, TestRepo.Png(1024, 1024));

    // Act, Assert: Without and with a wanted resolution.
    Assert.Empty(Check(repo));
    repo.SetCatalog(TestCatalogs.Data(shared, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))) with { Meta = new ThmCatalogMeta { TextureRes = 128 } });
    AssertFound(repo, false, "chair.glb", Path.GetFileName(place.Color.File));
    Assert.Contains($"body: {Path.GetFileName(place.Color.File)}, 1024 x 1024, ", RepositoryChecks.CheckAll(repo.Paths, repo.Catalog()).Models[1]);
  }

  /// <summary>Images of shared materials that looks put into a slot are found too. A look without one has only a color.</summary>
  [Fact]
  public void MappedSlots_HasImagesOfLooks()
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body") with
    {
      Variants =
      [
        new ThmVariant { Tags = ["w.worn"], Materials = new Dictionary<string, string> { ["body"] = "test.worn" } },
        new ThmVariant { Tags = ["c.red"], Materials = new Dictionary<string, string> { ["body"] = "test.red" } },
      ],
    }));
    data = data with
    {
      Materials = new Dictionary<string, ThmMaterial>(data.Materials)
      {
        ["test.worn"] = new() { Params = new Dictionary<string, string> { [AssetCatalog.SharedMaterialParameter] = "wood/worn" } },
        ["test.red"] = new() { Params = new Dictionary<string, string> { ["color"] = "#FF0000" } },
      },
    };
    using var repo = new TestRepo(data);
    TestRepo.Write(repo.Paths.SharedMaterial(TestRepo.Wood).Color.File, TestRepo.Png(64, 64));
    TestRepo.Write(repo.Paths.SharedMaterial(new AssetLocation(TestCatalogs.Theme, EnAssetGroup.Materials, "wood/worn")).Color.File, TestRepo.Png(128, 32));
    TestRepo.Write(repo.Paths.OwnMaterial(TestRepo.Chair, "body")!.Color.File, TestRepo.Png(8, 8));

    // Act
    MappedSlots mapped = RepositoryChecks.FindMappedSlots(repo.Paths, repo.Catalog().Models[0]);

    // Assert
    Assert.Equal([new ColorImage("plain_color.png", 64, 64), new ColorImage("worn_color.png", 128, 32)], mapped.ColorImages["body"]);
  }

  /// <summary>Files that are missing.</summary>
  [Fact]
  public void MissingFiles_AreFound()
  {
    // Model
    using (TestRepo repo = Good())
    {
      File.Delete(repo.Paths.GlbFile(TestRepo.Chair));
      AssertFound(repo, false, "chair.glb", "There is no model yet");
      AssertFound(repo, true, "chair.sdm3d", "is missing");
    }
    // Model asset
    using (TestRepo repo = Good())
    {
      File.Delete(repo.Paths.AssetFile(TestRepo.Chair));
      AssertFound(repo, true, "chair.sdm3d", "no Stride asset");
      AssertFound(repo, true, ".sdpkg", $"{TestRepo.Chair.Url}, which doesn't exist");
    }
    // Material
    using (TestRepo repo = Good())
    {
      File.Delete(repo.Paths.AssetFile(TestRepo.Wood));
      AssertFound(repo, true, "plain.sdmat", "The material is missing");
    }
    // Texture asset
    using (TestRepo repo = Good())
    {
      File.Delete(repo.Paths.SharedMaterial(TestRepo.Wood).Color.TextureFile);
      AssertFound(repo, true, "plain_color.sdtex", "no Stride asset");
    }
    // Image
    using (TestRepo repo = Good())
    {
      File.Delete(repo.Paths.SharedMaterial(TestRepo.Wood).Color.File);
      AssertFound(repo, true, "plain_color.sdtex", "is missing");
    }
  }

  /// <summary>
  /// A repository in which all is well: the chair with a material of its own.
  /// </summary>
  /// <returns>Repository, and the files of the material.</returns>
  private static (TestRepo Repo, MaterialPlace Own) GoodWithOwnMaterial()
  {
    var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    TestRepo.Write(own.Color.File, [0]);
    repo.ExportChair("body");
    repo.UpdateAssets();
    return (repo, own);
  }

  /// <summary>The material of a single model is checked like a shared one, and has to be in its slot.</summary>
  [Fact]
  public void OwnMaterial_IsChecked()
  {
    // Nothing wrong
    (TestRepo repo, MaterialPlace own) = GoodWithOwnMaterial();
    using (repo) Assert.Empty(Check(repo));
    // Material
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      File.Delete(own.AssetFile);
      AssertFound(repo, true, "chair_body.sdmat", "The image has no material");
    }
    // Texture asset
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      File.Delete(own.Color.TextureFile);
      AssertFound(repo, true, "chair_body_color.sdtex", "no Stride asset");
    }
    // Slot
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      TestRepo.Replace(repo.Paths.AssetFile(TestRepo.Chair), $"Material: {AssetReader.ReadMaterial(own.AssetFile).Id}:{own.Url}", "Material: null");
      AssertFound(repo, true, "chair.sdm3d", "Its slot \"body\" is empty");
    }
    // Texture coordinates
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      var file = new TestGlb();
      file.AddBox(new(-0.25f, -0.25f, 0f), new(0.25f, 0.25f, 1f), "body", hasTexCoords: false);
      TestRepo.Write(repo.Paths.GlbFile(TestRepo.Chair), file.ToBytes());
      AssertFound(repo, true, "chair.glb", "no texture coordinates");
    }
    // Normal map that isn't in the material yet
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      TestRepo.Write(own.Normal.File, [0]);
      AssertFound(repo, true, "chair_body.sdmat", "It has no normal map");
      AssertFound(repo, true, "chair_body_normal.sdtex", "no Stride asset");
      repo.UpdateAssets();
      Assert.Empty(Check(repo));
      // Stride's default setting
      TestRepo.Replace(own.Normal.TextureFile, "InvertY: false", "InvertY: true");
      AssertFound(repo, true, "chair_body_normal.sdtex", "InvertY off");
    }
    // Mirrored below a normal map
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      TestRepo.Write(own.Normal.File, [0]);
      var file = new TestGlb();
      file.AddBox(new(-0.25f, -0.25f, 0f), new(0.25f, 0.25f, 1f), "body", isMirrored: true);
      TestRepo.Write(repo.Paths.GlbFile(TestRepo.Chair), file.ToBytes());
      AssertFound(repo, true, "chair.glb", "mirrored on the image");
    }
    // Names that fit no slot
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      TestRepo.Write(own.Color.File.Replace("body", "leg"), [0]);
      AssertFound(repo, false, "chair_leg_color.png", "No slot of the model uses it");
    }
    // The catalog names a shared material instead
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      repo.SetCatalog(TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))));
      AssertFound(repo, false, "chair_body_color.png", "No slot of the model uses it");
      AssertFound(repo, false, "chair_body.sdmat", "No slot of the model uses it");
    }
  }

  /// <summary>Specular, metal, roughness and occlusion maps that aren't used, or in a wrong way.</summary>
  [Fact]
  public void SurfaceMaps_AreChecked()
  {
    // Not in the material yet
    (TestRepo repo, MaterialPlace own) = GoodWithOwnMaterial();
    using (repo)
    {
      TestRepo.Write(own.Specular.File, [0]);
      TestRepo.Write(own.Roughness.File, [0]);
      TestRepo.Write(own.Occlusion.File, [0]);
      AssertFound(repo, true, "chair_body.sdmat", "It has no specular map");
      AssertFound(repo, true, "chair_body.sdmat", "It has no roughness map");
      AssertFound(repo, true, "chair_body.sdmat", "It has no ambient occlusion map");
      AssertFound(repo, true, "chair_body_ao.sdtex", "no Stride asset");
      repo.UpdateAssets();
      Assert.Empty(Check(repo));
      // Roughness used as glossiness
      TestRepo.Replace(own.AssetFile, "Invert: true", "Invert: false");
      AssertFound(repo, true, "chair_body.sdmat", "It has no roughness map");
      TestRepo.Replace(own.AssetFile, "Invert: false", "Invert: true");
      // Imported as a color
      TestRepo.Replace(own.Occlusion.TextureFile, "!GrayscaleTextureType {}", "!ColorTextureType {}");
      AssertFound(repo, true, "chair_body_ao.sdtex", "type Grayscale");
    }
    // Specular and metal
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      TestRepo.Write(own.Metal.File, [0]);
      AssertFound(repo, true, "chair_body.sdmat", "It has no metal map");
      TestRepo.Write(own.Specular.File, [0]);
      AssertFound(repo, true, "chair_body_specular.png", "Stride takes only one of them");
    }
    // Texture coordinates, also without a color image
    (repo, own) = GoodWithOwnMaterial();
    using (repo)
    {
      File.Delete(own.Color.File);
      File.Delete(own.AssetFile);
      TestRepo.Write(own.Occlusion.File, [0]);
      var file = new TestGlb();
      file.AddBox(new(-0.25f, -0.25f, 0f), new(0.25f, 0.25f, 1f), "body", hasTexCoords: false);
      TestRepo.Write(repo.Paths.GlbFile(TestRepo.Chair), file.ToBytes());
      AssertFound(repo, true, "chair.glb", "no texture coordinates");
    }
  }

  /// <summary>A shared material that can't be damaged, and a wear that the catalog doesn't have.</summary>
  [Fact]
  public void Wear_IsChecked()
  {
    // Arrange
    using TestRepo repo = Good();

    // Act, Assert: The material lacks what the editor needs.
    TestRepo.Replace(repo.Paths.SharedMaterial(TestRepo.Wood).AssetFile, "Emissive: !WearFeature {}", string.Empty);
    AssertFound(repo, true, "plain.sdmat", "can't damage it");
    repo.UpdateAssets();
    Assert.Empty(Check(repo));

    // Act, Assert: A typo.
    WriteBark(repo);
    repo.SetCatalog(Worn.WithWear("barc"));
    AssertFound(repo, true, RepoPaths.AssetsFile, "materials/test.wood: it has the wear \"barc\"");

    // Act, Assert: Upper and lower case make no difference in keys.
    repo.SetCatalog(Worn.WithWear("BARK"));
    Assert.DoesNotContain(Check(repo), finding => finding.Message.Contains("wearSets"));
  }

  /// <summary>Each image of a wear set has to be there, also when only its case is wrong, and to be as large as the catalog says.</summary>
  /// <param name="ending">End of the name of an image.</param>
  [Theory]
  [InlineData("_mask")]
  [InlineData("_color")]
  [InlineData("_normal")]
  public void WearImages_AreChecked(string ending)
  {
    // Arrange: A wear set with all its images.
    using TestRepo repo = Good();
    repo.SetCatalog(Worn.WithWear());
    WriteBark(repo);
    string name = $"bark{ending}.png", file = Path.Combine(BarkFolder(repo), name);
    Assert.DoesNotContain(Check(repo), IsAboutWear);

    // Act, Assert: Too large, not square, and no image at all.
    foreach ((int width, int height) in new[] { (32, 32), (16, 8), (8, 16) })
    {
      TestRepo.Write(file, TestRepo.Png(width, height));
      AssertFound(repo, true, name, $"has {width} x {height} pixels, but \"textureSize\" of wearSets/bark says 16 x 16");
    }
    TestRepo.Write(file, [0]);
    AssertFound(repo, true, name, "no PNG");

    // Act, Assert: Missing, and there in capitals.
    File.Delete(file);
    AssertFound(repo, true, RepoPaths.AssetsFile, "there is no image");
    TestRepo.Write(Path.Combine(BarkFolder(repo), name.ToUpperInvariant()), TestRepo.Png(16, 16));
    AssertFound(repo, true, RepoPaths.AssetsFile, name);

    // Act, Assert: No folder.
    Directory.Delete(BarkFolder(repo), recursive: true);
    Assert.Equal(3, Check(repo).Count(finding => finding.IsError && finding.Message.Contains("there is no image")));

    static bool IsAboutWear(Finding finding) => finding.Message.Contains("wearSets") || finding.Message.Contains("PNG");
  }

  /// <summary>Data of <see cref="Good"/>, for a wear.</summary>
  private static ThmAssets Worn => TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));

  /// <summary>Folder with the images of the wear set <c>bark</c>.</summary>
  private static string BarkFolder(TestRepo repo) => Path.Combine(repo.Paths.ResourcesRoot, "Wear", "bark");

  /// <summary>Writes the images of the wear set <c>bark</c> as its catalog wants them.</summary>
  private static void WriteBark(TestRepo repo)
  {
    foreach (string ending in new[] { "_mask", "_color", "_normal" }) TestRepo.Write(Path.Combine(BarkFolder(repo), $"bark{ending}.png"), TestRepo.Png(16, 16));
  }

  /// <summary>A material that is transparent although the catalog doesn't say so, and the other way round, whether it is shared or not.</summary>
  /// <param name="isShared">Whether it is shared.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Transparency_IsChecked(bool isShared)
  {
    // Arrange
    string? shared = isShared ? TestCatalogs.Wood : null;
    ThmAssets opaque = TestCatalogs.Data(shared, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    using TestRepo repo = isShared ? Good() : GoodWithOwnMaterial().Repo;
    string file = repo.Paths.MaterialOf(TestRepo.Chair, "body", shared)!.AssetFile;
    Assert.Empty(Check(repo));

    // Act, Assert: The catalog wants glass.
    repo.SetCatalog(opaque.With((MaterialNumbers.OpacityParameter, "0.3")));
    AssertFound(repo, true, Path.GetFileName(file), "It is opaque");

    // Act, Assert: Made again it is right.
    File.Delete(file);
    if (isShared) AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood, repo.Catalog().NumbersOf(TestRepo.Wood)));
    repo.UpdateAssets();
    Assert.DoesNotContain(Check(repo), finding => finding.Subject.EndsWith(".sdmat"));

    // Act, Assert: Shared glass needs the setting for wear, too. The material of a single model never has it.
    if (isShared)
    {
      TestRepo.Replace(file, "ClearCoat: !GlassWearFeature {}", string.Empty);
      AssertFound(repo, true, Path.GetFileName(file), "can't damage it");
      repo.UpdateAssets();
    }
    Assert.DoesNotContain(Check(repo), finding => finding.Subject.EndsWith(".sdmat"));

    // Act, Assert: The catalog wants no glass any more.
    repo.SetCatalog(opaque);
    AssertFound(repo, true, Path.GetFileName(file), "It is transparent");
  }

  /// <summary>Frost and opacity have to be those of the catalog, whether the material is shared or not.</summary>
  /// <param name="isShared">Whether it is shared.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void FrostAndNumbers_AreChecked(bool isShared)
  {
    // Arrange: Clear glass.
    string? shared = isShared ? TestCatalogs.Wood : null;
    ThmAssets opaque = TestCatalogs.Data(shared, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    using TestRepo repo = isShared ? Good() : GoodWithOwnMaterial().Repo;
    string file = repo.Paths.MaterialOf(TestRepo.Chair, "body", shared)!.AssetFile, name = Path.GetFileName(file);
    repo.SetCatalog(opaque.With((MaterialNumbers.OpacityParameter, "0.3")));
    File.Delete(file);
    if (isShared) AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood, repo.Catalog().NumbersOf(TestRepo.Wood)));
    repo.UpdateAssets();

    // Act, Assert: The catalog has another opacity.
    repo.SetCatalog(opaque.With((MaterialNumbers.OpacityParameter, "0.7")));
    AssertFound(repo, true, name, "Its opacity is 0.3, but the catalog says 0.7");

    // Act, Assert: The catalog wants frost, and the command adds it.
    repo.SetCatalog(opaque.With((MaterialNumbers.OpacityParameter, "0.3"), (MaterialNumbers.FrostParameter, "0.5")));
    AssertFound(repo, true, name, "shows sharply");
    repo.UpdateAssets();
    Assert.DoesNotContain(Check(repo), finding => finding.Subject.EndsWith(".sdmat"));

    // Act, Assert: Another frost, then none.
    repo.SetCatalog(opaque.With((MaterialNumbers.OpacityParameter, "0.3"), (MaterialNumbers.FrostParameter, "0.8")));
    AssertFound(repo, true, name, "Its frost is 0.5, but the catalog says 0.8");
    repo.SetCatalog(opaque.With((MaterialNumbers.OpacityParameter, "0.3")));
    AssertFound(repo, true, name, "It blurs what is behind it");
  }

  /// <summary>Glow and metalness have to be those of the catalog.</summary>
  [Fact]
  public void GlowAndMetal_AreChecked()
  {
    // Arrange
    ThmAssets dark = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    using TestRepo repo = Good();
    string file = repo.Paths.SharedMaterial(TestRepo.Wood).AssetFile, name = Path.GetFileName(file);

    // Act, Assert: The catalog wants glow, and the command adds it.
    repo.SetCatalog(dark.With((MaterialNumbers.GlowParameter, "0.5")));
    AssertFound(repo, true, name, "doesn't glow in its own color");
    repo.UpdateAssets();
    Assert.Empty(Check(repo));

    // Act, Assert: Another glow, then none.
    repo.SetCatalog(dark.With((MaterialNumbers.GlowParameter, "0.8")));
    AssertFound(repo, true, name, "Its glow is 0.5, but the catalog says 0.8");
    repo.SetCatalog(dark);
    AssertFound(repo, true, name, "It glows in its own color");

    // Act, Assert: The catalog wants metal. The command doesn't change a number that is there.
    repo.SetCatalog(dark.With((MaterialNumbers.GlowParameter, "0.5"), (MaterialNumbers.MetalParameter, "1")));
    AssertFound(repo, true, name, "Its metal is 0, but the catalog says 1");
    File.Delete(file);
    AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood, repo.Catalog().NumbersOf(TestRepo.Wood)));
    repo.SetCatalog(dark.With((MaterialNumbers.GlowParameter, "0.5")));
    AssertFound(repo, true, name, "It is metal");
  }

  /// <summary>The images have to be as large as the catalog says. The command scales those of the usual size, but no others.</summary>
  [Fact]
  public void Repeat_IsChecked()
  {
    // Arrange
    ThmAssets plain = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    using TestRepo repo = Good();
    string name = Path.GetFileName(repo.Paths.SharedMaterial(TestRepo.Wood).AssetFile);

    // Act, Assert: The catalog wants smaller images, and the command makes them so.
    repo.SetCatalog(plain.With((MaterialNumbers.RepeatParameter, "0.5")));
    AssertFound(repo, true, name, "Its images cover 1 m, but by the repeat of the catalog they should cover 0.5 m");
    repo.UpdateAssets();
    Assert.Empty(Check(repo));

    // Act, Assert: Another size, then the usual one. Somebody may have set it on purpose, so it stays.
    repo.SetCatalog(plain.With((MaterialNumbers.RepeatParameter, "0.2")));
    repo.UpdateAssets();
    AssertFound(repo, true, name, "Its images cover 0.5 m, but by the repeat of the catalog they should cover 0.2 m");
    repo.SetCatalog(plain);
    AssertFound(repo, true, name, "they should cover 1 m");
  }

  /// <summary>Whether the image tints or lies over the color has to be as the catalog says, and the texture of a print has to keep its colors.</summary>
  [Fact]
  public void Print_IsChecked()
  {
    // Arrange
    ThmAssets plain = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    ThmAssets printed = plain.With((MaterialNumbers.PrintedParameter, "true"));
    using TestRepo repo = Good();
    MaterialPlace place = repo.Paths.SharedMaterial(TestRepo.Wood);
    (string material, string texture) = (Path.GetFileName(place.AssetFile), Path.GetFileName(place.Color.TextureFile));

    // Act, Assert: Material and texture are for an image that is tinted.
    repo.SetCatalog(printed);
    AssertFound(repo, true, material, "Its color tints its image, but the catalog says that it is printed");
    AssertFound(repo, true, texture, "with PremultiplyAlpha off");

    // Act, Assert: Both are made again.
    File.Delete(place.AssetFile);
    File.Delete(place.Color.TextureFile);
    AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood, repo.Catalog().NumbersOf(TestRepo.Wood)));
    Assert.DoesNotContain(Check(repo), finding => finding.Message.Contains("print") || finding.Message.Contains("tint"));

    // Act, Assert: The other way round.
    repo.SetCatalog(plain);
    AssertFound(repo, true, material, "Its image lies over its color like a print, but the catalog doesn't say that it is printed");
  }

  /// <summary>An emissive map that isn't used, or imported in a wrong way.</summary>
  [Fact]
  public void EmissiveMap_IsChecked()
  {
    // Arrange
    (TestRepo repo, MaterialPlace own) = GoodWithOwnMaterial();
    using (repo)
    {
      // Act, Assert: Not in the material yet.
      TestRepo.Write(own.Emissive.File, [0]);
      AssertFound(repo, true, "chair_body.sdmat", "It has no emissive map");
      AssertFound(repo, true, "chair_body_emissive.sdtex", "no Stride asset");
      repo.UpdateAssets();
      Assert.Empty(Check(repo));

      // Act, Assert: Imported as plain numbers.
      TestRepo.Replace(own.Emissive.TextureFile, "!ColorTextureType\r\n    ColorKeyColor: {R: 255, G: 0, B: 255, A: 255}", "!GrayscaleTextureType {}");
      AssertFound(repo, true, "chair_body_emissive.sdtex", "type Color");
    }
  }

  /// <summary>Images that are expected but missing are told, but are no finding: the description may say that they aren't needed.</summary>
  [Fact]
  public void MissingImages_AreTold()
  {
    // Arrange
    (TestRepo repo, MaterialPlace own) = GoodWithOwnMaterial();
    using (repo)
    {
      // Act, Assert: Only the color is there.
      string line = RepositoryChecks.CheckAll(repo.Paths, repo.Catalog()).Models[1];
      Assert.Contains("body: no image for normal, specular or metal, roughness, ao.", line);

      // Act, Assert: All are there; metal stands in for specular.
      foreach (ImagePlace image in new[] { own.Normal, own.Metal, own.Roughness, own.Occlusion }) TestRepo.Write(image.File, [0]);
      repo.UpdateAssets();
      CheckReport report = RepositoryChecks.CheckAll(repo.Paths, repo.Catalog());
      Assert.Empty(report.Findings);
      Assert.Single(report.Models);
    }
  }

  /// <summary>Assets that Stride wouldn't compile, without a word.</summary>
  [Fact]
  public void MissingInRootAssets_IsFound()
  {
    // Arrange
    using TestRepo repo = Good();
    File.WriteAllText(repo.Paths.PackageFile, TestRepo.Package);

    // Act, Assert
    AssertFound(repo, true, "chair.sdm3d", "not in RootAssets");
    AssertFound(repo, true, "plain.sdmat", "not in RootAssets");
  }

  /// <summary>Assets that don't fit the catalog or the file.</summary>
  [Fact]
  public void WrongAssets_AreFound()
  {
    // Slots
    using (TestRepo repo = Good())
    {
      TestRepo.Replace(repo.Paths.AssetFile(TestRepo.Chair), "Name: body", "Name: seat");
      AssertFound(repo, true, "chair.sdm3d", "Its slots are seat, those of the catalog body");
    }
    // Source
    using (TestRepo repo = Good())
    {
      TestRepo.Replace(repo.Paths.AssetFile(TestRepo.Chair), "chair.glb", "table.glb");
      AssertFound(repo, true, "chair.sdm3d", "table.glb, but should be");
    }
    // Pivot
    using (TestRepo repo = Good())
    {
      TestRepo.Replace(repo.Paths.AssetFile(TestRepo.Chair), "PivotPosition: {X: 0.0", "PivotPosition: {X: 1.0");
      AssertFound(repo, false, "chair.sdm3d", "scales or moves");
    }
    // Tint
    using (TestRepo repo = Good())
    {
      TestRepo.Replace(repo.Paths.AssetFile(TestRepo.Wood), "Operator: Multiply", "Operator: Add");
      AssertFound(repo, true, "plain.sdmat", "can't be tinted");
    }
    // Not readable
    using (TestRepo repo = Good())
    {
      TestRepo.Write(repo.Paths.AssetFile(TestRepo.Chair), "nonsense"u8.ToArray());
      TestRepo.Write(repo.Paths.GlbFile(TestRepo.Chair), "nonsense"u8.ToArray());
      AssertFound(repo, true, "chair.sdm3d", "can't be read");
      AssertFound(repo, true, "chair.glb", "no .glb file");
    }
  }

  /// <summary>Assets with the same name, also of another kind: Stride gives one of them another URL.</summary>
  [Fact]
  public void SameNames_AreFound()
  {
    // Arrange
    using TestRepo repo = Good();
    TestRepo.Write(Path.ChangeExtension(repo.Paths.AssetFile(TestRepo.Chair), ".sdtex"), [0]);

    // Act, Assert
    AssertFound(repo, true, "chair.sdm3d", "chair.sdm3d, chair.sdtex");
  }

  /// <summary>Models and materials that the catalog doesn't name, and files with the wrong name.</summary>
  [Fact]
  public void Leftovers_AreFound()
  {
    // Arrange
    using TestRepo repo = Good();
    TestRepo.Write(Path.Combine(repo.Paths.ResourceFolder(TestRepo.Chair), "copy.glb"), [0]);

    // Act, Assert
    AssertFound(repo, false, "copy.glb", "isn't named after its folder");

    // Arrange: A catalog that names nothing.
    repo.SetCatalog(TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body") with { Model = null })));

    // Act, Assert
    AssertFound(repo, false, "chair.glb", "No asset of the catalog names this model");
    AssertFound(repo, false, "plain.sdmat", "No material of the catalog names this one");
  }

  /// <summary>Problems of the catalog, and of the model file, are part of the report.</summary>
  [Fact]
  public void CatalogAndModel_AreChecked()
  {
    // Arrange
    using TestRepo repo = Good();
    repo.ExportChair("wrong");
    repo.SetCatalog(TestCatalogs.Data("Wrong Id",
      (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")), ("test.other", TestCatalogs.ChairAsset("other"))));

    // Act, Assert
    AssertFound(repo, true, "_assets.json", "not written like an id");
    AssertFound(repo, true, "_assets.json", "different slots");
    AssertFound(repo, true, "chair.glb", "\"wrong\" is no slot");
  }

  /// <summary>When the catalog is split into several files, a problem names the one that has the entry.</summary>
  [Fact]
  public void SplitCatalog_ProblemNamesTheFile()
  {
    // Arrange: The material in a file of its own.
    const string part = "_assets-materials.json";
    using TestRepo repo = Good();
    repo.SetCatalog(TestCatalogs.Data("Wrong Id",
      (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")), ("test.other", TestCatalogs.ChairAsset("other"))));
    repo.SplitMaterials(part);

    // Act, Assert: The material there, the assets in the main file.
    AssertFound(repo, true, part, "not written like an id");
    AssertFound(repo, true, RepoPaths.AssetsFile, "different slots");
  }
}
