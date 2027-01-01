using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Tests for <see cref="SurfacePatterns"/> and the pattern images themselves.
/// </summary>
public sealed class SurfacePatternsTests
{
  /// <summary>Key of the material that the tests give a pattern.</summary>
  private const string Material = "test.material";

  /// <summary>Surface keys of its step edges, rungs and leaves, as the realizer makes them.</summary>
  private const string Edge = Material + "|edge", Rung = Material + "|rung";

  /// <summary>Names of the patterns that change the brightness of a color, and of boards.</summary>
  private const string Steel = "steel.painted", Wood = "wood", PaintedWood = "wood.painted";

  /// <summary>Patterns of parts, which no material can name.</summary>
  private static readonly SurfacePattern[] PartPatterns = [.. new[] { Edge, Rung }.Select(key => SurfacePatterns.Of(key, null))];

  /// <summary>
  /// A catalog whose material <see cref="Material"/> names a pattern.
  /// </summary>
  /// <param name="name">Name of the pattern.</param>
  /// <param name="color">Color of the material.</param>
  /// <returns>A new catalog.</returns>
  private static ThmCatalog Naming(string name, string color = "#646464") =>
    TestCatalogs.WithParams(Material, (SurfacePatterns.PatternParameter, name), (MaterialColors.ColorParameter, color));

  /// <summary>
  /// Gets a pattern by its name, as a material gets it.
  /// </summary>
  /// <param name="name">Name of the pattern.</param>
  /// <returns>The pattern.</returns>
  private static SurfacePattern Named(string name) => SurfacePatterns.Of(Material, Naming(name));

  /// <summary>
  /// Patterns whose height doesn't change up the image: the plain one is flat, and the wallpaper has vertical stripes. Their
  /// green is the same everywhere, so it has no direction to check.
  /// </summary>
  private static readonly string[] EvenUpward = [SurfacePatterns.Plain.File, Debug + "Wallpaper.png"];

  /// <summary>Folders of the patterns' images: those made for the debug theme and those made for Home.</summary>
  private const string Debug = "AdvPlaceholder/Geometry/", Home = "Home/Geometry/";

  /// <summary>Patterns that one color can't make, with a material of Home that has them.</summary>
  private static readonly Dictionary<string, string> OwnColors = new()
  {
    ["tile.mosaic"] = "home.fin.wall.tile.mosaic.blue", ["tile.soviet"] = "home.fin.wall.tile.soviet",
    ["tile.checker"] = "home.fin.floor.tile.checker", ["lino.parquet"] = "home.fin.floor.lino.patterned",
  };

  /// <summary>Edge lengths of Home's tiles, meters: along the image and up the image.</summary>
  private static readonly Dictionary<string, (float Width, float Height)> TileSizes = new()
  {
    ["tile.small"] = (0.1f, 0.1f), ["tile.large"] = (0.6f, 0.3f), ["tile.mosaic"] = (0.025f, 0.025f), ["tile.soviet"] = (0.15f, 0.15f),
    ["tile.floor"] = (0.3f, 0.3f), ["tile.checker"] = (0.2f, 0.2f), ["lino.parquet"] = (0.125f, 0.125f),
  };

  /// <summary>Least average light of a pattern, so its finish doesn't get much darker than its color.</summary>
  private const float MinBrightness = 0.8f;

  /// <summary>
  /// Every name stands for an image of its own.
  /// </summary>
  [Fact]
  public void Of_NamedPattern_HasItsImage()
  {
    // Arrange
    var files = new Dictionary<string, string>
    {
      ["plain"] = Debug + "Plain.png", ["wallpaper"] = Debug + "Wallpaper.png", ["ceiling"] = Debug + "Ceiling.png", ["roof"] = Debug + "Roof.png",
      ["facade"] = Debug + "Facade.png", ["fundament"] = Debug + "Fundament.png", ["concrete"] = Debug + "Concrete.png",
      [Steel] = Debug + "PaintedSteel.png", ["wood.floor"] = Debug + "FloorWood.png", [Wood] = Debug + "DoorWood.png",
      [PaintedWood] = Debug + "PaintedWood.png", ["metal.smooth"] = Debug + "SmoothMetal.png",
      ["tile.small"] = Home + "Tile/TileSmall.png", ["tile.large"] = Home + "Tile/TileLarge.png", ["tile.mosaic"] = Home + "Tile/TileMosaic.png",
      ["tile.soviet"] = Home + "Tile/TileSoviet.png", ["tile.floor"] = Home + "Tile/TileFloor.png", ["tile.checker"] = Home + "Tile/TileChecker.png",
      ["lino.marbled"] = Home + "Lino/LinoMarbled.png", ["lino.speckled"] = Home + "Lino/LinoSpeckled.png", ["lino.parquet"] = Home + "Lino/LinoParquet.png",
      ["plaster.textured"] = Home + "Plaster/PlasterTextured.png", ["paint"] = Home + "Plaster/Paint.png",
    };

    // Act + Assert: All names, and nothing is wrong with any.
    Assert.Equal(files.Keys.Order(), SurfacePatterns.Names.Order());
    Assert.All(files, entry => Assert.Equal(entry.Value, Named(entry.Key).File));
    Assert.All(files.Keys, name => Assert.Null(SurfacePatterns.ProblemOf(Material, Naming(name))));
    Assert.Same(SurfacePatterns.Plain, Named("plain"));
  }

