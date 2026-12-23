using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Pattern of a finish: a grey image, tinted with the finish's colour.
/// </summary>
/// <param name="File">File name of its colour image; its other images are named after it (see <see cref="Shell.PatternMaps"/>).</param>
/// <param name="SizeMetres">Edge length of one repeat of the images, metres.</param>
public sealed record FinishPattern(string File, float SizeMetres);

/// <summary>
/// Patterns of the placeholder room's finishes. Their colours come from <see cref="DebugAssetCatalog.FinishColor"/>.
/// Engine-free.
/// </summary>
public static class FinishPatterns
{
  /// <summary>Faint grid for everything without a pattern of its own: no finish, custom and unknown ones.</summary>
  public static readonly FinishPattern Plain = new("Plain.png", 1.0f);

  /// <summary>Patterns by finish key.</summary>
  private static readonly Dictionary<string, FinishPattern> ByKey = new()
  {
    [DebugAssetCatalog.WallpaperFinishKey] = new FinishPattern("Wallpaper.png", 1.0f),
    [DebugAssetCatalog.CeilingFinishKey] = new FinishPattern("Ceiling.png", 2.0f),
    [DebugAssetCatalog.WoodFloorFinishKey] = new FinishPattern("FloorWood.png", 2.0f),
    [DebugAssetCatalog.RoofFinishKey] = new FinishPattern("Roof.png", 1.0f),
    [DebugAssetCatalog.FacadeFinishKey] = new FinishPattern("Facade.png", 1.0f),
    [DebugAssetCatalog.FundamentFinishKey] = new FinishPattern("Fundament.png", 2.0f),
  };

  /// <summary>All patterns.</summary>
  public static IReadOnlyCollection<FinishPattern> All { get; } = [.. ByKey.Values, Plain];

  /// <summary>
  /// Gets the pattern of a finish.
  /// </summary>
  /// <param name="finishKey">Finish key; empty for no finish.</param>
  /// <returns>Its pattern, or <see cref="Plain"/>.</returns>
  public static FinishPattern Of(string finishKey) => ByKey.GetValueOrDefault(finishKey, Plain);
}
