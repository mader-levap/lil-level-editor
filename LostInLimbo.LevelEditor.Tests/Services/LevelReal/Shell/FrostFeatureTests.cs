using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Rendering;
using Stride.Rendering.Materials;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="FrostFeature"/>.
/// </summary>
public sealed class FrostFeatureTests
{
  /// <summary>
  /// Only a transparent material with a strength of glow, but without a color of it, counts as frosted: clear glass and lamps don't.
  /// </summary>
  /// <param name="isTransparent">Whether something shows through.</param>
  /// <param name="hasStrength">Whether it has a strength of glow, which this feature uses for the frost.</param>
  /// <param name="hasGlow">Whether it has a color of glow.</param>
  /// <param name="isFrosted">Expected result.</param>
  [Theory]
  [InlineData(true, true, false, true)]
  [InlineData(true, false, false, false)]
  [InlineData(true, true, true, false)]
  [InlineData(false, true, false, false)]
  public void IsIn_OnlyFrostedGlass(bool isTransparent, bool hasStrength, bool hasGlow, bool isFrosted)
  {
    // Arrange
    var pass = new MaterialPass(new ParameterCollection()) { HasTransparency = isTransparent };
    if (hasStrength) pass.Parameters.Set(MaterialKeys.EmissiveIntensity, 0.5f);
    if (hasGlow) pass.Parameters.Set(MaterialKeys.EmissiveValue, Color4.White);

    // Act + Assert
    Assert.Equal(isFrosted, FrostFeature.IsIn(pass));
  }

  /// <summary>
  /// Stride compares features of materials with each other: one of this class equals another one, but no feature of another class.
  /// </summary>
  [Fact]
  public void Equals_SameClassOnly()
  {
    // Arrange
    var frost = new FrostFeature();

    // Act + Assert
    Assert.True(frost.Equals(new FrostFeature()));
    Assert.Equal(new FrostFeature().GetHashCode(), frost.GetHashCode());
    Assert.False(frost.Equals(new WearFeature()));
  }
}
