using System;
using System.Collections.Generic;
using System.Globalization;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Pattern of a surface: a gray image, tinted with a color, or one with colors of its own.
/// </summary>
/// <param name="File">
/// File of its color image in <c>Resources/Game/</c>, with <c>/</c>. Its texture asset is made from it (<see cref="Shell.TextureAssets"/>). Its
/// other images are named after it (see <see cref="Shell.PatternMaps"/>).
/// </param>
/// <param name="SizeMetres">Edge length of one repeat of the images, meters.</param>
/// <param name="Brightness">
/// Brightness of its tint relative to the color of the material: above 1 when the image is so dark that the surface would be
/// darker than its material, below 1 for a surface that should be.
/// </param>
/// <param name="LineSpacing">
/// For strips with lines along them, the distance of the lines, meters; a whole number of them fits into the image. They lie the
/// same on every strip (see <see cref="Shell.LevelMaterials.GetTextured"/>). 0 for any other surface.
/// </param>
/// <param name="HasOwnColors">
/// Whether the image isn't tinted, because one color can't make it: light joints between blue tiles, black beside white. The color of the
/// material is then only its average, for whatever draws no patterns.
/// </param>
public sealed record SurfacePattern(string File, float SizeMetres, float Brightness = 1.0f, float LineSpacing = 0.0f, bool HasOwnColors = false);

/// <summary>
/// Patterns of surfaces. A surface is named by its key: a material, or a material on a part of a
/// feature that has a pattern of its own (step edges, rungs), either with the color seed of its piece if it has one
/// (<see cref="InColorOf"/>). A material says
/// by name which pattern it has (<see cref="PatternParameter"/>); which image that is, and how it is drawn, is decided here.
/// Engine-free.
/// </summary>
/// <remarks>
/// Images follow the world position. The parts of features and openings have any size and place, so their patterns have
/// neither joints nor a direction, except for strips and boards.
/// </remarks>
public static class SurfacePatterns
{
  /// <summary>Parameter of a catalog's material that holds the name of its pattern, one of <see cref="Names"/>.</summary>
  public const string PatternParameter = "pattern";

  /// <summary>
  /// Parameter of a catalog's material that holds the edge length of one repeat of its pattern, meters; without it the pattern
  /// has its own size.
  /// </summary>
  public const string SizeParameter = "patternSize";

  /// <summary>Smallest size a material can give its pattern, meters.</summary>
  public const float MinSizeMetres = 0.05f;

  /// <summary>Largest size a material can give its pattern, meters: that of a chunk.</summary>
  public const float MaxSizeMetres = 16.0f;

  /// <summary>Folder of the patterns made for the debug theme; some serve Home too.</summary>
  private const string PlaceholderFolder = "AdvPlaceholder/Geometry/";

  /// <summary>Folder of the patterns made for Home, with a folder for each kind of material, by <c>Art/Home/Geometry/build-bathroom-patterns.py</c>.</summary>
  private const string HomeFolder = "Home/Geometry/";

  /// <summary>Between the surface of the whole and the name of its part.</summary>
  private const char PartMark = '|';

  /// <summary>End of the surface key of a step's front edge, after the material. No material key has such a character.</summary>
  private const string EdgeSuffix = "|edge";

  /// <summary>End of the surface key of a ladder's rungs, after the material.</summary>
  private const string RungSuffix = "|rung";

  /// <summary>Between the material and the color seed of a surface key. No material key has such a character either.</summary>
  private const char SeedMark = '@';

  /// <summary>
  /// Brightness of painted steel: that of its bare metal, as images only darken a tint. The paint's gray in the image makes it
  /// the color of the material.
  /// </summary>
  private const float SteelBrightness = 1.6f;

  /// <summary>Strip along the front edge of every step: darker than the stairs, so single steps can be told apart from above.</summary>
  private static readonly SurfacePattern StairsEdge = new(PlaceholderFolder + "StairsEdge.png", 0.25f, 0.69f, 0.25f / 20);

  /// <summary>Rungs of a ladder.</summary>
  private static readonly SurfacePattern LadderRung = new(PlaceholderFolder + "PaintedRung.png", 0.25f, SteelBrightness, 0.25f / 26);

  /// <summary>Faint grid for everything without a pattern of its own: no material and those that name none.</summary>
  public static readonly SurfacePattern Plain = new(PlaceholderFolder + "Plain.png", 1.0f);

