using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Tests for <see cref="WearSets"/>: what wears out in which way.
/// </summary>
public sealed class WearSetsTests
{
  /// <summary>Key of the material that the tests give a wear.</summary>
  private const string Material = "test.material";

  /// <summary>Gets the names of all sets that a material can name.</summary>
  public static TheoryData<string> NaturalNames => new(WearSets.Natural.Select(set => set.Name));

  /// <summary>
  /// A material gets the set that it names.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  [Theory]
  [MemberData(nameof(NaturalNames))]
  public void Of_NamedSet_IsFound(string name)
  {
    // Act
    (WearSet? set, string? problem) = WearSets.Of(TestCatalogs.WithParams(Material, (WearSets.WearParameter, name)), Material);

    // Assert
    Assert.Equal(name, set?.Name);
    Assert.Null(problem);
  }

  /// <summary>
  /// Nothing wears out without saying so: a material that names no set, an unknown one, none, and any without a catalog. That is no
  /// problem.
  /// </summary>
  [Fact]
  public void Of_NothingNamed_StaysNew()
  {
    // Arrange: The pattern doesn't matter.
    ThmCatalog catalog = TestCatalogs.WithParams(Material, (SurfacePatterns.PatternParameter, "wallpaper"));

    // Act + Assert
    Assert.All([Material, "test.unknown", ""], key => Assert.Equal((null, null), WearSets.Of(catalog, key)));
    Assert.Equal((null, null), WearSets.Of(null, Material));
  }

  /// <summary>
  /// A name that isn't one of natural wear, written exactly so, is told along with the material. Corruption is no natural wear.
  /// </summary>
  /// <param name="name">Name.</param>
  [Theory]
  [InlineData("marble")]
  [InlineData("Plaster")]
  [InlineData("meat")]
  [InlineData("")]
  public void Of_UnknownName_IsReported(string name)
  {
    // Act
    (WearSet? set, string? problem) = WearSets.Of(TestCatalogs.WithParams(Material, (WearSets.WearParameter, name)), Material);

    // Assert
    Assert.Null(set);
    Assert.Contains($"{Material}: unknown wear '{name}'", problem);
  }

  /// <summary>
  /// A material can say how corruption lies on models, whatever is usual for the way it wears out. Nothing else of the set changes.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  /// <param name="text">What the material says.</param>
  /// <param name="follows">Whether corruption follows the texture coordinates.</param>
  [Theory]
  [InlineData("wood_paint", "true", true)]
  [InlineData("wood_paint", "false", false)]
  [InlineData("ceramic", "false", false)]
  public void Of_CorruptionFollowsImage_AsTheMaterialSays(string name, string text, bool follows)
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams(Material, (WearSets.WearParameter, name), (WearSets.CorruptionFollowsImageParameter, text));

    // Act
    (WearSet? set, string? problem) = WearSets.Of(catalog, Material);

