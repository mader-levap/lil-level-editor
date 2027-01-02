using System.Text.Json;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Catalog;

/// <summary>
/// Tests of <see cref="ModelLimits"/> and how a brief shows them.
/// </summary>
public class ModelLimitsTests
{
  /// <summary>Technical facts of the catalog in these tests.</summary>
  private static readonly ThmCatalogMeta General = new()
  {
    TextureRes = 128,
    TriangleBudget = new Dictionary<string, int> { ["t.small"] = 100, ["t.lamp"] = 300, ["t.door"] = 1000 },
  };

  /// <summary>
  /// The brief of the chair.
  /// </summary>
  /// <param name="meta">Technical facts of the catalog.</param>
  /// <param name="chair">Chair.</param>
  /// <param name="twin">Another asset with the same model; null for none.</param>
  /// <returns>Brief.</returns>
  private static AssetBrief Brief(ThmCatalogMeta? meta, ThmAsset chair, ThmAsset? twin = null)
  {
    ThmAssets data = TestCatalogs.Data(null, [(TestCatalogs.Chair, chair), .. twin != null ? [("test.twin", twin)] : Array.Empty<(string, ThmAsset)>()]);
    return new AssetCatalog(TestCatalogs.Theme, data with { Meta = meta }).Brief(TestCatalogs.Chair);
  }

  /// <summary>
  /// A chair.
  /// </summary>
  /// <param name="triangles">Its own budget; null for none.</param>
  /// <param name="textureSize">Width and height of its images; null for none.</param>
  /// <param name="tags">Tags.</param>
  /// <returns>Asset.</returns>
  private static ThmAsset Asset(int? triangles, int? textureSize, params string[] tags) =>
    TestCatalogs.ChairAsset("body") with { Tags = tags, Meta = new ThmAssetMeta { Triangles = triangles, TextureSize = textureSize is { } side ? new ThmPixelSize(side, side) : null } };

  /// <summary>
  /// A square size.
  /// </summary>
  /// <param name="side">Width and height.</param>
  /// <param name="source">Where it comes from.</param>
  /// <returns>Limit.</returns>
  private static SizeLimit Square(int side, string source) => new(new ThmPixelSize(side, side), source);

  /// <summary>Of sizes for the same model, the one with the most pixels counts, whatever its longest side; of equal ones, that of the asset asked about.</summary>
  /// <param name="width">Width for this asset.</param>
  /// <param name="height">Height for this asset.</param>
  /// <param name="otherWidth">Width for the other one.</param>
  /// <param name="otherHeight">Height for the other one.</param>
  /// <param name="isOwn">Whether that of this asset counts.</param>
  [Theory]
  [InlineData(1024, 512, 1024, 256, true)]
  [InlineData(1024, 256, 1024, 512, false)]
  [InlineData(1024, 128, 512, 512, false)]
  [InlineData(1024, 512, 512, 1024, true)]
  [InlineData(512, 1024, 1024, 512, true)]
  public void TextureSize_OfSharedModel_TakesMostPixels(int width, int height, int otherWidth, int otherHeight, bool isOwn)
  {
    // Arrange
    ThmPixelSize own = new(width, height), other = new(otherWidth, otherHeight);
    ThmAsset chair = TestCatalogs.ChairAsset("body");

    // Act
    AssetBrief brief = Brief(General, chair with { Meta = new ThmAssetMeta { TextureSize = own } }, chair with { Meta = new ThmAssetMeta { TextureSize = other } });

    // Assert
    SizeLimit expected = isOwn ? new(own, "set for this asset") : new(other, "set for test.twin, same model");
    Assert.Equal(expected, brief.TextureSize);
    Assert.Contains($"  textures:    {expected.Size.Width} x {expected.Size.Height} pixels ({expected.Source})", BriefText.Lines(brief));
  }

  /// <summary>The asset's own number counts, higher or lower than that of its tags; otherwise the highest tag, wherever it stands.</summary>
  /// <param name="own">The asset's own number.</param>
  /// <param name="tags">Tags, separated by spaces.</param>
  /// <param name="expected">Budget; null for none.</param>
  /// <param name="source">Where it comes from.</param>
  [Theory]
  [InlineData(500, "t.lamp", 500, "set for this asset")]
  [InlineData(50, "t.lamp", 50, "set for this asset")]
  [InlineData(50, "", 50, "set for this asset")]
  [InlineData(null, "o.test t.lamp", 300, "t.lamp")]
  [InlineData(null, "t.small t.door t.lamp", 1000, "t.door")]
  [InlineData(null, "t.door t.small", 1000, "t.door")]
  [InlineData(null, "t.lamp.wall lamp T.LAMP", null, null)]
  [InlineData(null, "", null, null)]
  public void Triangles_OwnNumberThenHighestTag(int? own, string tags, int? expected, string? source)
  {
    // Act
    ModelLimit? limit = Brief(General, Asset(own, null, tags.Split(' ', StringSplitOptions.RemoveEmptyEntries))).TriangleLimit;

    // Assert
    Assert.Equal((expected, source), (limit?.Number, limit?.Source));
  }

