using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Tests for <see cref="MaterialOpacity"/>.
/// </summary>
public sealed class MaterialOpacityTests
{
  /// <summary>
  /// The number of the catalog is used as it is.
  /// </summary>
  /// <param name="text">Value of the parameter.</param>
  /// <param name="expected">Opacity.</param>
  [Theory]
  [InlineData("0", 0.0f)]
  [InlineData("0.85", 0.85f)]
  [InlineData("1", 1.0f)]
  public void Of_Number_IsRead(string text, float expected)
  {
    // Act + Assert
    Assert.Equal((expected, null), MaterialOpacity.Of(TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialOpacity.OpacityParameter, text)), TestCatalogs.Wood));
  }

  /// <summary>
  /// Anything else is told, and becomes ordinary glass.
  /// </summary>
  /// <param name="text">Value of the parameter.</param>
  [Theory]
  [InlineData("")]
  [InlineData("0,3")]
  [InlineData("-0.1")]
  [InlineData("1.01")]
  [InlineData("NaN")]
  [InlineData("clear")]
  public void Of_WrongNumber_IsToldAndBecomesDefault(string text)
  {
    // Act
    (float? opacity, string? problem) = MaterialOpacity.Of(TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialOpacity.OpacityParameter, text)), TestCatalogs.Wood);

    // Assert
    Assert.Equal(MaterialOpacity.Default, opacity);
    Assert.Contains(TestCatalogs.Wood, problem);
    Assert.Contains($"'{text}'", problem);
  }

  /// <summary>
  /// A material that doesn't say it is opaque, and so is one that isn't there.
  /// </summary>
  [Fact]
  public void Of_NoNumber_IsOpaque()
  {
    // Act + Assert
    Assert.Equal((null, null), MaterialOpacity.Of(TestCatalogs.Surfaces(), TestCatalogs.Wood));
    Assert.Equal((null, null), MaterialOpacity.Of(TestCatalogs.Surfaces(), "unknown"));
    Assert.Equal((null, null), MaterialOpacity.Of(null, string.Empty));
  }
}