  /// <summary>Patterns by the name a catalog's material gives (see <see cref="PatternParameter"/>).</summary>
  private static readonly Dictionary<string, SurfacePattern> ByName = new(StringComparer.Ordinal)
  {
    ["plain"] = Plain,
    ["wallpaper"] = new SurfacePattern(PlaceholderFolder + "Wallpaper.png", 1.0f),
    ["ceiling"] = new SurfacePattern(PlaceholderFolder + "Ceiling.png", 2.0f),
    ["roof"] = new SurfacePattern(PlaceholderFolder + "Roof.png", 1.0f),
    ["facade"] = new SurfacePattern(PlaceholderFolder + "Facade.png", 1.0f),
    ["fundament"] = new SurfacePattern(PlaceholderFolder + "Fundament.png", 2.0f),
    ["concrete"] = new SurfacePattern(PlaceholderFolder + "Concrete.png", 1.0f),
    ["steel.painted"] = new SurfacePattern(PlaceholderFolder + "PaintedSteel.png", 0.5f, SteelBrightness),
    ["metal.smooth"] = new SurfacePattern(PlaceholderFolder + "SmoothMetal.png", 2.0f),
    ["wood.floor"] = new SurfacePattern(PlaceholderFolder + "FloorWood.png", 2.0f),
    // Boards have no lines that must be whole; a small distance only lets the grain run along them.
    ["wood"] = new SurfacePattern(PlaceholderFolder + "DoorWood.png", 1.0f, LineSpacing: 1.0f / 128),
    ["wood.painted"] = new SurfacePattern(PlaceholderFolder + "PaintedWood.png", 0.5f, LineSpacing: 0.5f / 64),
    // Home. The sizes hold whole tiles; the script that makes the images has the same ones.
    ["tile.small"] = new SurfacePattern(HomeFolder + "Tile/TileSmall.png", 1.0f),
    ["tile.large"] = new SurfacePattern(HomeFolder + "Tile/TileLarge.png", 0.6f),
    ["tile.mosaic"] = new SurfacePattern(HomeFolder + "Tile/TileMosaic.png", 1.0f, HasOwnColors: true),
    ["tile.soviet"] = new SurfacePattern(HomeFolder + "Tile/TileSoviet.png", 0.9f, HasOwnColors: true),
    ["tile.floor"] = new SurfacePattern(HomeFolder + "Tile/TileFloor.png", 0.9f),
    ["tile.checker"] = new SurfacePattern(HomeFolder + "Tile/TileChecker.png", 0.8f, HasOwnColors: true),
    ["lino.marbled"] = new SurfacePattern(HomeFolder + "Lino/LinoMarbled.png", 1.0f),
    ["lino.speckled"] = new SurfacePattern(HomeFolder + "Lino/LinoSpeckled.png", 1.0f),
    ["lino.parquet"] = new SurfacePattern(HomeFolder + "Lino/LinoParquet.png", 1.0f, HasOwnColors: true),
    ["plaster.textured"] = new SurfacePattern(HomeFolder + "Plaster/PlasterTextured.png", 1.0f),
    ["paint"] = new SurfacePattern(HomeFolder + "Plaster/Paint.png", 1.0f),
  };

  /// <summary>Names a material can give as its pattern.</summary>
  public static IReadOnlyCollection<string> Names => ByName.Keys;

  /// <summary>All patterns: those with a name and those of parts.</summary>
  public static IReadOnlyCollection<SurfacePattern> All { get; } = [.. ByName.Values, StairsEdge, LadderRung];

  /// <summary>
  /// Gets the surface of a piece whose colors may come from color sets. Pieces with different seeds have different surfaces, so they
  /// are never drawn together in one color.
  /// </summary>
  /// <param name="materialKey">Material; empty for none.</param>
  /// <param name="colorSeed"><see cref="LevelGen.Data.Result.Map.LilPiece.ColorSeed"/> of the piece; 0 for none.</param>
  /// <returns>Its surface key: the material itself without a seed.</returns>
  public static string InColorOf(string materialKey, int colorSeed) =>
    colorSeed == 0 || materialKey.Length == 0 ? materialKey : string.Create(CultureInfo.InvariantCulture, $"{materialKey}{SeedMark}{colorSeed}");

  /// <summary>
  /// Gets the surface of the strip along the front edge of every step.
  /// </summary>
  /// <param name="materialKey">Material of the stairs, or its <see cref="InColorOf"/>; empty for none.</param>
  /// <returns>Its surface key.</returns>
  public static string EdgeOf(string materialKey) => materialKey + EdgeSuffix;

