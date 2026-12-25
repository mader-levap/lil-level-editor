using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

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
    TestRepo.Write(repo.Paths.ColorImage(TestRepo.Wood), [0]);
    AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood));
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
    Assert.Equal(["props/chair: 12 triangles, slots body"], report.Models);
    Assert.Equal(before, repo.Snapshot());
    Assert.Empty(RepositoryChecks.CheckModels(repo.Paths, repo.Catalog(), repo.Catalog().Models).Findings);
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
      File.Delete(repo.Paths.ColorTextureFile(TestRepo.Wood));
      AssertFound(repo, true, "plain_color.sdtex", "no Stride asset");
    }
    // Image
    using (TestRepo repo = Good())
    {
      File.Delete(repo.Paths.ColorImage(TestRepo.Wood));
      AssertFound(repo, true, "plain_color.sdtex", "is missing");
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
}
