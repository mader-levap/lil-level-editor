using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Repo;

/// <summary>
/// Tests of <see cref="AssetLocation"/>.
/// </summary>
public class AssetLocationTests
{
  /// <summary>Name and URL follow from the id.</summary>
  [Fact]
  public void Location_FollowsFromId()
  {
    // Arrange, Act
    var model = new AssetLocation("AdvPlaceholder", EnAssetGroup.Models, "props/home/tv_crt");
    var material = new AssetLocation("AdvPlaceholder", EnAssetGroup.Materials, "wood");

    // Assert: As described in BLENDER-PIPELINE.md.
    Assert.Equal("tv_crt", model.Name);
    Assert.Equal("Game/AdvPlaceholder/Models/props/home/tv_crt/tv_crt", model.Url);
    Assert.Equal("Game/AdvPlaceholder/Materials/wood/wood_color", material.UrlOf("wood_color"));
  }

  /// <summary>Everything that isn't written like an id is refused, above all what leads out of the folder.</summary>
  /// <param name="id">Wrong id.</param>
  [Theory]
  [InlineData("")]
  [InlineData("..")]
  [InlineData("../chair")]
  [InlineData("props/../../chair")]
  [InlineData("/chair")]
  [InlineData("props//chair")]
  [InlineData("props/chair/")]
  [InlineData(@"props\chair")]
  [InlineData("C:/chair")]
  [InlineData("Props/chair")]
  [InlineData("props/chair.glb")]
  [InlineData("chair\n")]
  public void Location_WrongId_IsRefused(string id)
  {
    // Act, Assert
    Assert.False(AssetLocation.IsId(id));
    Assert.Throws<AssetGenException>(() => new AssetLocation("Test", EnAssetGroup.Models, id));
  }
}
