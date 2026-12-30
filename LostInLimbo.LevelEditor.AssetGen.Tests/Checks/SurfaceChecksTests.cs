using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Checks;

/// <summary>
/// Tests of <see cref="SurfaceChecks"/> and of <see cref="AssetPlanner.PlanSurfaces"/>, which creates what they ask for.
/// </summary>
public class SurfaceChecksTests
{
  /// <summary>Images from the folder of all images, and what each is for.</summary>
  private static readonly (string Image, EnSurfaceImage Kind)[] Images =
  [
    ("Any/Geometry/Tile", EnSurfaceImage.Color), ("Any/Geometry/Tile_AO", EnSurfaceImage.Values), ("Any/Geometry/Tile_M", EnSurfaceImage.Values),
    ("Any/Geometry/Tile_N", EnSurfaceImage.Normal), ("Any/Geometry/Tile_R", EnSurfaceImage.Values), ("Any/Geometry/Tile_S", EnSurfaceImage.Values),
    ("Any/Geometry/Wood/Oak", EnSurfaceImage.Color), ("Any/Geometry/Wood/Oak_N", EnSurfaceImage.Normal),
    ("Wear/rust/rust_color", EnSurfaceImage.Color), ("Wear/rust/rust_mask", EnSurfaceImage.Mask), ("Wear/rust/rust_normal", EnSurfaceImage.Normal),
  ];

  /// <summary>Asset file of an image.</summary>
  private static string TextureFile(TestRepo repo, string image) => Path.Combine(repo.Paths.AssetsRoot, image + ".sdtex");

  /// <summary>A repository with the images, but without their assets.</summary>
  private static TestRepo WithImages()
  {
    var repo = new TestRepo();
    foreach ((string image, _) in Images) TestRepo.Write(Path.Combine(repo.Paths.ResourcesRoot, image + ".png"), [0]);
    return repo;
  }

  /// <summary>A repository in which all is well.</summary>
  private static TestRepo Good()
  {
    TestRepo repo = WithImages();
    AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanSurfaces());
    return repo;
  }

  /// <summary>Checks that there is one finding, an error about a file.</summary>
  private static void AssertFound(TestRepo repo, string file, string text)
  {
    Finding finding = Assert.Single(SurfaceChecks.CheckAll(repo.Paths));
    Assert.True(finding.IsError);
    Assert.EndsWith(file, finding.Subject);
    Assert.Contains(text, finding.Message);
  }

  /// <summary>The name of an image tells what it is for.</summary>
  [Fact]
  public void SurfaceImages_HaveKinds()
  {
    using TestRepo repo = WithImages();
    Assert.Equal(Images.Select(image => ("Game/" + image.Image, image.Kind)), repo.Paths.SurfaceImages().Select(image => (image.Place.Url, image.Kind)));
  }

  /// <summary>Missing assets are found, then created in the right way and listed in the package, once.</summary>
  [Fact]
  public void MissingAssets_AreFoundAndCreated()
  {
    // Arrange
    using TestRepo repo = WithImages();
    Assert.Equal(Images.Length, SurfaceChecks.CheckAll(repo.Paths).Count);

    // Act
    IReadOnlyList<AssetChange> changes = new AssetPlanner(repo.Paths).PlanSurfaces();
    AssetPlanner.Apply(changes);

    // Assert: One file for each and the package; all is well, and nothing is left to do.
    Assert.Equal(Images.Length + 1, changes.Count);
    Assert.Empty(SurfaceChecks.CheckAll(repo.Paths));
    Assert.Empty(new AssetPlanner(repo.Paths).PlanSurfaces());
    Assert.Contains("Other/thing", File.ReadAllText(repo.Paths.PackageFile));

    // Assert: Only the mask isn't compressed.
    Assert.Equal(["Wear/rust/rust_mask"], Images.Select(image => image.Image).Where(image => File.ReadAllText(TextureFile(repo, image)).Contains("IsCompressed: false")));
  }

  /// <summary>Wrong settings of each kind of image are found.</summary>
  /// <param name="image">Image.</param>
  /// <param name="other">Image of another kind, whose settings it gets.</param>
  /// <param name="text">Part of the message.</param>
  [Theory]
  [InlineData("Any/Geometry/Tile", "Any/Geometry/Tile_R", "type Color")]
  [InlineData("Any/Geometry/Tile_N", "Any/Geometry/Tile", "Normal Map")]
  [InlineData("Any/Geometry/Tile_R", "Any/Geometry/Tile", "Grayscale")]
  [InlineData("Wear/rust/rust_mask", "Wear/rust/rust_color", "not compressed")]
  [InlineData("Wear/rust/rust_color", "Wear/rust/rust_mask", "with sRGB")]
  public void WrongSettings_AreFound(string image, string other, string text)
  {
    // Arrange: Its own id and source, and the settings of the other one.
    using TestRepo repo = Good();
    const int ownLines = 5;
    string file = TextureFile(repo, image);
    File.WriteAllLines(file, [.. File.ReadLines(file).Take(ownLines), .. File.ReadLines(TextureFile(repo, other)).Skip(ownLines)]);

    // Act, Assert
    AssertFound(repo, image + ".sdtex", text);
  }

  /// <summary>An asset that isn't in the package, one with another source, and one without an image are found.</summary>
  [Fact]
  public void Misfits_AreFound()
  {
    using (TestRepo repo = Good())
    {
      File.WriteAllLines(repo.Paths.PackageFile, File.ReadAllLines(repo.Paths.PackageFile).Where(line => !line.EndsWith("Geometry/Tile_N", StringComparison.Ordinal)));
      AssertFound(repo, "Tile_N.sdtex", "RootAssets");
    }
    using (TestRepo repo = Good())
    {
      TestRepo.Replace(TextureFile(repo, "Any/Geometry/Tile_S"), "Tile_S.png", "Tile_R.png");
      AssertFound(repo, "Tile_S.sdtex", "Its source is");
    }
    using (TestRepo repo = Good())
    {
      File.Delete(Path.Combine(repo.Paths.ResourcesRoot, "Any/Geometry/Tile_M.png"));
      IReadOnlyList<Finding> findings = SurfaceChecks.CheckAll(repo.Paths);
      Assert.Equal(2, findings.Count);
      Assert.Contains(findings, finding => finding.Subject.EndsWith("Tile_M.sdtex", StringComparison.Ordinal));
      Assert.Contains(findings, finding => finding.Message.Contains("Game/Any/Geometry/Tile_M"));
    }
  }
}
