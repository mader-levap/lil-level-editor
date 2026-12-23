using LostInLimbo.LevelEditor.Services.LevelReal.Shell;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="PatternMaps"/>.
/// </summary>
public sealed class PatternMapsTests
{
  /// <summary>
  /// The other images are named after the colour image.
  /// </summary>
  [Theory]
  [InlineData(EnPatternMap.Color, "Facade.png")]
  [InlineData(EnPatternMap.Normal, "Facade_N.png")]
  [InlineData(EnPatternMap.Roughness, "Facade_R.png")]
  [InlineData(EnPatternMap.Occlusion, "Facade_AO.png")]
  [InlineData(EnPatternMap.Specular, "Facade_S.png")]
  [InlineData(EnPatternMap.Metalness, "Facade_M.png")]
  public void FileOf_FollowsTheColorImage(EnPatternMap map, string expected) => Assert.Equal(expected, PatternMaps.FileOf("Facade.png", map));

  /// <summary>
  /// An unknown image is refused.
  /// </summary>
  [Fact]
  public void FileOf_UnknownMap_Throws() => Assert.Throws<ArgumentOutOfRangeException>(() => PatternMaps.FileOf("Facade.png", (EnPatternMap)99));

  /// <summary>
  /// Only the colour image holds colours; read as sRGB, the others would have wrong values.
  /// </summary>
  [Fact]
  public void KindOf_OnlyColorIsColor()
  {
    // Assert
    Assert.Equal(EnImageKind.Color, PatternMaps.KindOf(EnPatternMap.Color));
    Assert.Equal(EnImageKind.Normal, PatternMaps.KindOf(EnPatternMap.Normal));
    Assert.All([EnPatternMap.Roughness, EnPatternMap.Occlusion, EnPatternMap.Specular, EnPatternMap.Metalness],
               map => Assert.Equal(EnImageKind.Data, PatternMaps.KindOf(map)));
  }

  /// <summary>
  /// Colour and metalness have no stand-in: without them the material changes instead.
  /// </summary>
  [Fact]
  public void NeutralOf_OnlyColorAndMetalnessHaveNone()
  {
    // Assert
    Assert.All(Enum.GetValues<EnPatternMap>(),
               map => Assert.Equal(map is EnPatternMap.Color or EnPatternMap.Metalness, PatternMaps.NeutralOf(map) == null));
  }
}