  /// <summary>
  /// The parts of stairs and ladders have patterns of their own.
  /// </summary>
  [Fact]
  public void Of_Parts_HaveTheirOwnPatterns() =>
    Assert.Equal([Debug + "StairsEdge.png", Debug + "PaintedRung.png"], PartPatterns.Select(pattern => pattern.File));

  /// <summary>
  /// The materials of the editor's own catalogs ask for nothing that doesn't exist.
  /// </summary>
  /// <param name="id">Id of the catalog.</param>
  [Theory]
  [InlineData(ThemeCatalogs.PlaceholderId)]
  [InlineData(ThemeCatalogs.HomeId)]
  public void ProblemOf_OwnCatalog_None(string id)
  {
    // Arrange
    ThmCatalog? catalog = CatalogFiles.Load(ThemeCatalogs.Find(id)!).Catalog;

    // Act + Assert
    Assert.NotNull(catalog);
    Assert.All(catalog.Assets.Materials.Keys, key => Assert.Null(SurfacePatterns.ProblemOf(key, catalog)));
  }

  /// <summary>
  /// The grain of wood runs along the board, which is to the right in the image: there, brightness changes much less than
  /// across. The pattern has a line distance, or it wouldn't follow the board, and the image holds a whole number of them.
  /// </summary>
  /// <param name="name">Name of a pattern for boards.</param>
  [Theory]
  [InlineData(Wood)]
  [InlineData(PaintedWood)]
  public void Wood_GrainRunsToTheRight(string name)
  {
    // Arrange
    SurfacePattern pattern = Named(name);
    LevelImage image = Read(pattern, EnPatternMap.Color);
    const int step = 4; // pixels

    // Act
    double along = 0.0, across = 0.0;
    for (int y = 0; y < image.Height - step; y++)
      for (int x = 0; x < image.Width - step; x++)
      {
        int grey = image.Pixels[y * image.Width + x].R;
        along += Math.Abs(image.Pixels[y * image.Width + x + step].R - grey);
        across += Math.Abs(image.Pixels[(y + step) * image.Width + x].R - grey);
      }

    // Assert: Brightness changes more across, and the image holds a whole number of lines.
    Assert.True(across > 2.0 * along, $"Brightness changes by {along:0} along the grain and {across:0} across.");
    float lines = pattern.SizeMetres / pattern.LineSpacing;
    Assert.True(pattern.LineSpacing > 0.0f && lines == MathF.Round(lines), $"Line distance {pattern.LineSpacing}.");
  }

  /// <summary>
  /// Materials are tinted with their color in the given catalog, with or without a pattern. Only painted steel, whose image is
  /// dark, is made brighter, and patterns with colors of their own aren't tinted.
  /// </summary>
  [Fact]
  public void TintOf_IsTheSurfacesColor()
  {
    // Act + Assert
    Assert.All(OwnColors.Keys, name => Assert.Equal(Color.White, SurfacePatterns.TintOf(Material, Naming(name, "#0A141E"))));
    Assert.All(SurfacePatterns.Names.Where(name => name != Steel && !OwnColors.ContainsKey(name)), name => Assert.Equal(new Color(10, 20, 30), SurfacePatterns.TintOf(Material, Naming(name, "#0A141E"))));
    Assert.Equal(new Color(16, 32, 48), SurfacePatterns.TintOf(Material, Naming(Steel, "#0A141E")));
    ThmCatalog other = TestCatalogs.Surfaces();
    Assert.All([TestCatalogs.Concrete, "", "test.unknown"], key => Assert.Equal(MaterialColors.Of(other, key), SurfacePatterns.TintOf(key, other)));
  }