    // Assert
    Assert.Null(problem);
    Assert.Equal(WearSets.Natural.Single(known => known.Name == name) with { CorruptionFollowsImage = follows }, set);
  }

  /// <summary>
  /// A wrong text is told along with the material, and the set stays as it is.
  /// </summary>
  [Fact]
  public void Of_WrongCorruptionFollowsImage_IsReportedAndIgnored()
  {
    // Act
    (WearSet? set, string? problem) = WearSets.Of(TestCatalogs.WithParams(Material, (WearSets.WearParameter, "wood_paint"), (WearSets.CorruptionFollowsImageParameter, "yes")), Material);

    // Assert
    Assert.Same(WearSets.WoodPaint, set);
    Assert.Contains($"{Material}: {WearSets.CorruptionFollowsImageParameter} is 'yes'", problem);
  }

  /// <summary>
  /// The editor's own catalogs name only sets that exist.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  [Theory]
  [InlineData(ThemeCatalogs.PlaceholderId)]
  [InlineData(ThemeCatalogs.HomeId)]
  public void Of_OwnCatalog_NoProblem(string id)
  {
    // Arrange
    ThmCatalog? catalog = CatalogFiles.Load(ThemeCatalogs.Find(id)!).Catalog;
    Assert.NotNull(catalog);

    // Act + Assert
    Assert.All(catalog.Assets.Materials.Keys, key => Assert.Null(WearSets.Of(catalog, key).Problem));
    Assert.Contains(catalog.Assets.Materials.Keys, key => WearSets.Of(catalog, key).Set != null);
  }

  /// <summary>
  /// No set is there for nothing: a material of one of the editor's own catalogs names it.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  [Theory]
  [MemberData(nameof(NaturalNames))]
  public void Natural_IsUsedByOwnCatalog(string name)
  {
    // Arrange
    string[] ids = [ThemeCatalogs.PlaceholderId, ThemeCatalogs.HomeId];
    IEnumerable<ThmMaterial> materials = ids.SelectMany(id => CatalogFiles.Load(ThemeCatalogs.Find(id)!).Catalog!.Assets.Materials.Values);

    // Act + Assert
    Assert.Contains(materials, material => material.Params.GetValueOrDefault(WearSets.WearParameter) == name);
  }

  /// <summary>
  /// Looks of corruption are found by name in any case; sets for natural wear are none of them.
  /// </summary>
  [Fact]
  public void FindCorruption_ByName()
  {
    // Act + Assert
    Assert.Same(WearSets.Veins, WearSets.FindCorruption("VEINS"));
    Assert.Null(WearSets.FindCorruption(WearSets.Plaster.Name));
    Assert.Null(WearSets.FindCorruption(null));
  }

  /// <summary>
  /// The looks of corruption; the test picture is none of them, nor any other set of damage.
  /// </summary>
  [Fact]
  public void Corruptions_HaveNoTestPicture()
  {
    // Act + Assert
    Assert.Equal(["meat", "veins"], WearSets.Corruptions.Select(set => set.Name));
    Assert.All(WearSets.All, set => Assert.Null(set.Picture));
    Assert.Null(WearSets.FindCorruption(WearSets.Debug.Name));
    Assert.NotNull(WearSets.Debug.Picture);
  }

  /// <summary>
  /// A test picture is drawn alone, everywhere and at full strength, whatever the numbers say. Without one, everything is drawn as the numbers say.
  /// </summary>
  /// <param name="wear">Wear.</param>
  /// <param name="corruption">Corruption.</param>
  /// <param name="unevenness">Unevenness.</param>
  [Theory]
  [InlineData(0.0f, 0.0f, 0.7f)]
  [InlineData(0.3f, 0.4f, 1.0f)]
  public void LevelWear_Drawn_TestPictureIsAlone(float wear, float corruption, float unevenness)
  {
    // Arrange
    LevelWear shown = new LevelWear(wear, corruption, WearSets.Veins.Name) { Unevenness = unevenness, ModelPatternScale = 1.5f };
    LevelWear ofWear = shown with { DebugUv = EnDebugUv.Wear }, ofCorruption = shown with { DebugUv = EnDebugUv.Corruption };

    // Act + Assert: Everything else stays.
    Assert.Equal(shown, shown.Drawn());
    Assert.Equal(ofWear with { Wear = 1.0f, Corruption = 0.0f, Unevenness = 0.0f }, ofWear.Drawn());
    Assert.Equal(ofCorruption with { Wear = 0.0f, Corruption = 1.0f, Unevenness = 0.0f }, ofCorruption.Drawn());
  }

  /// <summary>
  /// The test picture is as large as the images it stands for, and only the chosen one is replaced. What doesn't wear out has no wear to show.
  /// </summary>
  [Fact]
  public void LevelWear_DrawnSets_TestPictureHasTheirSize()
  {
    foreach (EnDebugUv debugUv in Enum.GetValues<EnDebugUv>())
    {
      foreach (WearSet natural in WearSets.Natural)
      {
        foreach (WearSet look in WearSets.Corruptions)
        {
          // Arrange
          LevelWear shown = LevelWear.None with { CorruptionSet = look.Name, DebugUv = debugUv };

          // Act
          WearSet? wear = shown.DrawnWear(natural), corruption = shown.DrawnCorruption();

          // Assert
          Assert.Equal(debugUv == EnDebugUv.Wear ? WearSets.Debug with { SizeMetres = natural.SizeMetres } : natural, wear);
          Assert.Equal(debugUv == EnDebugUv.Corruption ? WearSets.Debug with { SizeMetres = look.SizeMetres } : look, corruption);
          Assert.Null(shown.DrawnWear(null));
        }
      }
    }
  }

  /// <summary>
  /// A choice of the test picture that doesn't exist is a problem.
  /// </summary>
  [Fact]
  public void LevelWear_UnknownDebugUv_IsProblem()
  {
    // Act + Assert
    Assert.All(Enum.GetValues<EnDebugUv>(), known => Assert.Null((LevelWear.None with { DebugUv = known }).Problem()));
    Assert.Contains("77", (LevelWear.None with { DebugUv = (EnDebugUv)77 }).Problem());
  }

  /// <summary>
  /// Corruption follows the texture coordinates on what is often round. Not on wood, whose boards have coordinates in different directions.
  /// </summary>
  /// <param name="name">Name of the set.</param>
  /// <param name="follows">Whether corruption follows them.</param>
  [Theory]
  [InlineData("metal", true)]
  [InlineData("metal_paint", true)]
  [InlineData("chrome", true)]
  [InlineData("ceramic", true)]
  [InlineData("plastic", true)]
  [InlineData("plastic_colored", true)]
  [InlineData("soap", true)]
  [InlineData("cloth", true)]
  [InlineData("paper", true)]
  [InlineData("cardboard", true)]
  [InlineData("wood_paint", false)]
  [InlineData("wood_floor", false)]
  public void Natural_CorruptionFollowsImageOnRoundThings(string name, bool follows)
  {
    // Act + Assert
    Assert.Equal(follows, WearSets.Natural.Single(set => set.Name == name).CorruptionFollowsImage);
  }

  /// <summary>
  /// The numbers of every set are ones the shader can use.
  /// </summary>
  [Fact]
  public void All_HaveUsableNumbers()
  {
    // Assert: Names differ, and nothing divides by zero in the shader.
    Assert.Distinct(WearSets.All.Select(set => set.Name));
    Assert.All(WearSets.All, set =>
    {
      Assert.True(set.SizeMetres > 0.0f);
      Assert.True(set.DepositSoftness > 0.0f);
      Assert.InRange(set.LossStart, 0.0f, 0.99f);
      Assert.InRange(set.DepositStart, 0.0f, 0.99f);
      Assert.InRange(set.LossShare, 0.0f, 1.0f);
      Assert.InRange(set.OwnColor, 0.0f, 1.0f);
    });

    // Assert: The shader has no number of its own for what corruption lays bare, and the test picture shows its real colors.
    Assert.All([.. WearSets.Corruptions, WearSets.Debug], set => Assert.Equal(0.0f, set.OwnColor));
  }

  /// <summary>
  /// The sizes of the pattern have limits, both included.
  /// </summary>
  /// <param name="scale">Size.</param>
  /// <param name="isRight">Whether it is allowed.</param>
  [Theory]
  [InlineData(LevelWear.MinPatternScale, true)]
  [InlineData(LevelWear.MaxPatternScale, true)]
  [InlineData(0.0f, false)]
  [InlineData(4.5f, false)]
  [InlineData(float.NaN, false)]
  public void LevelWear_PatternScale_HasLimits(float scale, bool isRight)
  {
    // Act + Assert
    Assert.Equal(isRight, (LevelWear.None with { WallPatternScale = scale }).Problem() == null);
    Assert.Equal(isRight, (LevelWear.None with { ModelPatternScale = scale }).Problem() == null);
  }

  /// <summary>
  /// Values outside of 0 to 1 and unknown looks are a problem.
  /// </summary>
  /// <param name="wear">Wear.</param>
  /// <param name="corruption">Corruption.</param>
  /// <param name="set">Look of corruption.</param>
  /// <param name="expected">Part of the problem; null when there is none.</param>
  [Theory]
  [InlineData(0.0f, 1.0f, "meat", null)]
  [InlineData(-0.1f, 0.0f, "meat", "Wear")]
  [InlineData(float.NaN, 0.0f, "meat", "Wear")]
  [InlineData(0.0f, 1.1f, "meat", "Corruption")]
  [InlineData(0.0f, 0.0f, "plaster", "plaster")]
  public void LevelWear_Problem(float wear, float corruption, string set, string? expected)
  {
    // Act
    string? problem = new LevelWear(wear, corruption, set).Problem();

    // Assert
    if (expected == null) Assert.Null(problem);
    else Assert.Contains(expected, problem);
  }
}
