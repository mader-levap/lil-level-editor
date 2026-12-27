using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Tests for <see cref="MaterialShape"/>.
/// </summary>
public sealed class MaterialShapeTests
{
  /// <summary>
  /// Asks for the shape of a piece of an asset.
  /// </summary>
  /// <param name="catalog">Catalog.</param>
  /// <param name="key">Key of the asset.</param>
  /// <param name="variant">Look of the piece.</param>
  /// <returns>Whether it is a sphere, and what is wrong.</returns>
  private static (bool IsSphere, string? Problem) Ask(ThmCatalog catalog, string key, int variant = 0)
  {
    bool isSphere = MaterialShape.IsSphere(new LilMap(), catalog, new LilPiece { Variant = variant }, catalog.Assets.Assets[key], out string? problem);
    return (isSphere, problem);
  }

  /// <summary>
  /// Entities and dressings are spheres when their first material says so; other pieces, and other looks, are not.
  /// </summary>
  [Fact]
  public void IsSphere_FollowsFirstMaterial()
  {
    // Arrange: Wood is the first material of all these.
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialShape.ShapeParameter, MaterialShape.Sphere));

    // Act + Assert
    Assert.Equal((true, null), Ask(catalog, TestCatalogs.ChairKey));
    Assert.Equal((true, null), Ask(catalog, TestCatalogs.LockKey));
    Assert.Equal((false, null), Ask(catalog, TestCatalogs.RampKey));
    Assert.Equal((false, null), Ask(catalog, TestCatalogs.ChairKey, variant: 1)); // of concrete

    // Act + Assert: Only the second material, or none.
    Assert.Equal((false, null), Ask(TestCatalogs.WithParams(TestCatalogs.Facade, (MaterialShape.ShapeParameter, MaterialShape.Sphere)), TestCatalogs.ChairKey));
    Assert.Equal((false, null), Ask(TestCatalogs.Surfaces(), TestCatalogs.ChairKey));
  }

  /// <summary>
  /// An unknown shape is told and not guessed. A look that doesn't exist is told by who draws the piece.
  /// </summary>
  [Fact]
  public void IsSphere_UnknownShape_Told()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialShape.ShapeParameter, "Sphere"));

    // Act
    (bool isSphere, string? problem) = Ask(catalog, TestCatalogs.ChairKey);

    // Assert
    Assert.False(isSphere);
    Assert.Contains($"\"Sphere\" of the material {TestCatalogs.Wood}", problem);
    Assert.Equal((false, null), Ask(catalog, TestCatalogs.ChairKey, variant: 7));
  }

  /// <summary>
  /// A sphere stays in the middle of its box and is as wide as the smallest side, whichever that is and however the box is turned.
  /// </summary>
  [Theory]
  [InlineData(1.0f, 0.2f, 0.6f)]
  [InlineData(0.2f, 3.0f, 0.6f)]
  [InlineData(0.6f, 1.0f, 0.2f)]
  public void SphereIn_SmallestSideInTheMiddle(float x, float y, float z)
  {
    // Arrange
    var box = new LevelBox(new Vector3(1, 2, 3), Quaternion.RotationY(0.7f), new Vector3(x, y, z));

    // Act + Assert
    Assert.Equal(box with { Scale = new Vector3(0.2f) }, MaterialShape.SphereIn(box));
  }

  /// <summary>
  /// The markers of the editor's own catalogs that ask for a shape are spheres.
  /// </summary>
  [Fact]
  public void OwnCatalogs_NameNoUnknownShape()
  {
    int spheres = 0;
    foreach (ThemeCatalogSource source in ThemeCatalogs.All)
    {
      ThmCatalog catalog = CatalogFiles.Load(source).Catalog!;
      foreach (string key in catalog.Assets.Assets.Keys)
      {
        // Act
        (bool isSphere, string? problem) = Ask(catalog, key);

        // Assert
        Assert.True(problem == null, $"{source.Id}, {key}: {problem}");
        if (isSphere) spheres++;
      }
    }
    Assert.True(spheres > 0, "No marker is a sphere.");
  }
}