  /// <summary>
  /// Step edges and rungs have the pattern of their part and follow the material of their stairs or ladder, whatever that is: edges
  /// darker, rungs in the tint that a ladder's rails have. A tint stops at white.
  /// </summary>
  [Fact]
  public void EdgeOfAndRungOf_FollowTheMaterial()
  {
    // Arrange
    ThmCatalog stairs = Naming("concrete", "#969696"), ladder = Naming(Steel), test = TestCatalogs.Surfaces();

    // Act + Assert: The keys of the other tests.
    Assert.Equal((Edge, Rung), (SurfacePatterns.EdgeOf(Material), SurfacePatterns.RungOf(Material)));
    // Assert: They wear out like it, too.
    Assert.All([Material, Edge, Rung], key => Assert.Equal(Material, SurfacePatterns.MaterialOf(key)));
    Assert.All(["", SurfacePatterns.EdgeOf("")], key => Assert.Empty(SurfacePatterns.MaterialOf(key)));
    // Assert: The same patterns for any material, also for none.
    Assert.All([TestCatalogs.Concrete, ""], key => Assert.Same(SurfacePatterns.Of(Edge, null), SurfacePatterns.Of(SurfacePatterns.EdgeOf(key), null)));
    Assert.All([TestCatalogs.Concrete, ""], key => Assert.Same(SurfacePatterns.Of(Rung, null), SurfacePatterns.Of(SurfacePatterns.RungOf(key), null)));
    // Assert: Stairs of 150 gray have edges of 104. Concrete is (100, 110, 120).
    Assert.Equal(new Color(104, 104, 104), SurfacePatterns.TintOf(Edge, stairs));
    Assert.Equal(new Color(69, 76, 83), SurfacePatterns.TintOf(SurfacePatterns.EdgeOf(TestCatalogs.Concrete), test));
    Assert.Equal(SurfacePatterns.TintOf(Material, ladder), SurfacePatterns.TintOf(Rung, ladder));
    Assert.Equal(new Color(160, 176, 192), SurfacePatterns.TintOf(SurfacePatterns.RungOf(TestCatalogs.Concrete), test));
    Assert.Equal(Color.White, SurfacePatterns.TintOf(SurfacePatterns.RungOf("test.white"), TestCatalogs.WithParams("test.white", ("color", "#ffffff"))));
  }

  /// <summary>
  /// A surface with the color seed of its piece has the pattern and the material of the same surface without it, but the color that the piece
  /// gets from a color set. That goes for its parts too.
  /// </summary>
  [Fact]
  public void InColorOf_KeepsPatternAndMaterial_AndPicksTheColor()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithColorSet(Material, (SurfacePatterns.PatternParameter, "concrete"));
    int seed = TestCatalogs.SeedFor(catalog, Material, TestCatalogs.SecondColor);
    string key = SurfacePatterns.InColorOf(Material, seed), other = SurfacePatterns.InColorOf(Material, -seed);

