using LostInLimbo.LevelEditor.AssetGen.StrideAssets;
using Stride.Assets.Textures;
using Stride.Core.IO;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.StrideAssets;

/// <summary>
/// Tests of <see cref="LightTextures"/>.
/// </summary>
public class LightTexturesTests
{
  /// <summary>
  /// What the tool makes passes its own check.
  /// </summary>
  [Fact]
  public void Create_IsRight()
  {
    // Act
    TextureAsset asset = LightTextures.Create(new UFile("lamp_light.png"));

    // Assert
    Assert.Null(LightTextures.ProblemOf(asset));
  }

  /// <summary>
  /// The opacity of a picture is a number of its own; Stride's default would multiply the colors by it.
  /// </summary>
  [Fact]
  public void ProblemOf_PremultipliedAlpha_IsTold()
  {
    // Arrange
    TextureAsset asset = LightTextures.Create(new UFile("lamp_light.png"));

    // Act
    asset.Type = new ColorTextureType();

    // Assert
    Assert.Contains("premultiplied alpha", LightTextures.ProblemOf(asset));
  }
}
