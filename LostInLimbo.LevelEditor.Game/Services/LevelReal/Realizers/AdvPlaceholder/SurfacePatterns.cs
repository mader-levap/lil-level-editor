using System;
using System.Collections.Generic;
using System.Globalization;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Pattern of a surface: a gray image, tinted with a color.
/// </summary>
/// <param name="File">File name of its color image; its other images are named after it (see <see cref="Shell.PatternMaps"/>).</param>
/// <param name="SizeMetres">
/// Edge length of one repeat of the images, meters; 0 for images that aren't repeated but fitted to every rectangle.
/// </param>
/// <param name="Brightness">
/// Brightness of its tint relative to the color of the material: above 1 when the image is so dark that the surface would be
/// darker than its material, below 1 for a surface that should be.
/// </param>
/// <param name="LineSpacing">
/// For strips with lines along them, the distance of the lines, meters; a whole number of them fits into the image. They lie the
/// same on every strip (see <see cref="Shell.LevelMaterials.GetTextured"/>). 0 for any other surface.
/// </param>
public sealed record SurfacePattern(string File, float SizeMetres, float Brightness = 1.0f, float LineSpacing = 0.0f);

/// <summary>
/// Patterns of surfaces. A surface is named by its key: a material, or a material on a part of a
/// feature or door that has a pattern of its own (step edges, rungs, the panels of a door's leaf). Handles of doors have a fixed
/// color instead. A material says by name which pattern it has (<see cref="PatternParameter"/>); which image that is, and how
/// it is drawn, is decided here. Engine-free.
/// </summary>
/// <remarks>
/// Images follow the world position. The parts of features and openings have any size and place, so their patterns have
/// neither joints nor a direction, except for strips and boards. Only the panels of a door's leaf are fitted to it.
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

  /// <summary>Material of interior walls.</summary>
  public const string WallpaperKey = "debug.fin.wallpaper";

  /// <summary>Material of ceilings.</summary>
  public const string CeilingKey = "debug.fin.ceiling";

  /// <summary>Material of wooden floors.</summary>
  public const string WoodFloorKey = "debug.fin.floor.wood";

  /// <summary>Material of roofs.</summary>
  public const string RoofKey = "debug.fin.roof";

  /// <summary>Material of exterior walls.</summary>
  public const string FacadeKey = "debug.fin.facade";

  /// <summary>Material of the fundament: a floor's underside with outside below it.</summary>
  public const string FundamentKey = "debug.fin.fundament";

  /// <summary>Material of stairs.</summary>
  public const string StairsKey = "debug.mat.stairs";

  /// <summary>Material of ladders.</summary>
  public const string LadderKey = "debug.mat.ladder";

  /// <summary>Material of doors.</summary>
  public const string DoorKey = "debug.mat.door";

  /// <summary>Material of door thresholds.</summary>
  public const string ThresholdKey = "debug.mat.threshold";

  /// <summary>Material of window frames.</summary>
  public const string WindowKey = "debug.mat.window";

  /// <summary>End of the surface key of a step's front edge, after the material. No material key has such a character.</summary>
  private const string EdgeSuffix = "|edge";

  /// <summary>End of the surface key of a ladder's rungs, after the material.</summary>
  private const string RungSuffix = "|rung";

  /// <summary>End of the surface key of the faces of a door's leaf, after the material.</summary>
  private const string PanelSuffix = "|panel";

  /// <summary>Surface key of the handles of doors, whatever the door is made of. It has no pattern (see <see cref="HandleColor"/>).</summary>
  public const string HandleKey = "|handle";

  /// <summary>Color of the handles of doors: brass.</summary>
  public static readonly Color HandleColor = new(200, 160, 60);

  /// <summary>
  /// Brightness of painted steel: that of its bare metal, as images only darken a tint. The paint's gray in the image makes it
  /// the color of the material.
  /// </summary>
  private const float SteelBrightness = 1.6f;

  /// <summary>Strip along the front edge of every step: darker than the stairs, so single steps can be told apart from above.</summary>
  private static readonly SurfacePattern StairsEdge = new("StairsEdge.png", 0.25f, 0.69f, 0.25f / 20);

  /// <summary>Rungs of a ladder.</summary>
  private static readonly SurfacePattern LadderRung = new("PaintedRung.png", 0.25f, SteelBrightness, 0.25f / 26);

  /// <summary>Faces of a door's leaf: panelled wood, a little lighter than the frame, so the leaf stands out from it.</summary>
  private static readonly SurfacePattern DoorPanel = new("DoorPanel.png", 0.0f, 1.25f);

  /// <summary>Faint grid for everything without a pattern of its own: no material and those that name none.</summary>
  public static readonly SurfacePattern Plain = new("Plain.png", 1.0f);

  /// <summary>Patterns by the name a catalog's material gives (see <see cref="PatternParameter"/>).</summary>
  private static readonly Dictionary<string, SurfacePattern> ByName = new(StringComparer.Ordinal)
  {
    ["plain"] = Plain,
    ["wallpaper"] = new SurfacePattern("Wallpaper.png", 1.0f),
    ["ceiling"] = new SurfacePattern("Ceiling.png", 2.0f),
    ["roof"] = new SurfacePattern("Roof.png", 1.0f),
    ["facade"] = new SurfacePattern("Facade.png", 1.0f),
    ["fundament"] = new SurfacePattern("Fundament.png", 2.0f),
    ["concrete"] = new SurfacePattern("Concrete.png", 1.0f),
    ["steel.painted"] = new SurfacePattern("PaintedSteel.png", 0.5f, SteelBrightness),
    ["wood.floor"] = new SurfacePattern("FloorWood.png", 2.0f),
    // Boards have no lines that must be whole; a small distance only lets the grain run along them.
    ["wood"] = new SurfacePattern("DoorWood.png", 1.0f, LineSpacing: 1.0f / 128),
    ["wood.painted"] = new SurfacePattern("PaintedWood.png", 0.5f, LineSpacing: 0.5f / 64),
  };

  /// <summary>
  /// Names of the patterns of materials that don't name one: the debug catalog's, also in maps saved before materials could.
  /// Upper and lower case make no difference in keys, as in the library.
  /// </summary>
  private static readonly Dictionary<string, string> NameByKey = new(StringComparer.OrdinalIgnoreCase)
  {
    [WallpaperKey] = "wallpaper",
    [CeilingKey] = "ceiling",
    [WoodFloorKey] = "wood.floor",
    [RoofKey] = "roof",
    [FacadeKey] = "facade",
    [FundamentKey] = "fundament",
    [StairsKey] = "concrete",
    [LadderKey] = "steel.painted",
    [DoorKey] = "wood",
    [ThresholdKey] = "wood",
    [WindowKey] = "wood.painted",
  };

  /// <summary>Names a material can give as its pattern.</summary>
  public static IReadOnlyCollection<string> Names => ByName.Keys;

  /// <summary>All patterns: those with a name and those of parts.</summary>
  public static IReadOnlyCollection<SurfacePattern> All { get; } = [.. ByName.Values, StairsEdge, LadderRung, DoorPanel];

  /// <summary>
  /// Gets the surface of the strip along the front edge of every step.
  /// </summary>
  /// <param name="materialKey">Material of the stairs; empty for none.</param>
  /// <returns>Its surface key.</returns>
  public static string EdgeOf(string materialKey) => materialKey + EdgeSuffix;

  /// <summary>
  /// Gets the surface of a ladder's rungs.
  /// </summary>
  /// <param name="materialKey">Material of the ladder; empty for none.</param>
  /// <returns>Its surface key.</returns>
  public static string RungOf(string materialKey) => materialKey + RungSuffix;

  /// <summary>
  /// Gets the surface of the faces of a door's leaf.
  /// </summary>
  /// <param name="materialKey">Material of the leaf; empty for none.</param>
  /// <returns>Its surface key.</returns>
  public static string PanelOf(string materialKey) => materialKey + PanelSuffix;

  /// <summary>
  /// Gets the pattern of a surface. That of a part, like a step's edge, is always the same. That of a material is the one the
  /// material names, otherwise the one known for its key, otherwise <see cref="Plain"/>.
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
  /// <returns>The color of the material (<see cref="MaterialColors"/>) in the brightness of the pattern.</returns>
  public static Color TintOf(string surfaceKey, ThmCatalog? catalog)
  {
    (SurfacePattern pattern, string material, _) = Resolve(surfaceKey, catalog);
    return MaterialColors.Scaled(MaterialColors.Of(catalog, material), pattern.Brightness);
  }

  /// <summary>
  /// Tells what is wrong with the pattern that a surface's material asks for.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <returns>The problem, for the log; null when there is none.</returns>
  public static string? ProblemOf(string surfaceKey, ThmCatalog? catalog) => Resolve(surfaceKey, catalog).Problem;

  /// <summary>Pattern and material of a surface, and what is wrong with the material's parameters, if anything.</summary>
  private static (SurfacePattern Pattern, string Material, string? Problem) Resolve(string surfaceKey, ThmCatalog? catalog)
  {
    if (surfaceKey.EndsWith(EdgeSuffix, StringComparison.Ordinal)) return (StairsEdge, surfaceKey[..^EdgeSuffix.Length], null);
    if (surfaceKey.EndsWith(RungSuffix, StringComparison.Ordinal)) return (LadderRung, surfaceKey[..^RungSuffix.Length], null);
    if (surfaceKey.EndsWith(PanelSuffix, StringComparison.Ordinal)) return (DoorPanel, surfaceKey[..^PanelSuffix.Length], null);

    SurfacePattern pattern = NameByKey.TryGetValue(surfaceKey, out string? knownName) ? ByName[knownName] : Plain;
    if (catalog == null || !catalog.Assets.Materials.TryGetValue(surfaceKey, out ThmMaterial? material)) return (pattern, surfaceKey, null);

    // The catalog may come from a file, and the library doesn't check these texts.
    if (material.Params.TryGetValue(PatternParameter, out string? name))
    {
      if (!ByName.TryGetValue(name, out SurfacePattern? named))
        return (Plain, surfaceKey, $"material {surfaceKey}: unknown pattern '{name}', drawn plain (known: {string.Join(", ", Names)})");
      pattern = named;
    }
    if (!material.Params.TryGetValue(SizeParameter, out string? text)) return (pattern, surfaceKey, null);
    if (!TryParseSize(text, out float size))
    {
      string range = string.Create(CultureInfo.InvariantCulture, $"{MinSizeMetres} to {MaxSizeMetres}");
      return (pattern, surfaceKey, $"material {surfaceKey}: pattern size '{text}' is not a number from {range} (meters), the pattern's own size is used");
    }
    // Lines are part of the image, so their distance grows with it.
    return (pattern with { SizeMetres = size, LineSpacing = pattern.LineSpacing * (size / pattern.SizeMetres) }, surfaceKey, null);
  }

  /// <summary>Reads the size of a pattern, meters, with a point as decimal separator.</summary>
  private static bool TryParseSize(string text, out float size) =>
    float.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out size) && size is >= MinSizeMetres and <= MaxSizeMetres;
}
