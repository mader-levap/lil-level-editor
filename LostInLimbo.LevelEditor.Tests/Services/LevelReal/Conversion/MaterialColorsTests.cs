using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="MaterialColors"/>.
/// </summary>
public sealed class MaterialColorsTests
{
  /// <summary>Color of what can't be drawn.</summary>
  private static readonly Color Error = new(255, 0, 255);

  /// <summary>
  /// A material has the color its catalog gives it, in either letter case.
  /// </summary>
  [Fact]
  public void Of_CatalogMaterial_IsItsColor()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();

    // Act + Assert
    Assert.Equal(new Color(10, 20, 30), MaterialColors.Of(catalog, TestCatalogs.Facade));
    Assert.Equal(new Color(40, 50, 60), MaterialColors.Of(catalog, TestCatalogs.Wallpaper));
  }

  /// <summary>
  /// No material and one without a color are gray; one the catalog lacks and one whose color is none have the error color.
  /// </summary>
  [Fact]
  public void Of_WithoutColor_IsGrayOrError()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();
    var gray = new Color(128, 128, 128);

    // Act + Assert
    Assert.Equal(gray, MaterialColors.Of(catalog, ""));
    Assert.Equal(gray, MaterialColors.Of(catalog, TestCatalogs.ColorlessMaterial));
    Assert.Equal(Error, MaterialColors.Of(catalog, "test.mat.unknown"));
    Assert.Equal(Error, MaterialColors.Of(catalog, TestCatalogs.BrokenMaterial));
    Assert.Equal(Error, MaterialColors.Of(null, TestCatalogs.Facade));
  }

  /// <summary>
  /// The placeholder room's materials have the colors they have always had.
  /// </summary>
  [Theory]
  [InlineData("debug.fin.wallpaper", 205, 190, 150)]
  [InlineData("debug.fin.ceiling", 235, 235, 230)]
  [InlineData("debug.fin.floor.wood", 150, 105, 65)]
  [InlineData("debug.fin.roof", 140, 60, 45)]
  [InlineData("debug.fin.facade", 170, 160, 145)]
  [InlineData("debug.fin.fundament", 63, 143, 127)]
  public void Of_DebugMaterials_AreUnchanged(string key, int red, int green, int blue)
  {
    // Act + Assert
    Assert.Equal(new Color((byte)red, (byte)green, (byte)blue), MaterialColors.Of(DebugThemeCatalog.Create(), key));
  }

  /// <summary>
  /// A custom key with a <c>#rrggbb</c> color is that color, in either letter case, whatever the catalog.
  /// </summary>
  [Theory]
  [InlineData("#c3cad3", 195, 202, 211)]
  [InlineData("#C3CAD3", 195, 202, 211)]
  [InlineData("#000000", 0, 0, 0)]
  [InlineData("#ffffff", 255, 255, 255)]
  public void Of_CustomColor_IsThatColor(string hex, int red, int green, int blue)
  {
    // Act + Assert
    var expected = new Color((byte)red, (byte)green, (byte)blue);
    Assert.Equal(expected, MaterialColors.Of(null, MaterialColors.CustomPrefix + hex));
    Assert.Equal(expected, MaterialColors.Of(TestCatalogs.Surfaces(), MaterialColors.CustomPrefix + hex));
  }

  /// <summary>
  /// A custom key without exactly <c>#rrggbb</c> after the prefix has the error color.
  /// </summary>
  [Theory]
  [InlineData("debug.fin.custom.")]
  [InlineData("debug.fin.custom.#abc")]
  [InlineData("debug.fin.custom.#c3cad3ff")]
  [InlineData("debug.fin.custom.c3cad3")]
  [InlineData("debug.fin.custom.0c3cad3")]
  [InlineData("debug.fin.custom.#c3cad")]
  [InlineData("debug.fin.custom.#g3cad3")]
  [InlineData("debug.fin.custom. #c3cad3")]
  [InlineData("debug.fin.custom.#c3cad3 ")]
  [InlineData("debug.fin.custom.#+3cad3")]
  [InlineData("debug.fin.custom.#c3-ad3")]
  [InlineData("debug.fin.customx#c3cad3")]
  [InlineData("debug.fin.custom#c3cad3")]
  public void Of_CustomWithoutColor_IsError(string key)
  {
    // Act + Assert
    Assert.Equal(Error, MaterialColors.Of(null, key));
  }
}