    // Act + Assert: Nothing is added without a seed or a material, and different seeds are different surfaces.
    Assert.Equal((Material, ""), (SurfacePatterns.InColorOf(Material, 0), SurfacePatterns.InColorOf("", seed)));
    Assert.Equal(3, new[] { Material, key, other }.Distinct().Count());
    foreach ((string plain, string colored, string negative) in new[]
             { (Material, key, other), (Edge, SurfacePatterns.EdgeOf(key), SurfacePatterns.EdgeOf(other)), (Rung, SurfacePatterns.RungOf(key), SurfacePatterns.RungOf(other)) })
    {
      Assert.Equal(SurfacePatterns.Of(plain, catalog), SurfacePatterns.Of(colored, catalog));
      Assert.Equal((Material, Material), (SurfacePatterns.MaterialOf(colored), SurfacePatterns.MaterialOf(negative)));
      Assert.Null(SurfacePatterns.ProblemOf(colored, catalog));
      // Assert: As for a material with exactly that color.
      Assert.Equal(SurfacePatterns.TintOf(plain, Naming("concrete", TestCatalogs.SecondColor)), SurfacePatterns.TintOf(colored, catalog));
      Assert.Equal(SurfacePatterns.TintOf(plain, Naming("concrete", TestCatalogs.FirstColor)), SurfacePatterns.TintOf(plain, catalog));
    }
  }

  /// <summary>
  /// The ladder is mostly paint, on average in the ladder's color, with some spots of brighter, bare metal.
  /// </summary>
  /// <param name="surfaceKey">Surface of the ladder.</param>
  [Theory]
  [InlineData(Material)]
  [InlineData(Rung)]
  public void Ladder_IsPaintInItsColorWithSomeMetal(string surfaceKey)
  {
    // Arrange
    ThmCatalog catalog = Naming(Steel, "#6E7887"); // (110, 120, 135)
    SurfacePattern pattern = SurfacePatterns.Of(surfaceKey, catalog);
    Color tint = SurfacePatterns.TintOf(surfaceKey, catalog);
    Color[] color = Read(pattern, EnPatternMap.Color).Pixels, metalness = Read(pattern, EnPatternMap.Metalness).Pixels;

    // Act
    float metalShare = metalness.Count(pixel => pixel.R > byte.MaxValue / 2) / (float)metalness.Length;
    float paintShare = metalness.Count(pixel => pixel.R == 0) / (float)metalness.Length;
    float paint = (float)color.Where((_, index) => metalness[index].R == 0).Average(pixel => MathUtil.SRgbToLinear(pixel.R / 255.0f));
    float metal = (float)color.Where((_, index) => metalness[index].R == byte.MaxValue).Average(pixel => MathUtil.SRgbToLinear(pixel.R / 255.0f));

    // Assert: Little metal, mostly paint; the metal is brighter, and the tinted paint has the ladder's color.
    Assert.InRange(metalShare, 0.02f, 0.15f);
    Assert.True(paintShare > 0.8f, $"Only {paintShare:P0} is paint.");
    Assert.True(metal > 1.5f * paint, $"Metal ({metal:0.00}) must be clearly brighter than paint ({paint:0.00}).");
    foreach ((byte actual, byte expected) in new (byte, byte)[] { (tint.R, 110), (tint.G, 120), (tint.B, 135) })
      Assert.Equal(expected, 255.0f * MathUtil.LinearToSRgb(paint * MathUtil.SRgbToLinear(actual / 255.0f)), MaxPaintError);
  }

  /// <summary>
  /// The ladder's paint isn't one even color: its brightness varies from place to place, also apart from bare metal.
  /// </summary>
  [Fact]
  public void Ladder_PaintIsUneven()
  {
    // Arrange
    SurfacePattern pattern = Named(Steel);
    Color[] metalness = Read(pattern, EnPatternMap.Metalness).Pixels;

    // Act
    double[] paint = Read(pattern, EnPatternMap.Color).Pixels.Where((_, index) => metalness[index].R == 0).Select(pixel => (double)pixel.R).ToArray();
    double average = paint.Average(), deviation = Math.Sqrt(paint.Average(grey => Math.Pow(grey - average, 2)));

    // Assert: Clearly uneven.
    Assert.True(deviation > 12.0, $"The paint's grey deviates by only {deviation:0.0} from {average:0}.");
  }

  /// <summary>
  /// Strips have lines at every multiple of the distance the pattern names. As the middle of a strip lies on one of them, three
  /// whole lines fit onto it, with none cut at the edges.
  /// </summary>
  /// <param name="surfaceKey">Surface of the strip.</param>
  /// <param name="depth">Its size across the lines, meters.</param>
  [Theory]
  [InlineData(Edge, FeatureRectangles.EdgeDepth)]
  [InlineData(Rung, LadderLayout.RungSize)]
  public void Strips_HaveWholeLines(string surfaceKey, float depth)
  {
    // Arrange
    SurfacePattern pattern = SurfacePatterns.Of(surfaceKey, null);
    LevelImage image = Read(pattern, EnPatternMap.Color);
    float lines = pattern.SizeMetres / pattern.LineSpacing;

    // Act: Brightness of a row, given in lines from the upper edge.
    double RowAt(double line) => image.Pixels.Skip((int)Math.Floor(line / lines * image.Height) * image.Width).Take(image.Width).Average(pixel => (double)pixel.R);

    // Assert: A whole number of lines in the image, each darker than what is beside it, and the strip's edges between two lines.
    Assert.Equal(MathF.Round(lines), lines, 1e-3f);
    for (int line = 0; line < (int)MathF.Round(lines); line++)
      Assert.True(RowAt(line + 0.03) < 0.8 * RowAt(line + 0.5), $"No line at {line} of {lines}: {RowAt(line + 0.03):0} beside {RowAt(line + 0.5):0}.");
    float edge = depth / 2 / pattern.LineSpacing; // the outer lines are at 1
    Assert.InRange(edge, 1.3f, 1.7f);
  }

  /// <summary>
  /// No material, unknown ones and those that name no pattern get the plain one. No key stands for a pattern.
  /// </summary>
  /// <param name="materialKey">Key of the material.</param>
  [Theory]
  [InlineData("")]
  [InlineData("test.unknown")]
  [InlineData(TestCatalogs.Concrete)]
  [InlineData(Material)]
  public void Of_NoNamedPattern_IsPlain(string materialKey)
  {
    // Arrange: No catalog, one that lacks the material, and one where it has a color only.
    ThmCatalog?[] catalogs = [null, TestCatalogs.Surfaces(), TestCatalogs.WithParams(Material, (MaterialColors.ColorParameter, "#CDBE96"))];

    // Act + Assert
    Assert.All(catalogs, catalog =>
    {
      Assert.Same(SurfacePatterns.Plain, SurfacePatterns.Of(materialKey, catalog));
      Assert.Null(SurfacePatterns.ProblemOf(materialKey, catalog));
    });
  }

  /// <summary>
  /// A name nobody knows gives the plain pattern in its own size, and a problem that says which material and name it is.
  /// </summary>
  /// <param name="name">The name.</param>
  [Theory]
  [InlineData("marble")]
  [InlineData("Wallpaper")]
  [InlineData("")]
  public void Of_UnknownName_IsPlainAndReported(string name)
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams(Material, (SurfacePatterns.PatternParameter, name), (SurfacePatterns.SizeParameter, "3"));

    // Act
    string? problem = SurfacePatterns.ProblemOf(Material, catalog);

    // Assert
    Assert.Same(SurfacePatterns.Plain, SurfacePatterns.Of(Material, catalog));
    Assert.Contains($"{Material}: unknown pattern '{name}'", problem);
  }

  /// <summary>
  /// A material can give its pattern another size, also without naming one. Lines grow with the image, so it still holds the
  /// same number of them.
  /// </summary>
  [Fact]
  public void Of_PatternSize_ResizesThePattern()
  {
    // Arrange
    SurfacePattern wood = Named(Wood);
    ThmCatalog named = TestCatalogs.WithParams("home.oak", (SurfacePatterns.PatternParameter, "wood"), (SurfacePatterns.SizeParameter, "2.5"));
    ThmCatalog unnamed = TestCatalogs.WithParams(Material, (SurfacePatterns.SizeParameter, "0.5"));

    // Act
    SurfacePattern large = SurfacePatterns.Of("home.oak", named);

    // Assert
    Assert.Equal((wood.File, 2.5f, wood.Brightness), (large.File, large.SizeMetres, large.Brightness));
    Assert.Equal(wood.SizeMetres / wood.LineSpacing, large.SizeMetres / large.LineSpacing, 1e-3f);
    Assert.Equal(SurfacePatterns.Plain with { SizeMetres = 0.5f }, SurfacePatterns.Of(Material, unnamed));
    Assert.Null(SurfacePatterns.ProblemOf("home.oak", named));
  }

  /// <summary>
  /// A size that is no number or out of range leaves the pattern in its own size and is reported.
  /// </summary>
  /// <param name="size">The size.</param>
  [Theory]
  [InlineData("")]
  [InlineData("large")]
  [InlineData("0")]
  [InlineData("-1")]
  [InlineData("0.01")]
  [InlineData("16.5")]
  [InlineData("1,5")]
  [InlineData("NaN")]
  [InlineData("Infinity")]
  public void Of_WrongPatternSize_KeepsTheOwnSizeAndIsReported(string size)
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams("home.oak", (SurfacePatterns.PatternParameter, "wood"), (SurfacePatterns.SizeParameter, size));

    // Act + Assert
    Assert.Same(Named(Wood), SurfacePatterns.Of("home.oak", catalog));
    Assert.Contains($"home.oak: pattern size '{size}'", SurfacePatterns.ProblemOf("home.oak", catalog));
  }

  /// <summary>
  /// Parts keep their patterns, whatever the material names, but follow its color.
  /// </summary>
  [Fact]
  public void Of_PartOfMaterialNamingAPattern_KeepsItsOwn()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams("home.oak", (SurfacePatterns.PatternParameter, "marble"), ("color", "#646464"));

    // Act + Assert
    foreach ((string part, string known) in new[] { (SurfacePatterns.EdgeOf("home.oak"), Edge), (SurfacePatterns.RungOf("home.oak"), Rung) })
    {
      Assert.Same(SurfacePatterns.Of(known, null), SurfacePatterns.Of(part, catalog));
      Assert.Null(SurfacePatterns.ProblemOf(part, catalog));
    }
    Assert.Equal(new Color(69, 69, 69), SurfacePatterns.TintOf(SurfacePatterns.EdgeOf("home.oak"), catalog));
  }

  /// <summary>
  /// All patterns are there, those with a name and those of parts, in sizes that a material could give them.
  /// </summary>
  [Fact]
  public void All_HaveASize()
  {
    // Assert
    Assert.Equal(SurfacePatterns.Names.Count + PartPatterns.Length, SurfacePatterns.All.Count);
    Assert.All(SurfacePatterns.All, pattern => Assert.InRange(pattern.SizeMetres, SurfacePatterns.MinSizeMetres, SurfacePatterns.MaxSizeMetres));
  }

  /// <summary>
  /// The patterns made for Home are as fine as its catalog wants its textures.
  /// </summary>
  [Fact]
  public void Home_IsAsFineAsTheCatalogWants()
  {
    // Arrange
    ThmCatalog catalog = CatalogFiles.Load(ThemeCatalogs.Find(ThemeCatalogs.HomeId)!).Catalog!;
    SurfacePattern[] patterns = [.. SurfacePatterns.All.Where(pattern => pattern.File.StartsWith(Home, StringComparison.Ordinal))];

    // Act + Assert
    Assert.NotEmpty(patterns);
    Assert.All(patterns, pattern => Assert.True(Read(pattern, EnPatternMap.Color).Width / pattern.SizeMetres >= catalog.Assets.Meta!.TextureRes, $"{pattern.File} is too coarse."));
  }

  /// <summary>
  /// Tiles have the size that the catalog describes: an image holds a whole number of them, and there is a joint, lower than the
  /// tiles, along each of their edges. So whole tiles also meet where the image repeats.
  /// </summary>
  [Fact]
  public void Tiles_HaveTheirSize()
  {
    foreach ((string name, (float width, float height)) in TileSizes)
    {
      // Arrange
      SurfacePattern pattern = Named(name);
      LevelImage image = Read(pattern, EnPatternMap.Color);
      float columns = pattern.SizeMetres / width, rows = pattern.SizeMetres / height;

      // Act: How much pixels differ from the middle of their tile, on lines of joints and a quarter of a tile beside them.
      double Difference(bool isUpright, float shift)
      {
        double sum = 0.0;
        int count = (int)MathF.Round(isUpright ? columns : rows), other = (int)MathF.Round(isUpright ? rows : columns);
        for (int line = 0; line < count; line++)
          for (int tile = 0; tile < other; tile++)
          {
            float across = (line + shift) / count, along = (tile + 0.5f) / other, middle = (line + 0.5f) / count;
            Color at = isUpright ? At(across, along) : At(along, across), reference = isUpright ? At(middle, along) : At(along, middle);
            sum += Math.Abs(at.R - reference.R) + Math.Abs(at.G - reference.G) + Math.Abs(at.B - reference.B);
          }
        return sum / (count * other);
      }
      Color At(float x, float y) => image.Pixels[(int)(y * image.Height) * image.Width + (int)(x * image.Width)];

      // Assert
      Assert.Equal(MathF.Round(columns), columns, 1e-3f);
      Assert.Equal(MathF.Round(rows), rows, 1e-3f);
      foreach (bool isUpright in new[] { true, false })
      {
        double joint = Difference(isUpright, 0.0f), beside = Difference(isUpright, 0.25f);
        Assert.True(joint > 1.5 * beside && joint > 10.0, $"{name}: no joints {(isUpright ? "upright" : "lying")}: {joint:0.0} there, {beside:0.0} beside them.");
      }
    }
  }

  /// <summary>
  /// On average, a pattern with colors of its own has the color that the catalog gives the material, since views without patterns
  /// show only that.
  /// </summary>
  [Fact]
  public void OwnColors_FitTheCatalog()
  {
    // Arrange
    ThmCatalog catalog = CatalogFiles.Load(ThemeCatalogs.Find(ThemeCatalogs.HomeId)!).Catalog!;
    const double maxDifference = 10.0; // of 255

    // Assert: The flag is where it belongs.
    Assert.Equal(OwnColors.Keys.Order(), SurfacePatterns.Names.Where(name => Named(name).HasOwnColors).Order());
    foreach ((string name, string key) in OwnColors)
    {
      // Act
      Color[] pixels = Read(Named(name), EnPatternMap.Color).Pixels;
      Color color = MaterialColors.Of(catalog, key);

      // Assert: The material has the pattern, and all three channels fit.
      Assert.Equal(Named(name), SurfacePatterns.Of(key, catalog));
      Assert.InRange(pixels.Average(pixel => (double)pixel.R), color.R - maxDifference, color.R + maxDifference);
      Assert.InRange(pixels.Average(pixel => (double)pixel.G), color.G - maxDifference, color.G + maxDifference);
      Assert.InRange(pixels.Average(pixel => (double)pixel.B), color.B - maxDifference, color.B + maxDifference);
    }
  }

  /// <summary>
  /// The images made for Home repeat without a seam: across the border, neighbors differ no more than on the worst line inside.
  /// </summary>
  /// <param name="map">Which image.</param>
  [Theory]
  [InlineData(EnPatternMap.Color)]
  [InlineData(EnPatternMap.Normal)]
  [InlineData(EnPatternMap.Roughness)]
  public void Home_IsSeamless(EnPatternMap map)
  {
    foreach (SurfacePattern pattern in SurfacePatterns.All.Where(pattern => pattern.File.StartsWith(Home, StringComparison.Ordinal)))
    {
      // Arrange
      LevelImage image = Read(pattern, map);
      int size = image.Width;

      // Act: Average difference between each column or row and the next one; the last one's next is the first.
      double[] Differences(bool isColumn)
      {
        var sums = new double[size];
        for (int y = 0; y < size; y++)
          for (int x = 0; x < size; x++)
          {
            Color a = image.Pixels[y * size + x], b = image.Pixels[isColumn ? y * size + (x + 1) % size : (y + 1) % size * size + x];
            sums[isColumn ? x : y] += (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B)) / (double)size;
          }
        return sums;
      }

      // Assert: A little more is allowed than inside, as rounding differs.
      foreach (bool isColumn in new[] { true, false })
      {
        double[] differences = Differences(isColumn);
        double inside = differences[..^1].Max();
        Assert.True(differences[^1] <= 1.1 * inside + 0.5, $"{pattern.File}, {map}: a seam of {differences[^1]:0.0}, at most {inside:0.0} inside.");
      }
    }
  }

  /// <summary>
  /// Every pattern's image has an asset and is square, and gray and light unless it has colors or a brightness of its own.
  /// (Its sides are powers of two, or it couldn't be read.)
  /// </summary>
  [Fact]
  public void All_ImagesAreUsable()
  {
    foreach (SurfacePattern pattern in SurfacePatterns.All)
    {
      // Act
      LevelImage image = Read(pattern, EnPatternMap.Color);

      // Assert: Square, opaque, not one even color; gray and light enough where it is tinted.
      Assert.Equal(image.Width, image.Height);
      Assert.True(image.Pixels.All(pixel => pixel.A == byte.MaxValue), $"{pattern.File} isn't opaque.");
      Assert.True(image.Pixels.Distinct().Count() > 2, $"{pattern.File} has no pattern.");
      Assert.True(image.Pixels.All(pixel => pixel.R == pixel.G && pixel.G == pixel.B) != pattern.HasOwnColors, $"{pattern.File}: gray images are tinted, colored ones aren't.");
      if (pattern.HasOwnColors) continue;
      float brightness = image.Pixels.Average(pixel => MathUtil.SRgbToLinear(pixel.R / (float)byte.MaxValue));
      // The brightness of the strip and the ladder belongs to their images; the ladder's color is checked above.
      bool hasOwnBrightness = new[] { SurfacePatterns.Of(Edge, null), SurfacePatterns.Of(Rung, null), Named(Steel) }.Contains(pattern);
      Assert.True(hasOwnBrightness || brightness >= MinBrightness, $"{pattern.File} is too dark: {brightness:0.00}.");
    }
  }

  /// <summary>
  /// Every pattern has all its other images too, as large as the color image. (Metalness is optional.)
  /// </summary>
  [Theory]
  [InlineData(EnPatternMap.Normal)]
  [InlineData(EnPatternMap.Roughness)]
  [InlineData(EnPatternMap.Occlusion)]
  [InlineData(EnPatternMap.Specular)]
  public void All_ExtraImagesFitTheColorImage(EnPatternMap map)
  {
    foreach (SurfacePattern pattern in SurfacePatterns.All)
    {
      // Act
      LevelImage color = Read(pattern, EnPatternMap.Color), image = Read(pattern, map);

      // Assert: As large as the color image, and gray except for normals.
      Assert.Equal((color.Width, color.Height), (image.Width, image.Height));
      if (map != EnPatternMap.Normal)
        Assert.True(image.Pixels.All(pixel => pixel.R == pixel.G && pixel.G == pixel.B), $"{pattern.File}, {map}: not all pixels are grey.");
    }
  }

  /// <summary>
  /// Normals have length 1, point out of the surface and are flat on average, so a pattern doesn't look tilted.
  /// </summary>
  [Fact]
  public void All_NormalsAreValid()
  {
    foreach (SurfacePattern pattern in SurfacePatterns.All)
    {
      // Act
      Vector3[] normals = Read(pattern, EnPatternMap.Normal).Pixels
        .Select(pixel => new Vector3(pixel.R, pixel.G, pixel.B) / 127.5f - Vector3.One).ToArray();
      Vector3 average = normals.Aggregate(Vector3.Zero, (sum, normal) => sum + normal) / normals.Length;

      // Assert: Length 1, out of the surface, and flat on average.
      Assert.True(normals.All(normal => MathF.Abs(normal.Length() - 1.0f) < 0.02f && normal.Z > 0), $"{pattern.File}: normals that are too long, too short or point inward.");
      Assert.True(MathF.Abs(average.X) < MaxTilt && MathF.Abs(average.Y) < MaxTilt, $"{pattern.File}: average normal {average}.");
    }
  }

  /// <summary>
  /// Green points up: walking up the image, a surface that rises has less green. Relief that rises to the right and then up
  /// must reach the same height as up and then right, which only holds for the right sign of green. Patterns without relief
  /// up the image (<see cref="EvenUpward"/>) have the same green everywhere, and no direction to check.
  /// </summary>
  [Fact]
  public void All_GreenPointsUp()
  {
    foreach (SurfacePattern pattern in SurfacePatterns.All)
    {
      // Arrange
      LevelImage image = Read(pattern, EnPatternMap.Normal);
      Vector2 Slope(int x, int y)
      {
        Color pixel = image.Pixels[y * image.Width + x];
        Vector3 normal = new Vector3(pixel.R, pixel.G, pixel.B) / 127.5f - Vector3.One;
        return new Vector2(-normal.X, -normal.Y) / MathF.Max(normal.Z, 0.1f);
      }

      // Assert: Green is even only where the height doesn't change up the image. There is no direction to check then.
      bool isEven = image.Pixels.All(pixel => pixel.G == image.Pixels[0].G);
      Assert.True(isEven == EvenUpward.Contains(pattern.File), $"{pattern.File}: green is {(isEven ? "the same everywhere" : "uneven")}.");
      if (isEven) continue;

      // Act: How badly both ways disagree, with green up and with green down.
      double errorUp = 0.0, errorDown = 0.0;
      for (int y = 2; y < image.Height - 2; y++)
        for (int x = 2; x < image.Width - 2; x++)
        {
          float rightAlongUp = Slope(x, y - 2).X - Slope(x, y + 2).X, upAlongRight = Slope(x + 2, y).Y - Slope(x - 2, y).Y;
          errorUp += Math.Pow(rightAlongUp - upAlongRight, 2);
          errorDown += Math.Pow(rightAlongUp + upAlongRight, 2);
        }

      // Assert: Green up fits much better than green down.
      Assert.True(errorUp < 0.5 * errorDown, $"{pattern.File}: error {errorUp:0.0} with green up, {errorDown:0.0} with green down.");
    }
  }

  /// <summary>How far the ladder's paint may be off its color, 0 to 255.</summary>
  private const float MaxPaintError = 3.0f;

  /// <summary>Greatest sideways component of a pattern's average normal.</summary>
  private const float MaxTilt = 0.05f;

  /// <summary>Reads an image of a pattern, as large as it is.</summary>
  private static LevelImage Read(SurfacePattern pattern, EnPatternMap map) => LevelImage.Read(PatternMaps.FileOf(pattern.File, map));
}
