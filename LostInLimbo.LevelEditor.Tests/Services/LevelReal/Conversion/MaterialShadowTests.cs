using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Tests for <see cref="MaterialShadow"/>.
/// </summary>
public sealed class MaterialShadowTests
{
  /// <summary>
  /// The catalog's word counts. Anything but true and false is told, and counts as nothing said.
  /// </summary>
  /// <param name="text">Value of the parameter.</param>
  /// <param name="expected">Whether it casts a shadow; null for as usual.</param>
  /// <param name="isTold">Whether the value is wrong.</param>
  [Theory]
  [InlineData("true", true, false)]
  [InlineData("false", false, false)]
  [InlineData("True", null, true)]
  [InlineData("", null, true)]
  [InlineData("1", null, true)]
  public void Of_Value_IsRead(string text, bool? expected, bool isTold)
  {
    // Act
    (bool? casts, string? problem) = MaterialShadow.Of(TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialShadow.CastsShadowParameter, text)), TestCatalogs.Wood);

    // Assert
    Assert.Equal(expected, casts);
    if (!isTold) Assert.Null(problem);
    else
    {
      Assert.Contains(TestCatalogs.Wood, problem);
      Assert.Contains($"'{text}'", problem);
    }
  }

  /// <summary>
  /// A material that doesn't say it is as usual, and so is one that isn't there.
  /// </summary>
  [Fact]
  public void Of_NoValue_IsAsUsual()
  {
    // Act + Assert
    Assert.Equal((null, null), MaterialShadow.Of(TestCatalogs.Surfaces(), TestCatalogs.Wood));
    Assert.Equal((null, null), MaterialShadow.Of(TestCatalogs.Surfaces(), "unknown"));
    Assert.Equal((null, null), MaterialShadow.Of(null, string.Empty));
  }
}
