using LostInLimbo.LevelEditor.Services.LevelReal.Shell;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="TextureAssets"/>. Loading needs a graphics device.
/// </summary>
public sealed class TextureAssetsTests
{
  /// <summary>
  /// The URL mirrors the folder of the image, without its extension.
  /// </summary>
  [Fact]
  public void UrlOf_MirrorsTheFolder() => Assert.Equal("Game/Home/Geometry/TileSmall_N", TextureAssets.UrlOf("Home/Geometry/TileSmall_N.png"));

  /// <summary>
  /// No image, no URL.
  /// </summary>
  [Fact]
  public void UrlOf_Empty_Throws() => Assert.Throws<ArgumentException>(() => TextureAssets.UrlOf(" "));
}
