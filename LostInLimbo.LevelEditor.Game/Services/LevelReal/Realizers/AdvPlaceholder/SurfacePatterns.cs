using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Theme;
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
/// Patterns of the surfaces of the placeholder room. A surface is named by its key: a material, or a material on a part of a
/// feature or door that has a pattern of its own (step edges, rungs, the panels of a door's leaf). Handles of doors have a fixed
/// color instead. Engine-free.
/// </summary>
/// <remarks>
/// Images follow the world position. The parts of features and openings have any size and place, so their patterns have
/// neither joints nor a direction, except for strips and boards. Only the panels of a door's leaf are fitted to it.
/// </remarks>
public static class SurfacePatterns
{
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

  /// <summary>Faint grid for everything without a pattern of its own: no material, custom ones and those of other catalogs.</summary>
  public static readonly SurfacePattern Plain = new("Plain.png", 1.0f);

  /// <summary>Patterns by surface key.</summary>
  private static readonly Dictionary<string, SurfacePattern> ByKey = new()
  {
    [WallpaperKey] = new SurfacePattern("Wallpaper.png", 1.0f),
    [CeilingKey] = new SurfacePattern("Ceiling.png", 2.0f),
    [WoodFloorKey] = new SurfacePattern("FloorWood.png", 2.0f),
    [RoofKey] = new SurfacePattern("Roof.png", 1.0f),
    [FacadeKey] = new SurfacePattern("Facade.png", 1.0f),
    [FundamentKey] = new SurfacePattern("Fundament.png", 2.0f),
    [StairsKey] = new SurfacePattern("Concrete.png", 1.0f),
    [LadderKey] = new SurfacePattern("PaintedSteel.png", 0.5f, SteelBrightness),
    // Wood has no lines that must be whole; a small distance only lets the grain run along the boards.
    [DoorKey] = new SurfacePattern("DoorWood.png", 1.0f, LineSpacing: 1.0f / 128),
    [ThresholdKey] = new SurfacePattern("DoorWood.png", 1.0f, LineSpacing: 1.0f / 128),
    [WindowKey] = new SurfacePattern("PaintedWood.png", 0.5f, LineSpacing: 0.5f / 64),
  };

  /// <summary>All patterns.</summary>
  public static IReadOnlyCollection<SurfacePattern> All { get; } = [.. ByKey.Values, StairsEdge, LadderRung, DoorPanel, Plain];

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
  /// Gets the pattern of a surface.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <returns>Its pattern, or <see cref="Plain"/>.</returns>
  public static SurfacePattern Of(string surfaceKey) => Resolve(surfaceKey).Pattern;

  /// <summary>
  /// Gets the color a surface's pattern is tinted with.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <returns>The color of the material (<see cref="MaterialColors"/>) in the brightness of the pattern.</returns>
  public static Color TintOf(string surfaceKey, ThmCatalog? catalog)
  {
    (SurfacePattern pattern, string material) = Resolve(surfaceKey);
    return MaterialColors.Scaled(MaterialColors.Of(catalog, material), pattern.Brightness);
  }

  /// <summary>Pattern and material of a surface.</summary>
  private static (SurfacePattern Pattern, string Material) Resolve(string surfaceKey)
  {
    if (surfaceKey.EndsWith(EdgeSuffix, StringComparison.Ordinal)) return (StairsEdge, surfaceKey[..^EdgeSuffix.Length]);
    if (surfaceKey.EndsWith(RungSuffix, StringComparison.Ordinal)) return (LadderRung, surfaceKey[..^RungSuffix.Length]);
    if (surfaceKey.EndsWith(PanelSuffix, StringComparison.Ordinal)) return (DoorPanel, surfaceKey[..^PanelSuffix.Length]);
    return (ByKey.GetValueOrDefault(surfaceKey, Plain), surfaceKey);
  }
}
