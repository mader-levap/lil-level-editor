using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="MaterialPictures"/> and <see cref="TextureArea"/>.
/// </summary>
public sealed class MaterialPicturesTests
{
  /// <summary>Digits to which coordinates in an image are compared.</summary>
  private const int Digits = 5;

  /// <summary>Coordinates in the image for a point of the picture on a model.</summary>
  /// <param name="area">The area.</param>
  /// <param name="right">Meters from the left edge.</param>
  /// <param name="up">Meters from the lower edge.</param>
  /// <returns>As the shader does it, from the coordinates that Stride makes of those of Blender.</returns>
  private static Vector2 InImage(TextureArea area, float right, float up) => new Vector2(right, 1.0f - up) * area.Scale + area.Offset;

  /// <summary>
  /// The corners of the picture on a model are those of its place in the image, whose rows are counted from above.
  /// </summary>
  [Fact]
  public void AreaOf_CornersAreThoseOfTheRect()
  {
    // Arrange: 80 x 40 pixels at 100, 50 in an image of 200 x 100.
    ThmTextureSet set = TestCatalogs.TextureSet;

    // Act
    TextureArea area = TextureArea.Of(set, set.Textures[1].Rect);

    // Assert: Lower left, upper left and lower right corner.
    AssertEqual(new Vector2(0.5f, 0.9f), InImage(area, 0.0f, 0.0f));
    AssertEqual(new Vector2(0.5f, 0.5f), InImage(area, 0.0f, set.Size.Y));
    AssertEqual(new Vector2(0.9f, 0.9f), InImage(area, set.Size.X, 0.0f));
  }

  /// <summary>
  /// The picture of a material is that which the library draws for the number of the piece; the first one without a number.
  /// </summary>
  [Fact]
  public void Of_TextureSet_IsThePictureOfTheNumber()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithTextureSet(TestCatalogs.Wood);
    ThmTextureSet set = TestCatalogs.TextureSet;

    // Act + Assert
    Assert.Equal((TextureArea.Of(set, set.Textures[0].Rect), null), MaterialPictures.Of(catalog, TestCatalogs.Wood, 0));
    for (int index = 0; index < set.Textures.Count; index++)
      Assert.Equal((TextureArea.Of(set, set.Textures[index].Rect), null), MaterialPictures.Of(catalog, TestCatalogs.Wood, TestCatalogs.SeedForPicture(catalog, TestCatalogs.Wood, index)));
  }

  /// <summary>
  /// Without a texture set there is nothing, and nothing is wrong.
  /// </summary>
  [Fact]
  public void Of_NoTextureSet_IsNothing()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();

    // Act + Assert: A material without one, an unknown one, none, and no catalog.
    Assert.Equal((null, null), MaterialPictures.Of(catalog, TestCatalogs.Wood, 5));
    Assert.Equal((null, null), MaterialPictures.Of(catalog, "gone", 5));
    Assert.Equal((null, null), MaterialPictures.Of(catalog, "", 5));
    Assert.Equal((null, null), MaterialPictures.Of(null, TestCatalogs.Wood, 5));
  }

  /// <summary>
  /// What a catalog that nobody checked may say is told, with the name of the material.
  /// </summary>
  /// <param name="old">Part of the catalog's JSON.</param>
  /// <param name="changed">What replaces it.</param>
  [Theory]
  [InlineData("[200,100]", "[  0,100]")] // no width of the image
  [InlineData("[200,100]", "[200, -1]")]
  [InlineData("[0.5,0.25]", "[0.0,0.25]")] // no width of the pictures
  [InlineData("[0.5,0.25]", "[0.5,-0.2]")]
  [InlineData("[0,0,80,40]", "[0,0,80, 0]")] // no height of the first picture
  [InlineData("\"textureSet\":\"test.label\"", "\"textureSet\":\"gone.label\"")]
  public void Of_BadTextureSet_TellsWhy(string old, string changed)
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Broken(TestCatalogs.WithTextureSet(TestCatalogs.Wood), (old, changed));

    // Act: The first picture.
    (TextureArea? area, string? problem) = MaterialPictures.Of(catalog, TestCatalogs.Wood, 0);

    // Assert
    Assert.Null(area);
    Assert.Contains(TestCatalogs.Wood, problem);
  }

  /// <summary>Compares two points of an image.</summary>
  private static void AssertEqual(Vector2 expected, Vector2 actual)
  {
    Assert.Equal(expected.X, actual.X, Digits);
    Assert.Equal(expected.Y, actual.Y, Digits);
  }
}
