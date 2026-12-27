using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelGen;

/// <summary>
/// Tests for <see cref="CatalogLibrary"/>, with a made-up way to read files.
/// </summary>
public sealed class CatalogLibraryTests
{
  /// <summary>Two catalogs.</summary>
  private static readonly ThemeCatalogSource[] TwoSources = [new("one", "First one", "One", [StartForm.LibraryBuilder]), new("two", "Second one", "Two", [StartForm.LibraryBuilder])];

  /// <summary>Catalogs read, in order.</summary>
  private readonly List<ThemeCatalogSource> _reads = [];

  /// <summary>
  /// Creates a library whose second catalog is broken.
  /// </summary>
  /// <param name="selectedId">Id of the catalog picked first.</param>
  /// <returns>The library.</returns>
  private CatalogLibrary Create(string? selectedId = null) => new(TwoSources, source =>
  {
    _reads.Add(source);
    return source.Id == "two" ? LoadedCatalog.Unusable(["Broken."]) : LoadedCatalog.Usable(TestCatalogs.WithId(source.Id));
  }, selectedId);

  /// <summary>
  /// The saved pick is taken over in any case; without a known one the first catalog is picked.
  /// </summary>
  /// <param name="saved">Saved id.</param>
  /// <param name="expected">Id of the catalog picked.</param>
  [Theory]
  [InlineData("two", "two")]
  [InlineData("TWO", "two")]
  [InlineData("gone", "one")]
  [InlineData("", "one")]
  [InlineData(null, "one")]
  public void Constructor_PicksSavedOrFirst(string? saved, string expected) => Assert.Equal(expected, Create(saved).Selected.Id);

  /// <summary>
  /// Listing, finding and picking catalogs reads no files.
  /// </summary>
  [Fact]
  public void WithoutGet_NothingRead()
  {
    // Act
    CatalogLibrary library = Create();
    library.Select("TWO");

    // Assert
    Assert.Equal(TwoSources, library.Sources);
    Assert.Same(TwoSources[1], library.Selected);
    Assert.Same(TwoSources[0], library.Find("One"));
    Assert.Null(library.Find("three"));
    Assert.Null(library.Find(null));
    Assert.Empty(_reads);
  }

  /// <summary>
  /// The files of each catalog are read once, also when they are broken; a catalog that nobody asks for isn't read.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  /// <param name="usable">Whether it can be used.</param>
  [Theory]
  [InlineData("one", true)]
  [InlineData("two", false)]
  public void Get_ReadsOnce(string id, bool usable)
  {
    // Arrange
    CatalogLibrary library = Create();

    // Act
    LoadedCatalog first = library.Get(id);
    LoadedCatalog second = library.Get(id.ToUpperInvariant());

    // Assert: The same outcome, read once, and the pick is still the first.
    Assert.Same(first, second);
    Assert.Equal(usable, first.Catalog != null);
    Assert.Equal(id, Assert.Single(_reads).Id);
    Assert.Equal("one", library.Selected.Id);
  }

  /// <summary>
  /// A catalog that doesn't exist can neither be picked nor read; the pick stays.
  /// </summary>
  [Fact]
  public void UnknownId_Throws()
  {
    // Arrange
    CatalogLibrary library = Create("two");

    // Act + Assert
    Assert.Throws<ArgumentException>(() => library.Select("three"));
    Assert.Throws<ArgumentException>(() => library.Get("three"));
    Assert.Equal("two", library.Selected.Id);
  }

  /// <summary>
  /// A list without catalogs, or with one id twice, is refused.
  /// </summary>
  /// <param name="ids">Ids in the list.</param>
  [Theory]
  [InlineData]
  [InlineData("one", "ONE")]
  public void Constructor_BadList_Throws(params string[] ids) => Assert.Throws<ArgumentException>(
    () => new CatalogLibrary([.. ids.Select(id => new ThemeCatalogSource(id, id, id, [StartForm.LibraryBuilder]))], _ => LoadedCatalog.Unusable(["Broken."])));
}