  /// <summary>
  /// Gets the surface of a ladder's rungs.
  /// </summary>
  /// <param name="materialKey">Material of the ladder, or its <see cref="InColorOf"/>; empty for none.</param>
  /// <returns>Its surface key.</returns>
  public static string RungOf(string materialKey) => materialKey + RungSuffix;

  /// <summary>
  /// Gets the material of a surface.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <returns>Material key: for a part, that of the whole; empty for none.</returns>
  public static string MaterialOf(string surfaceKey) => Resolve(surfaceKey, null).Material;

  /// <summary>
  /// Gets the pattern of a surface. That of a part, like a step's edge, is always the same. That of a material is the one the
  /// material names, otherwise <see cref="Plain"/>.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <returns>Its pattern, in the size the material gives, if any.</returns>
  public static SurfacePattern Of(string surfaceKey, ThmCatalog? catalog) => Resolve(surfaceKey, catalog).Pattern;

  /// <summary>
  /// Gets the color a surface's pattern is tinted with.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <returns>
  /// The color of the material (<see cref="MaterialColors"/>) in the brightness of the pattern; white for a pattern with colors of its own.
  /// </returns>
  public static Color TintOf(string surfaceKey, ThmCatalog? catalog)
  {
    (SurfacePattern pattern, string material, int colorSeed, _) = Resolve(surfaceKey, catalog);
    return pattern.HasOwnColors ? Color.White : MaterialColors.Scaled(MaterialColors.Of(catalog, material, colorSeed), pattern.Brightness);
  }

  /// <summary>
  /// Tells what is wrong with the pattern that a surface's material asks for.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <returns>The problem, for the log; null when there is none.</returns>
  public static string? ProblemOf(string surfaceKey, ThmCatalog? catalog) => Resolve(surfaceKey, catalog).Problem;

  /// <summary>Pattern, material and color seed of a surface, and what is wrong with the material's parameters, if anything.</summary>
  private static (SurfacePattern Pattern, string Material, int ColorSeed, string? Problem) Resolve(string surfaceKey, ThmCatalog? catalog)
  {
    SurfacePattern? ofPart = surfaceKey.EndsWith(EdgeSuffix, StringComparison.Ordinal) ? StairsEdge : surfaceKey.EndsWith(RungSuffix, StringComparison.Ordinal) ? LadderRung : null;
    string whole = ofPart == null ? surfaceKey : surfaceKey[..surfaceKey.LastIndexOf(PartMark)];
    (string key, int colorSeed) = SplitSeed(whole);
    if (ofPart != null) return (ofPart, key, colorSeed, null);

    (SurfacePattern pattern, string? problem) = PatternOf(key, catalog);
    return (pattern, key, colorSeed, problem);
  }

  /// <summary>Takes the color seed off a surface key; 0 when it has none.</summary>
  private static (string Material, int ColorSeed) SplitSeed(string surfaceKey)
  {
    int mark = surfaceKey.LastIndexOf(SeedMark);
    return mark >= 0 && int.TryParse(surfaceKey.AsSpan(mark + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int seed)
      ? (surfaceKey[..mark], seed)
      : (surfaceKey, 0);
  }

  /// <summary>Pattern of a material, and what is wrong with its parameters, if anything.</summary>
  private static (SurfacePattern Pattern, string? Problem) PatternOf(string key, ThmCatalog? catalog)
  {
    SurfacePattern pattern = Plain;
    if (catalog == null || !catalog.Assets.Materials.TryGetValue(key, out ThmMaterial? material)) return (pattern, null);

    // The catalog may come from a file, and the library doesn't check these texts.
    if (material.Params.TryGetValue(PatternParameter, out string? name))
    {
      if (!ByName.TryGetValue(name, out SurfacePattern? named))
        return (Plain, $"material {key}: unknown pattern '{name}', drawn plain (known: {string.Join(", ", Names)})");
      pattern = named;
    }
    if (!material.Params.TryGetValue(SizeParameter, out string? text)) return (pattern, null);
    if (!TryParseSize(text, out float size))
    {
      string range = string.Create(CultureInfo.InvariantCulture, $"{MinSizeMetres} to {MaxSizeMetres}");
      return (pattern, $"material {key}: pattern size '{text}' is not a number from {range} (meters), the pattern's own size is used");
    }
    // Lines are part of the image, so their distance grows with it.
    return (pattern with { SizeMetres = size, LineSpacing = pattern.LineSpacing * (size / pattern.SizeMetres) }, null);
  }

  /// <summary>Reads the size of a pattern, meters, with a point as decimal separator.</summary>
  private static bool TryParseSize(string text, out float size) =>
    float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out size) && size is >= MinSizeMetres and <= MaxSizeMetres;
}
