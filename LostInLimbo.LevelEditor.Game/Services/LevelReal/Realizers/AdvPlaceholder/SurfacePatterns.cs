using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Pattern of a surface: a grey image, tinted with a colour.
/// </summary>
/// <param name="File">File name of its colour image; its other images are named after it (see <see cref="Shell.PatternMaps"/>).</param>
/// <param name="SizeMetres">Edge length of one repeat of the images, metres.</param>
/// <param name="Tint">Its colour (sRGB); null when it is that of the finish.</param>
/// <param name="IsStrip">Whether it has lines along a strip, which must lie the same on every strip (see <see cref="Shell.LevelMaterials.GetTextured"/>).</param>
public sealed record SurfacePattern(string File, float SizeMetres, Color? Tint = null, bool IsStrip = false);

/// <summary>
/// Patterns of the surfaces of the placeholder room. A surface is named by its key: a finish of walls, slabs and fillers, or a
/// part of a feature (stairs, ladder). Engine-free.
/// </summary>
/// <remarks>
/// Images follow the world position. The parts of features have any size and place, so their patterns have neither joints nor
/// a direction, except for strips.
/// </remarks>
public static class SurfacePatterns
{
  /// <summary>Surface of stairs, but for <see cref="StairsEdgeKey"/>.</summary>
  public const string StairsKey = DebugAssetCatalog.StairsStraightKey;

  /// <summary>Surface of the strip along the front edge of every step.</summary>
  public const string StairsEdgeKey = "debug.feat.stairs.edge";

  /// <summary>Surface of ladders.</summary>
  public const string LadderKey = DebugAssetCatalog.LadderKey;

  /// <summary>Colour of <see cref="StairsEdgeKey"/>: darker than the stairs, so single steps can be told apart from above.</summary>
  private static readonly Color StairsEdgeTint = new(104, 104, 108);

  /// <summary>
  /// Tint of <see cref="LadderKey"/>: that of its bare metal, as images only darken a tint. The paint's grey in the image makes
  /// it <see cref="DebugAssetCatalog.LadderColor"/>.
  /// </summary>
  private static readonly Color LadderTint = new(176, 190, 214);

  /// <summary>Faint grid for everything without a pattern of its own: no finish, custom and unknown ones.</summary>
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
    [StairsEdgeKey] = new SurfacePattern("StairsEdge.png", 0.25f, StairsEdgeTint, IsStrip: true),
    [LadderKey] = new SurfacePattern("PaintedSteel.png", 0.5f, LadderTint),
  };

  /// <summary>All patterns.</summary>
  public static IReadOnlyCollection<SurfacePattern> All { get; } = [.. ByKey.Values, Plain];

  /// <summary>
  /// Gets the pattern of a surface.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no finish.</param>
  /// <returns>Its pattern, or <see cref="Plain"/>.</returns>
  public static SurfacePattern Of(string surfaceKey) => ByKey.GetValueOrDefault(surfaceKey, Plain);

  /// <summary>
  /// Gets the colour a surface's pattern is tinted with.
  /// </summary>
  /// <param name="surfaceKey">Surface key; empty for no finish.</param>
  /// <returns>The pattern's own tint, or else the colour of the finish (<see cref="DebugAssetCatalog.FinishColor"/>).</returns>
  public static Color TintOf(string surfaceKey) => Of(surfaceKey).Tint ?? DebugAssetCatalog.FinishColor(surfaceKey);
}
