using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Theme;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Pattern of a surface: a gray image, tinted with a color.
/// </summary>
/// <param name="File">File name of its color image; its other images are named after it (see <see cref="Shell.PatternMaps"/>).</param>
/// <param name="SizeMetres">Edge length of one repeat of the images, meters.</param>
/// <param name="Tint">Its color (sRGB); null when it is that of the material.</param>
/// <param name="LineSpacing">
/// For strips with lines along them, the distance of the lines, meters; a whole number of them fits into the image. They lie the
/// same on every strip (see <see cref="Shell.LevelMaterials.GetTextured"/>). 0 for any other surface.
/// </param>
public sealed record SurfacePattern(string File, float SizeMetres, Color? Tint = null, float LineSpacing = 0.0f);

/// <summary>
/// Patterns of the surfaces of the placeholder room. A surface is named by its key: a material of walls, slabs and fillers, or a
/// part of a feature (stairs, ladder) or opening (door, window). Engine-free.
/// </summary>
/// <remarks>
/// Images follow the world position. The parts of features and openings have any size and place, so their patterns have
/// neither joints nor a direction, except for strips and boards.
/// </remarks>
public static class SurfacePatterns
{
  /// <summary>Surface of stairs, but for <see cref="StairsEdgeKey"/>.</summary>
  public const string StairsKey = DebugAssetCatalog.StairsStraightKey;

  /// <summary>Surface of the strip along the front edge of every step.</summary>
  public const string StairsEdgeKey = "debug.feat.stairs.edge";

  /// <summary>Surface of ladders, but for <see cref="LadderRungKey"/>.</summary>
  public const string LadderKey = DebugAssetCatalog.LadderKey;

  /// <summary>Surface of a ladder's rungs.</summary>
  public const string LadderRungKey = "debug.feat.ladder.rung";

  /// <summary>Surface of doors, but for <see cref="ThresholdKey"/>.</summary>
  public const string DoorKey = DebugAssetCatalog.DoorKey;

  /// <summary>Surface of door thresholds.</summary>
  public const string ThresholdKey = "debug.geo.door.threshold";

  /// <summary>Surface of window frames and sills.</summary>
  public const string WindowKey = DebugAssetCatalog.WindowKey;

  /// <summary>Color of <see cref="StairsEdgeKey"/>: darker than the stairs, so single steps can be told apart from above.</summary>
  private static readonly Color StairsEdgeTint = new(104, 104, 108);

  /// <summary>
  /// Tint of <see cref="LadderKey"/> and <see cref="LadderRungKey"/>: that of its bare metal, as images only darken a tint.
  /// The paint's gray in the image makes it <see cref="DebugAssetCatalog.LadderColor"/>.
  /// </summary>
  private static readonly Color LadderTint = new(176, 190, 214);

  /// <summary>Faint grid for everything without a pattern of its own: no material, custom ones and those of other catalogs.</summary>
  public static readonly SurfacePattern Plain = new("Plain.png", 1.0f);

  /// <summary>Patterns by surface key.</summary>
  private static readonly Dictionary<string, SurfacePattern> ByKey = new()
  {
    [DebugAssetCatalog.WallpaperFinishKey] = new SurfacePattern("Wallpaper.png", 1.0f),
    [DebugAssetCatalog.CeilingFinishKey] = new SurfacePattern("Ceiling.png", 2.0f),
    [DebugAssetCatalog.WoodFloorFinishKey] = new SurfacePattern("FloorWood.png", 2.0f),
    [DebugAssetCatalog.RoofFinishKey] = new SurfacePattern("Roof.png", 1.0f),
    [DebugAssetCatalog.FacadeFinishKey] = new SurfacePattern("Facade.png", 1.0f),
    [DebugAssetCatalog.FundamentFinishKey] = new SurfacePattern("Fundament.png", 2.0f),
    [StairsKey] = new SurfacePattern("Concrete.png", 1.0f, DebugAssetCatalog.StairsColor),
    [StairsEdgeKey] = new SurfacePattern("StairsEdge.png", 0.25f, StairsEdgeTint, 0.25f / 20),
    [LadderKey] = new SurfacePattern("PaintedSteel.png", 0.5f, LadderTint),
    [LadderRungKey] = new SurfacePattern("PaintedRung.png", 0.25f, LadderTint, 0.25f / 26),
    // Wood has no lines that must be whole; a small distance only lets the grain run along the boards.
    [DoorKey] = new SurfacePattern("DoorWood.png", 1.0f, DebugAssetCatalog.DoorFrameColor, 1.0f / 128),
    [ThresholdKey] = new SurfacePattern("DoorWood.png", 1.0f, DebugAssetCatalog.ThresholdColor, 1.0f / 128),
    [WindowKey] = new SurfacePattern("PaintedWood.png", 0.5f, DebugAssetCatalog.WindowFrameColor, 0.5f / 64),
  };

  /// <summary>All patterns.</summary>
  public static IReadOnlyCollection<SurfacePattern> All { get; } = [.. ByKey.Values, Plain];

  /// <summary>
  /// Gets the pattern of a surface.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <returns>Its pattern, or <see cref="Plain"/>.</returns>
  public static SurfacePattern Of(string surfaceKey) => ByKey.GetValueOrDefault(surfaceKey, Plain);

  /// <summary>
  /// Gets the color a surface's pattern is tinted with.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no material.</param>
  /// <param name="catalog">Catalog of the drawn world; null for one without materials.</param>
  /// <returns>The pattern's own tint, or else the color of the material (<see cref="MaterialColors"/>).</returns>
  public static Color TintOf(string surfaceKey, ThmCatalog? catalog) => Of(surfaceKey).Tint ?? MaterialColors.Of(catalog, surfaceKey);
}
