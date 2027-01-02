using System.Numerics;
using System.Text.Json;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Catalog;

/// <summary>
/// Tests of <see cref="AssetCatalog"/> and of the briefs it makes.
/// </summary>
public class AssetCatalogTests
{
  /// <summary>A second file with materials and assets.</summary>
  private const string PartFile = "_assets-materials.json";

  /// <summary>The brief has everything about an asset, found in any case.</summary>
  [Fact]
  public void Brief_HasEverything()
  {
    // Arrange
    ThmAsset chair = TestCatalogs.ChairAsset("seat", "legs") with
    {
      Description = "Four legs.",
      Surfaces = [new ThmSurface { Min = new(-0.2f, -0.2f, 0.5f), Max = new(0.2f, 0.2f, 0.5f) }],
    };
    var catalog = new AssetCatalog(TestCatalogs.Theme, TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, chair)));

    // Act
    AssetBrief brief = catalog.Brief("TEST.Chair");

    // Assert
    Assert.Equal(TestCatalogs.Chair, brief.Key);
    Assert.Equal(TestCatalogs.ChairModel, brief.Model);
    Assert.Equal("Four legs.", brief.Description);
    Assert.Equal("Everything is simple.", brief.General);
    Assert.Equal(new ModelBounds(new(-0.25f, -0.25f, 0f), new(0.25f, 0.25f, 1f)), brief.Bounds);
    BriefSlot seat = brief.Slots[0];
    Assert.Equal(("seat", "test.wood", "Plain wood.", "#5A3C23", TestCatalogs.Wood), (seat.Name, seat.Material, seat.Description, seat.Color, seat.Shared));
    Assert.Equal(["seat", "legs"], brief.Slots.Select(slot => slot.Name));
    Assert.Equal(new BriefBox("surface 1", new Vector3(-0.2f, -0.2f, 0.5f), new Vector3(0.2f, 0.2f, 0.5f)), Assert.Single(brief.Boxes));
    Assert.Contains(BriefText.Lines(brief), line => line.Contains("[-0.25, -0.25, 0] to [0.25, 0.25, 1]"));
  }

  /// <summary>The JSON has the names that the Blender scripts read.</summary>
  [Fact]
  public void BriefJson_HasNamesOfScripts()
  {
    // Arrange
    AssetBrief brief = TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).Brief(TestCatalogs.Chair);

    // Act
    using JsonDocument json = JsonDocument.Parse(BriefJson.Write(brief));

    // Assert
    Assert.Equal(1f, json.RootElement.GetProperty("box").GetProperty("max")[2].GetSingle());
    Assert.Equal(0, json.RootElement.GetProperty("boxes").GetArrayLength());
    JsonElement slot = json.RootElement.GetProperty("slots")[0];
    Assert.Equal("body", slot.GetProperty("name").GetString());
    Assert.Equal("#5A3C23", slot.GetProperty("color").GetString());
  }

  /// <summary>An unknown asset is refused, with keys that look alike.</summary>
  [Fact]
  public void Brief_UnknownAsset_IsRefused()
  {
    // Arrange
    AssetCatalog catalog = TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));

    // Act
    AssetGenException exception = Assert.Throws<AssetGenException>(() => catalog.Brief("chair"));

    // Assert
    Assert.Contains($"Similar: {TestCatalogs.Chair}.", exception.Message);
  }

  /// <summary>Assets may share a model if they have the same box and slots.</summary>
  [Fact]
  public void Models_AreGrouped()
  {
    // Arrange, Act
    AssetCatalog catalog = TestCatalogs.Of(
      ("b", TestCatalogs.ChairAsset("body")), ("a", TestCatalogs.ChairAsset("body")), ("none", TestCatalogs.ChairAsset("body") with { Model = null }));

    // Assert
    CatalogModel model = Assert.Single(catalog.Models);
    Assert.Equal(["a", "b"], model.Assets.Select(asset => asset.Key));
    Assert.Empty(model.Problems);
  }

  /// <summary>Another box and other slots are told.</summary>
  [Fact]
  public void Models_WithDifferences_AreTold()
  {
    // Arrange, Act
    AssetCatalog catalog = TestCatalogs.Of(
      ("a", TestCatalogs.ChairAsset("body")), ("b", TestCatalogs.ChairAsset("seat") with { Box = new(new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 2f)) }));

    // Assert
    Assert.Equal(2, Assert.Single(catalog.Models).Problems.Count);
  }

  /// <summary>Models and materials that aren't written like ids are told and left out.</summary>
  [Fact]
  public void WrongIds_AreTold()
  {
    // Arrange, Act
    var catalog = new AssetCatalog(TestCatalogs.Theme, TestCatalogs.Data("../wood", (TestCatalogs.Chair, TestCatalogs.ChairAsset("body") with { Model = "Chair" })));

    // Assert
    Assert.Equal(2, catalog.Problems.Count);
    Assert.Empty(catalog.Models);
    Assert.Empty(catalog.SharedMaterials);
  }

  /// <summary>Opacity and roughness have to be numbers from 0 to 1.</summary>
  /// <param name="text">Value of a parameter.</param>
  /// <param name="isRight">Whether it is such a number.</param>
  [Theory]
  [InlineData("0", true)]
  [InlineData("0.85", true)]
  [InlineData("1", true)]
  [InlineData("0,3", false)]
  [InlineData("1.1", false)]
  [InlineData("-0.1", false)]
  [InlineData("NaN", false)]
  [InlineData("much", false)]
  [InlineData("", false)]
  public void WrongNumbers_AreTold(string text, bool isRight)
  {
    foreach (string parameter in new[] { MaterialNumbers.OpacityParameter, MaterialNumbers.RoughnessParameter, MaterialNumbers.GlowParameter, MaterialNumbers.MetalParameter })
    {
      // Arrange, Act
      var catalog = new AssetCatalog(TestCatalogs.Theme, TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).With((parameter, text)));

      // Assert
      if (isRight) Assert.Empty(catalog.Problems);
      else Assert.Contains($"the {parameter} \"{text}\"", Assert.Single(catalog.Problems).Message);
    }
  }

  /// <summary>The images of a material have to cover something, and at most 1 m.</summary>
  /// <param name="text">Value of the parameter.</param>
  /// <param name="repeat">What is read; null for none.</param>
  /// <param name="problem">Part of the only problem; null for none.</param>
  [Theory]
  [InlineData("0.25", 0.25f, null)]
  [InlineData("1", 1f, null)]
  [InlineData("0", null, "the repeat is 0")]
  [InlineData("2", null, "the repeat \"2\"")]
  public void WrongRepeat_IsTold(string text, float? repeat, string? problem)
  {
    // Arrange, Act
    var catalog = new AssetCatalog(TestCatalogs.Theme, TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).With((MaterialNumbers.RepeatParameter, text)));

    // Assert
    Assert.Equal(repeat, Assert.Single(catalog.Brief(TestCatalogs.Chair).Slots).Numbers.Repeat);
    if (problem == null) Assert.Empty(catalog.Problems);
    else Assert.Contains(problem, Assert.Single(catalog.Problems).Message);
  }

  /// <summary>A material is printed or not. What is printed is opaque and doesn't glow.</summary>
  /// <param name="text">Value of the parameter.</param>
  /// <param name="other">Another parameter that it has; null for none.</param>
  /// <param name="isPrinted">What is read.</param>
  /// <param name="problem">Part of the only problem; null for none.</param>
  [Theory]
  [InlineData("true", null, true, null)]
  [InlineData("false", null, false, null)]
  [InlineData("False", null, false, "printed is \"False\" instead of true or false")]
  [InlineData("1", null, false, "printed is \"1\" instead of true or false")]
  [InlineData("true", MaterialNumbers.OpacityParameter, true, "it is printed and has opacity")]
  [InlineData("true", MaterialNumbers.GlowParameter, true, "it is printed and has glow")]
  [InlineData("false", MaterialNumbers.GlowParameter, false, null)]
  public void WrongPrint_IsTold(string text, string? other, bool isPrinted, string? problem)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).With((MaterialNumbers.PrintedParameter, text));
    if (other != null) data = data.With((other, "0.5"));

    // Act
    var catalog = new AssetCatalog(TestCatalogs.Theme, data);

    // Assert
    Assert.Equal(isPrinted, Assert.Single(catalog.Brief(TestCatalogs.Chair).Slots).Numbers.IsPrinted);
    if (problem == null) Assert.Empty(catalog.Problems);
    else Assert.Contains(problem, Assert.Single(catalog.Problems).Message);
  }

  /// <summary>A material with a texture set needs the image of a shared material, and no size for it.</summary>
  /// <param name="shared">Id of its shared material; null for none.</param>
  /// <param name="repeat">Value of the parameter; null for none.</param>
  /// <param name="problem">Part of the only problem; null for none.</param>
  [Theory]
  [InlineData("paper/label", null, null)]
  [InlineData(null, null, "but no \"material\" with the image")]
  [InlineData("paper/label", "0.25", "so \"repeat\" makes no sense")]
  public void MaterialWithATextureSet_NeedsItsImage(string? shared, string? repeat, string? problem)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(shared, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).WithTextureSet("test.wood");
    if (repeat != null) data = data.With((MaterialNumbers.RepeatParameter, repeat));

    // Act
    IReadOnlyList<CatalogProblem> problems = new AssetCatalog(TestCatalogs.Theme, data).Problems;

    // Assert
    if (problem == null) Assert.Empty(problems);
    else Assert.Contains(problem, Assert.Single(problems).Message);
  }

  /// <summary>Pictures in one image must not overlap, or a thing would show a part of another one. The same place twice is meant.</summary>
  /// <param name="left">First column of the second picture; the first one has columns 0 to 99 and rows 0 to 49.</param>
  /// <param name="top">Its first row.</param>
  /// <param name="isRight">Whether nothing is said.</param>
  [Theory]
  [InlineData(100, 0, true)]
  [InlineData(0, 50, true)]
  [InlineData(99, 49, false)]
  [InlineData(1, 0, false)]
  [InlineData(0, 0, true)]
  public void PicturesThatOverlap_AreTold(int left, int top, bool isRight)
  {
    // Act
    IReadOnlyList<CatalogProblem> problems = new AssetCatalog(TestCatalogs.Theme,
      TestCatalogs.Data("paper/label").WithTextureSet("test.wood", new ThmPixelRect(left, top, 100, 50))).Problems;

    // Assert
    if (isRight) Assert.Empty(problems);
    else Assert.Contains("picture 1 overlaps picture 0", Assert.Single(problems).Message);
  }

  /// <summary>Frost has to be a number from 0 to 1, and only makes sense for something transparent.</summary>
  /// <param name="opacity">Opacity; null for none.</param>
  /// <param name="frost">Frost.</param>
  /// <param name="problem">Part of the only problem; null for none.</param>
  [Theory]
  [InlineData("0.7", "0.5", null)]
  [InlineData("0.7", "2", "the frost \"2\"")]
  [InlineData("much", "0.5", "the opacity \"much\"")]
  [InlineData(null, "0.5", "frost but no opacity")]
  public void WrongFrost_IsTold(string? opacity, string frost, string? problem)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).With((MaterialNumbers.FrostParameter, frost));
    if (opacity != null) data = data.With((MaterialNumbers.OpacityParameter, opacity));

    // Act
    var catalog = new AssetCatalog(TestCatalogs.Theme, data);

    // Assert
    if (problem == null) Assert.Empty(catalog.Problems);
    else Assert.Contains(problem, Assert.Single(catalog.Problems).Message);
  }

  /// <summary>Something transparent may glow in its own color, like cloth around a lamp, but not when it also blurs: both need the same place in a material.</summary>
  /// <param name="frost">Frost; null for none.</param>
  /// <param name="problem">Part of the only problem; null for none.</param>
  [Theory]
  [InlineData(null, null)]
  [InlineData("0.4", "both glow and frost")]
  public void GlowOfTransparentMaterial_IsWrongWithFrost(string? frost, string? problem)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")))
      .With((MaterialNumbers.GlowParameter, "0.5"), (MaterialNumbers.OpacityParameter, "0.7"));
    if (frost != null) data = data.With((MaterialNumbers.FrostParameter, frost));

    // Act
    var catalog = new AssetCatalog(TestCatalogs.Theme, data);

    // Assert
    if (problem == null) Assert.Empty(catalog.Problems);
    else Assert.Contains(problem, Assert.Single(catalog.Problems).Message);
  }

  /// <summary>Materials with the same Stride material can only differ in color.</summary>
  [Fact]
  public void DifferentNumbers_OfOneSharedMaterial_AreTold()
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).With((MaterialNumbers.OpacityParameter, "0.3"));
    ThmMaterial wood = data.Materials["test.wood"];
    ThmAssets WithOther(string opacity) => data with
    {
      Materials = new Dictionary<string, ThmMaterial>(data.Materials)
      {
        ["test.other"] = wood with { Params = new Dictionary<string, string>(wood.Params) { ["color"] = "#FFFFFF", [MaterialNumbers.OpacityParameter] = opacity } },
      },
    };

    // Act
    var same = new AssetCatalog(TestCatalogs.Theme, WithOther("0.30"));
    var different = new AssetCatalog(TestCatalogs.Theme, WithOther("0.4"));

    // Assert
    Assert.Empty(same.Problems);
    Assert.Equal(new MaterialNumbers(0.3f, null), same.NumbersOf(TestRepo.Wood));
    Assert.StartsWith("test.other, test.wood name the same material", Assert.Single(different.Problems).Message);
  }

  /// <summary>A catalog in several files is like one in a single file, and remembers which file has an entry.</summary>
  [Fact]
  public void Read_SeveralFiles_AreJoined()
  {
    // Arrange: The materials in a second file.
    using var repo = new TestRepo();
    AssetBrief whole = repo.Catalog().Brief(TestCatalogs.Chair);
    repo.SplitMaterials(PartFile);

    // Act
    AssetCatalog catalog = repo.Catalog();

    // Assert: The same brief, which has the materials; and the files, whatever the case of a key.
    Assert.Equal(BriefJson.Write(whole), BriefJson.Write(catalog.Brief(TestCatalogs.Chair)));
    Assert.Equal(RepoPaths.AssetsFile, catalog.FileOfAsset(TestCatalogs.Chair.ToUpperInvariant()));
    Assert.Equal(PartFile, catalog.FileOfMaterial("TEST.wood"));
    Assert.Equal([TestCatalogs.Theme], repo.Paths.Themes());
  }

  /// <summary>An entry in two files is refused with both, a broken file with its path, and only the main one must be there.</summary>
  [Fact]
  public void Read_WrongParts_AreRefused()
  {
    // Arrange
    using var repo = new TestRepo();
    string main = repo.Paths.CatalogFile(TestCatalogs.Theme), part = repo.Paths.CatalogFile(TestCatalogs.Theme, PartFile);

    // Act
    File.Copy(main, part);
    string twice = Assert.Throws<AssetGenException>(repo.Catalog).Message;
    File.WriteAllText(part, "{ nonsense");
    string broken = Assert.Throws<AssetGenException>(repo.Catalog).Message;
    File.Move(main, part, overwrite: true);
    string missing = Assert.Throws<AssetGenException>(repo.Catalog).Message;

    // Assert
    Assert.Contains($"{TestCatalogs.Chair} is in {PartFile} and in {RepoPaths.AssetsFile}", twice);
    Assert.Contains($"{PartFile}: ", broken);
    Assert.Contains($"{RepoPaths.AssetsFile} is missing", missing);
  }

  /// <summary>A missing or broken file is refused with its path.</summary>
  [Fact]
  public void Read_WrongFile_IsRefused()
  {
    // Arrange
    using var repo = new TestRepo();
    File.WriteAllText(repo.Paths.CatalogFile(TestCatalogs.Theme), "{ nonsense");

    // Act, Assert
    Assert.Contains("_assets.json", Assert.Throws<AssetGenException>(repo.Catalog).Message);
    Assert.Throws<AssetGenException>(() => AssetCatalog.Read(repo.Paths, "Missing"));
  }
}
