using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="FaceBoxLayout"/>, using the library's rotations.
/// </summary>
public sealed class FaceBoxLayoutTests
{
  /// <summary>
  /// Local +Y points to side B, the one facing plus, only on planes across Y, and the other way round on a turned piece.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X, false)]
  [InlineData(EnDimension.Y, true)]
  [InlineData(EnDimension.Z, false)]
  public void IsSideBAtMaxY_FollowsTheRotation(EnDimension axis, bool expected)
  {
    // Act + Assert: A panel, and pieces that show their +Y side to either side.
    Assert.Equal(expected, FaceBoxLayout.IsSideBAtMaxY(PanelMap.PanelRotation(axis), axis));
    Assert.True(FaceBoxLayout.IsSideBAtMaxY(PanelMap.HalfPanelRotation(axis, isTowardPlus: true), axis), "Toward plus.");
    Assert.False(FaceBoxLayout.IsSideBAtMaxY(PanelMap.HalfPanelRotation(axis, isTowardPlus: false), axis), "Toward minus.");
  }
}
