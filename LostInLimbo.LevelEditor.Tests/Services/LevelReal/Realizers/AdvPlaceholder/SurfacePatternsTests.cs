using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;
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
  private const string Edge = Material + "|edge", Rung = Material + "|rung", Panel = Material + "|panel";

  /// <summary>Names of the patterns that change the brightness of a color, and of boards.</summary>
  private const string Steel = "steel.painted", Wood = "wood", PaintedWood = "wood.painted";

  /// <summary>Patterns of parts, which no material can name.</summary>
  private static readonly SurfacePattern[] PartPatterns = [.. new[] { Edge, Rung, Panel }.Select(key => SurfacePatterns.Of(key, null))];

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
  private static readonly string[] EvenUpward = [SurfacePatterns.Plain.File, "Wallpaper.png"];

  /// <summary>Edge length of a chunk's floor, meters.</summary>
  private const float ChunkSize = 16.0f;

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
      ["plain"] = "Plain.png", ["wallpaper"] = "Wallpaper.png", ["ceiling"] = "Ceiling.png", ["roof"] = "Roof.png", ["facade"] = "Facade.png",
      ["fundament"] = "Fundament.png", ["concrete"] = "Concrete.png", [Steel] = "PaintedSteel.png", ["wood.floor"] = "FloorWood.png",
      [Wood] = "DoorWood.png", [PaintedWood] = "PaintedWood.png",
    };

    // Act + Assert: All names, and nothing is wrong with any.
    Assert.Equal(files.Keys.Order(), SurfacePatterns.Names.Order());
    Assert.All(files, entry => Assert.Equal(entry.Value, Named(entry.Key).File));
    Assert.All(files.Keys, name => Assert.Null(SurfacePatterns.ProblemOf(Material, Naming(name))));
    Assert.Same(SurfacePatterns.Plain, Named("plain"));
  }

  /// <summary>
  /// The parts of stairs, ladders and doors have patterns of their own.
  /// </summary>
  [Fact]
  public void Of_Parts_HaveTheirOwnPatterns() =>
    Assert.Equal(["StairsEdge.png", "PaintedRung.png", "DoorPanel.png"], PartPatterns.Select(pattern => pattern.File));

  /// <summary>
  /// The materials of the editor's own catalog ask for nothing that doesn't exist.
  /// </summary>
  [Fact]
  public void ProblemOf_OwnCatalog_None()
  {
    // Arrange
    ThmCatalog? catalog = CatalogFiles.Load(CatalogFiles.ResolveFolder()).Catalog;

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
    MipmapLevel image = Read(pattern, EnPatternMap.Color);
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
  /// dark, is made brighter.
  /// </summary>
  [Fact]
  public void TintOf_IsTheSurfacesColor()
  {
    // Act + Assert
    Assert.All(SurfacePatterns.Names.Where(name => name != Steel), name => Assert.Equal(new Color(10, 20, 30), SurfacePatterns.TintOf(Material, Naming(name, "#0A141E"))));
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
  /// The faces of a leaf are panelled in any material, once on each rectangle, and a little lighter than the material itself, so
  /// that the leaf stands out from its frame.
  /// </summary>
  [Fact]
  public void PanelOf_FollowsTheMaterial()
  {
    // Arrange
    ThmCatalog door = Naming(Wood, "#5A3C23");

    // Act + Assert: One pattern for any material, also for none, fitted to its rectangles.
    Assert.Equal(Panel, SurfacePatterns.PanelOf(Material));
    Assert.All([Material, TestCatalogs.Concrete, ""], key => Assert.Equal(("DoorPanel.png", 0.0f), (SurfacePatterns.Of(SurfacePatterns.PanelOf(key), null).File, SurfacePatterns.Of(SurfacePatterns.PanelOf(key), null).SizeMetres)));

    // Assert: A quarter lighter than the frame, and than (100, 110, 120).
    Assert.Equal(new Color(90, 60, 35), SurfacePatterns.TintOf(Material, door));
    Assert.Equal(new Color(112, 75, 44), SurfacePatterns.TintOf(Panel, door));
    Assert.Equal(new Color(125, 138, 150), SurfacePatterns.TintOf(SurfacePatterns.PanelOf(TestCatalogs.Concrete), TestCatalogs.Surfaces()));
  }

  /// <summary>
  /// Parts of a leaf lie above and beside one another, so the panel's image goes on where it ends: rows and columns at opposite
  /// ends are as alike as neighbors.
  /// </summary>
  [Fact]
  public void Panel_ContinuesAcrossItsEdges()
  {
    // Arrange
    MipmapLevel image = Read(SurfacePatterns.Of(Panel, null), EnPatternMap.Color);
    int last = image.Width - 1;
    int Grey(int x, int y) => image.Pixels[y * image.Width + x].R;

    // Act: Average difference between two rows or columns.
    double Rows(int one, int other) => Enumerable.Range(0, image.Width).Average(x => Math.Abs(Grey(x, one) - Grey(x, other)));
    double Columns(int one, int other) => Enumerable.Range(0, image.Width).Average(y => Math.Abs(Grey(one, y) - Grey(other, y)));

    // Assert: Hardly more at the edges than beside them.
    const double allowed = 3.0;
    Assert.True(Rows(0, last) <= Rows(0, 1) + allowed, $"Rows at the edges differ by {Rows(0, last):0.0}, neighbours by {Rows(0, 1):0.0}.");
    Assert.True(Columns(0, last) <= Columns(0, 1) + allowed, $"Columns at the edges differ by {Columns(0, last):0.0}, neighbours by {Columns(0, 1):0.0}.");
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
    MipmapLevel image = Read(pattern, EnPatternMap.Color);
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
  [InlineData("debug.fin.wallpaper")]
  public void Of_NoNamedPattern_IsPlain(string materialKey)
  {
    // Act + Assert: Without a catalog, too.
    Assert.All([null, TestCatalogs.Surfaces(), DebugThemeCatalog.Create()], catalog =>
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
    foreach ((string part, string known) in new[] { (SurfacePatterns.EdgeOf("home.oak"), Edge), (SurfacePatterns.RungOf("home.oak"), Rung), (SurfacePatterns.PanelOf("home.oak"), Panel) })
    {
      Assert.Same(SurfacePatterns.Of(known, null), SurfacePatterns.Of(part, catalog));
      Assert.Null(SurfacePatterns.ProblemOf(part, catalog));
    }
    Assert.Equal(new Color(69, 69, 69), SurfacePatterns.TintOf(SurfacePatterns.EdgeOf("home.oak"), catalog));
  }

  /// <summary>
  /// Every size fits into a chunk a whole number of times. Only the panels of doors have none, as they are fitted.
  /// </summary>
  [Fact]
  public void All_SizesDivideAChunk()
  {
    // Assert: All patterns are there, those with a name and those of parts, and each size divides a chunk.
    Assert.Equal(SurfacePatterns.Names.Count + PartPatterns.Length, SurfacePatterns.All.Count);
    Assert.Equal([SurfacePatterns.Of(Panel, null)], SurfacePatterns.All.Where(pattern => pattern.SizeMetres == 0));
    Assert.All(SurfacePatterns.All.Where(pattern => pattern != SurfacePatterns.Of(Panel, null)), pattern =>
    {
      Assert.True(pattern.SizeMetres > 0, $"{pattern.File}: size {pattern.SizeMetres}.");
      Assert.True(ChunkSize % pattern.SizeMetres == 0, $"{pattern.File}: size {pattern.SizeMetres} doesn't divide {ChunkSize}.");
    });
  }

  /// <summary>
  /// Every pattern's image is copied next to the program, square and gray, and light unless it has a brightness made for it. (Its
  /// sides are powers of two, or it couldn't be read.)
  /// </summary>
  [Fact]
  public void All_ImagesAreUsable()
  {
    foreach (SurfacePattern pattern in SurfacePatterns.All)
    {
      // Act
      bool isRead = PatternImages.TryRead(PatternImages.ResolvePath(pattern.File), EnImageKind.Color, out IReadOnlyList<MipmapLevel>? levels, out string? problem);

      // Assert: Readable, square, opaque gray, not one even color, and light enough.
      Assert.True(isRead, problem);
      MipmapLevel image = levels![0], average = levels[^1];
      Assert.Equal(image.Width, image.Height);
      Assert.All(image.Pixels, pixel => Assert.True(pixel.R == pixel.G && pixel.G == pixel.B && pixel.A == byte.MaxValue, $"{pattern.File}: {pixel} isn't an opaque grey."));
      Assert.True(image.Pixels.Distinct().Count() > 2, $"{pattern.File} has no pattern.");
      float brightness = MathUtil.SRgbToLinear(average.Pixels[0].R / (float)byte.MaxValue);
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
      MipmapLevel color = Read(pattern, EnPatternMap.Color), image = Read(pattern, map);

      // Assert: As large as the color image, and gray except for normals.
      Assert.Equal((color.Width, color.Height), (image.Width, image.Height));
      if (map != EnPatternMap.Normal)
        Assert.All(image.Pixels, pixel => Assert.True(pixel.R == pixel.G && pixel.G == pixel.B, $"{pattern.File}, {map}: {pixel} isn't grey."));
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
      Assert.All(normals, normal => Assert.True(MathF.Abs(normal.Length() - 1.0f) < 0.02f && normal.Z > 0, $"{pattern.File}: normal {normal}."));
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
      MipmapLevel image = Read(pattern, EnPatternMap.Normal);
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

  /// <summary>Reads an image of a pattern, without its smaller versions.</summary>
  private static MipmapLevel Read(SurfacePattern pattern, EnPatternMap map)
  {
    string path = PatternImages.ResolvePath(PatternMaps.FileOf(pattern.File, map));
    Assert.True(PatternImages.TryRead(path, PatternMaps.KindOf(map), out IReadOnlyList<MipmapLevel>? levels, out string? problem), problem);
    return levels![0];
  }
}
