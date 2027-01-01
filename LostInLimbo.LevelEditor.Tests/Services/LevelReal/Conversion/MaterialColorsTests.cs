using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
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
  /// A material with a color set has the color that the library picks for a piece: the first one without a seed.
  /// </summary>
  [Fact]
  public void Of_ColorSet_IsTheColorOfThePiece()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithColorSet(TestCatalogs.Wood);
    (int first, int second) = (TestCatalogs.SeedFor(catalog, TestCatalogs.Wood, TestCatalogs.FirstColor), TestCatalogs.SeedFor(catalog, TestCatalogs.Wood, TestCatalogs.SecondColor));

    // Act + Assert
    Assert.Equal(new Color(0x10, 0x20, 0x30), MaterialColors.Of(catalog, TestCatalogs.Wood));
    Assert.Equal(new Color(0x10, 0x20, 0x30), MaterialColors.Of(catalog, TestCatalogs.Wood, first));
    Assert.Equal(new Color(0x40, 0x50, 0x60), MaterialColors.Of(catalog, TestCatalogs.Wood, second));
    // Assert: The seed means nothing for a material with a color of its own.
    Assert.Equal(new Color(10, 20, 30), MaterialColors.Of(catalog, TestCatalogs.Facade, second));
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
  /// Every material of the editor's own catalogs has a color that can be read.
  /// </summary>
  [Fact]
  public void Of_OwnCatalogs_AllHaveAColor()
  {
    foreach (ThemeCatalogSource source in ThemeCatalogs.All)
    {
      // Arrange
      ThmCatalog? catalog = CatalogFiles.Load(source).Catalog;
      Assert.NotNull(catalog);

      // Act + Assert
      Assert.All(catalog.Assets.Materials, pair =>
      {
        Assert.Contains(MaterialColors.ColorParameter, pair.Value.Params);
        Assert.NotEqual(Error, MaterialColors.Of(catalog, pair.Key));
      });
    }
  }

  /// <summary>
  /// A color is exactly <c>#rrggbb</c>, in either letter case.
  /// </summary>
  [Theory]
  [InlineData("#c3cad3", 195, 202, 211)]
  [InlineData("#C3CAD3", 195, 202, 211)]
  [InlineData("#000000", 0, 0, 0)]
  [InlineData("#ffffff", 255, 255, 255)]
  public void Of_ValidColor_IsThatColor(string color, int red, int green, int blue)
  {
    // Act + Assert
    ThmCatalog catalog = TestCatalogs.WithParams("test.mat", (MaterialColors.ColorParameter, color));
    Assert.Equal(new Color((byte)red, (byte)green, (byte)blue), MaterialColors.Of(catalog, "test.mat"));
  }

  /// <summary>
  /// A material whose color isn't exactly <c>#rrggbb</c>, and no color set either, has the error color.
  /// </summary>
  [Theory]
  [InlineData("")]
  [InlineData("#abc")]
  [InlineData("#c3cad3ff")]
  [InlineData("c3cad3")]
  [InlineData("0c3cad3")]
  [InlineData("#c3cad")]
  [InlineData("#g3cad3")]
  [InlineData(" #c3cad3")]
  [InlineData("#c3cad3 ")]
  [InlineData("#+3cad3")]
  [InlineData("#c3-ad3")]
  public void Of_InvalidColor_IsError(string color)
  {
    // Arrange: Without the #, it names a color set that doesn't exist, which the library allows only in a catalog from a file.
    const string placeholder = "\"#written later\"";
    ThmCatalog catalog = TestCatalogs.Broken(TestCatalogs.WithParams("test.mat", (MaterialColors.ColorParameter, placeholder.Trim('"'))),
                                             (placeholder, $"\"{color}\"".PadRight(placeholder.Length)));
    Assert.Equal(color, catalog.Assets.Materials["test.mat"].Params[MaterialColors.ColorParameter]);

    // Act + Assert
    Assert.Equal(Error, MaterialColors.Of(catalog, "test.mat", colorSeed: 5));
  }

  /// <summary>
  /// A color in a key means nothing: only the catalog tells colors.
  /// </summary>
  [Fact]
  public void Of_KeyWithAColor_IsError()
  {
    // Act + Assert
    Assert.Equal(Error, MaterialColors.Of(null, "debug.fin.custom.#c3cad3"));
    Assert.Equal(Error, MaterialColors.Of(TestCatalogs.Surfaces(), "debug.fin.custom.#c3cad3"));
  }
}