  /// <summary>The size set for an asset counts instead of the resolution of the catalog.</summary>
  [Fact]
  public void Textures_SizeOfAssetThenResolutionOfCatalog()
  {
    // Act
    AssetBrief own = Brief(General, Asset(null, 512)), general = Brief(General, Asset(500, null));

    // Assert
    Assert.Equal((Square(512, "set for this asset"), null), (own.TextureSize, own.TextureResolution));
    Assert.Equal((null, new ModelLimit(128, "default of the catalog")), (general.TextureSize, general.TextureResolution));
  }

  /// <summary>Of assets with the same model, the highest number counts, whoever is asked about. Each one's own number replaces only its own general one.</summary>
  [Fact]
  public void SharedModel_TakesHighest()
  {
    // Act, Assert: The other asset has the higher tag.
    Assert.Equal(new ModelLimit(1000, "t.door, of test.twin, same model"), Brief(General, Asset(null, null, "t.lamp"), Asset(null, null, "t.door")).TriangleLimit);
    Assert.Equal(new ModelLimit(1000, "t.door"), Brief(General, Asset(null, null, "t.door"), Asset(null, null, "t.lamp")).TriangleLimit);
    // Act, Assert: It has a number of its own.
    Assert.Equal(new ModelLimit(2000, "set for test.twin, same model"), Brief(General, Asset(1500, null), Asset(2000, null, "t.lamp")).TriangleLimit);
    Assert.Equal(new ModelLimit(300, "t.lamp"), Brief(General, Asset(null, null, "t.lamp"), Asset(50, null, "t.door")).TriangleLimit);
    // Act, Assert: Only it has any.
    Assert.Equal(new ModelLimit(300, "t.lamp, of test.twin, same model"), Brief(General, Asset(null, null), Asset(null, null, "t.lamp")).TriangleLimit);
    // Act, Assert: Sizes too, and one is enough to replace the resolution of the catalog.
    Assert.Equal(Square(512, "set for test.twin, same model"), Brief(General, Asset(null, 256), Asset(null, 512)).TextureSize);
    Assert.Equal(Square(512, "set for this asset"), Brief(General, Asset(null, 512), Asset(null, 256)).TextureSize);
    Assert.Equal(Square(64, "set for this asset"), Brief(General, Asset(null, 64), Asset(null, null)).TextureSize);
    AssetBrief other = Brief(General, Asset(null, null), Asset(null, 64)), none = Brief(General, Asset(null, null), Asset(null, null));
    Assert.Equal((Square(64, "set for test.twin, same model"), null), (other.TextureSize, other.TextureResolution));
    Assert.Equal((null, new ModelLimit(128, "default of the catalog")), (none.TextureSize, none.TextureResolution));
  }

  /// <summary>Everything is optional.</summary>
  [Fact]
  public void NothingGiven_IsNoLimit()
  {
    foreach (ThmCatalogMeta? meta in new[] { null, new ThmCatalogMeta() })
      foreach (ThmAsset asset in new[] { TestCatalogs.ChairAsset("body"), Asset(null, null, "t.lamp") })
      {
        // Act
        AssetBrief brief = Brief(meta, asset);

        // Assert
        Assert.Null(brief.TriangleLimit);
        Assert.Null(brief.TextureSize);
        Assert.Null(brief.TextureResolution);
        Assert.Contains(BriefText.Lines(brief), line => line.Contains("no budget"));
        Assert.Contains(BriefText.Lines(brief), line => line.Contains("no resolution"));
      }
  }

  /// <summary>Text and JSON show numbers and sources.</summary>
  [Fact]
  public void Brief_ShowsLimitsWithSource()
  {
    // Act
    AssetBrief brief = Brief(General, Asset(null, 512, "t.lamp")), general = Brief(General, Asset(null, null));
    using JsonDocument json = JsonDocument.Parse(BriefJson.Write(brief)), generalJson = JsonDocument.Parse(BriefJson.Write(general));

    // Assert
    Assert.Contains("  triangles:   at most 300 (t.lamp)", BriefText.Lines(brief));
    Assert.Contains("  textures:    512 x 512 pixels (set for this asset)", BriefText.Lines(brief));
    Assert.Contains("  textures:    128 pixels per meter (default of the catalog)", BriefText.Lines(general));
    JsonElement size = json.RootElement.GetProperty("textureSize").GetProperty("size");
    Assert.Equal(300, json.RootElement.GetProperty("triangleLimit").GetProperty("number").GetInt32());
    Assert.Equal((512, 512), (size.GetProperty("width").GetInt32(), size.GetProperty("height").GetInt32()));
    Assert.Equal("set for this asset", json.RootElement.GetProperty("textureSize").GetProperty("source").GetString());
    Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("textureResolution").ValueKind);
    Assert.Equal(128, generalJson.RootElement.GetProperty("textureResolution").GetProperty("number").GetInt32());
  }
}
