using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Catalog;

/// <summary>
/// Tests of which pictures of light the catalog asks for (<see cref="CatalogModel.LightPictures"/>).
/// </summary>
public class LightPictureTests
{
  /// <summary>The pictures of a lamp.</summary>
  /// <param name="data">Its catalog.</param>
  /// <returns>Pictures.</returns>
  private static IReadOnlyList<LightPicture> Pictures(ThmAssets data) => Assert.Single(new AssetCatalog(TestCatalogs.Theme, data).Models).LightPictures;

  /// <summary>
  /// Each look with a shade has a picture, with the materials of that look. The bulb and what casts a real shadow aren't in it, and
  /// what says nothing is opaque.
  /// </summary>
  [Fact]
  public void Lamp_HasAPictureForEachLook()
  {
    // Act
    IReadOnlyList<LightPicture> pictures = Pictures(TestCatalogs.LampData());

    // Assert
    Assert.Equal([0, 1], pictures.Select(picture => picture.Look));
    Assert.All(pictures, picture => Assert.Equal(TestCatalogs.LampLight, picture.Light));
    var holder = new LightPictureSlot("holder", "#5A3C23", null, 0f, MaterialLight.DefaultBlur);
    Assert.Equal([new LightPictureSlot("shade", "#DDBF8C", null, 0.25f, 5f), holder], pictures[0].Slots);
    Assert.Equal([new LightPictureSlot("shade", "#E39A55", "cloth/flowers", 0.25f, 2f), holder], pictures[1].Slots);
  }

  /// <summary>
  /// Lamps with a cone and lamps without a shade need no picture. A look without a shade has none either.
  /// </summary>
  [Fact]
  public void OtherLamps_HaveNone()
  {
    // Arrange
    ThmAssets data = TestCatalogs.LampData();
    ThmAsset lamp = data.Assets[TestCatalogs.Lamp];

    // Act + Assert
    Assert.Empty(Pictures(TestCatalogs.LampData(lamp with { Light = null })));
    Assert.Empty(Pictures(TestCatalogs.LampData(lamp with { Light = lamp.Light! with { Kind = EnThmLightKind.Spot } })));
    Assert.Empty(Pictures(TestCatalogs.LampData(lamp with { MaterialSlots = [.. lamp.MaterialSlots.Where(slot => slot.Slot != "shade")] })));
    var opaque = new Dictionary<string, string> { ["shade"] = "test.wood" };
    Assert.Equal(0, Assert.Single(Pictures(TestCatalogs.LampData(lamp with { Variants = [lamp.Variants[0] with { Materials = opaque }] }))).Look);
  }

  /// <summary>
  /// Wrong numbers are reported.
  /// </summary>
  /// <param name="name">Parameter.</param>
  /// <param name="value">Value.</param>
  [Theory]
  [InlineData(MaterialLight.ThroughParameter, "2")]
  [InlineData(MaterialLight.ThroughParameter, "much")]
  [InlineData(MaterialLight.ThroughParameter, "-1")]
  [InlineData(MaterialLight.BlurParameter, "90")]
  public void WrongNumbers_AreReported(string name, string value)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    Assert.Empty(new AssetCatalog(TestCatalogs.Theme, data).Problems);

    // Act + Assert
    Assert.Contains(name, Assert.Single(new AssetCatalog(TestCatalogs.Theme, data.With((name, value))).Problems).Message);
  }

  /// <summary>
  /// The picture of a lamp's light has one color, so what the light shines through can't have a color set. Other parts can.
  /// </summary>
  [Fact]
  public void ShadeWithAColorSet_IsAProblem()
  {
    // Act
    CatalogModel Model(string material) => Assert.Single(new AssetCatalog(TestCatalogs.Theme, TestCatalogs.LampData().WithColorSet(material)).Models);

    // Assert: The shade of one look; the wire casts a real shadow, and the bulb lets all light pass.
    string problem = Assert.Single(Model("test.cloth").Problems);
    Assert.Contains("\"shade\"", problem);
    Assert.Contains("\"TEST.set\"", problem);
    Assert.All(["test.wire", "test.bulb"], material => Assert.Empty(Model(material).Problems));
  }

  /// <summary>
  /// Pictures belong to the model, so lamps with the same model have to need the same.
  /// </summary>
  [Fact]
  public void SharedModel_WithOtherLight_IsAProblem()
  {
    // Arrange
    ThmAssets data = TestCatalogs.LampData();
    ThmAsset lamp = data.Assets[TestCatalogs.Lamp];
    ThmAssets With(ThmAsset other) => data with { Assets = new Dictionary<string, ThmAsset>(data.Assets) { ["test.lamp2"] = other } };

    // Act + Assert
    Assert.Empty(Assert.Single(new AssetCatalog(TestCatalogs.Theme, With(lamp)).Models).Problems);
    ThmAsset lower = lamp with { Light = lamp.Light! with { Offset = Vector3.Zero } };
    Assert.Contains("pictures", Assert.Single(Assert.Single(new AssetCatalog(TestCatalogs.Theme, With(lower)).Models).Problems));
  }
}
