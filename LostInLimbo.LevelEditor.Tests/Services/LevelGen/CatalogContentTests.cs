using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Tests for <see cref="CatalogContent"/>.
/// </summary>
public sealed class CatalogContentTests
{
  /// <summary>
  /// The same catalog, one of the same content and two missing ones are equal.
  /// </summary>
  [Fact]
  public void AreEqual_SameContent_True()
  {
    // Arrange
    ThmCatalog catalog = DebugThemeCatalog.Create();

    // Act + Assert
    Assert.True(CatalogContent.AreEqual(catalog, catalog), "Same instance.");
    Assert.True(CatalogContent.AreEqual(catalog, DebugThemeCatalog.Create()), "Equal content.");
    Assert.True(CatalogContent.AreEqual(null, null), "Both missing.");
  }

  /// <summary>
  /// A missing catalog and a difference in any part are found, whichever comes first.
  /// </summary>
  [Fact]
  public void AreEqual_AnyPartDiffers_False()
  {
    // Arrange: One change per part.
    ThmCatalog catalog = DebugThemeCatalog.Create();
    var degeneration = catalog.Degeneration with { ComponentMismatch = catalog.Degeneration.ComponentMismatch + 0.1f };
    var theme = catalog.Themes.Values.First();
    (string Name, ThmCatalog? Other)[] cases =
    [
      ("missing", null),
      ("assets", TestCatalogs.WithExtraMaterial()),
      ("degeneration", ThmCatalog.Create(catalog.Assets, degeneration, catalog.Themes.Values)),
      ("theme", ThmCatalog.Create(catalog.Assets, catalog.Degeneration, [theme with { Weight = theme.Weight + 1 }])),
      ("no theme", ThmCatalog.Create(catalog.Assets, catalog.Degeneration, [])),
    ];

    foreach ((string name, ThmCatalog? other) in cases)
    {
      // Act + Assert: Different both ways.
      Assert.False(CatalogContent.AreEqual(catalog, other), name);
      Assert.False(CatalogContent.AreEqual(other, catalog), name);
    }
  }
}
