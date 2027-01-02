using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Finds the numbers that a model should keep to, in the <c>meta</c> of its asset and of the catalog. When assets share a model,
/// each gets its number by the same rule, and the highest counts; of sizes, the one with the most pixels.
/// </summary>
public static class ModelLimits
{
  /// <summary>Source of what an asset says itself.</summary>
  private const string OwnSource = "set for this asset";

  /// <summary>
  /// Finds the most triangles a model should have: the asset's own number, or else the highest one that the catalog gives to its
  /// tags. Tags match exactly.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="sharing">Other assets with the same model, by key.</param>
  /// <param name="meta">Technical facts of the catalog; null for none.</param>
  /// <returns>Budget; null when nothing gives one.</returns>
  public static ModelLimit? Triangles(ThmAsset asset, IReadOnlyList<KeyValuePair<string, ThmAsset>> sharing, ThmCatalogMeta? meta) =>
    Highest(asset, sharing, asset => asset.Meta?.Triangles, asset => OfTags(asset.Tags, meta));

  /// <summary>
  /// Finds the size that a model's color images should have. Only assets give one, not the catalog.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="sharing">Other assets with the same model, by key.</param>
  /// <returns>The size with the most pixels, this asset's own of equal ones; null when no asset gives one, and <see cref="TextureResolution"/> counts.</returns>
  public static SizeLimit? TextureSize(ThmAsset asset, IReadOnlyList<KeyValuePair<string, ThmAsset>> sharing)
  {
    ArgumentNullException.ThrowIfNull(asset);
    ArgumentNullException.ThrowIfNull(sharing);
    SizeLimit? largest = asset.Meta?.TextureSize is { } own ? new SizeLimit(own, OwnSource) : null;
    foreach ((string key, ThmAsset other) in sharing)
      if (other.Meta?.TextureSize is { } size && (largest == null || PixelsOf(size) > PixelsOf(largest.Size)))
        largest = new SizeLimit(size, SourceOf(key));
    return largest;
  }

  /// <summary>
  /// Finds the resolution of all textures of the catalog. It doesn't count for models with a <see cref="TextureSize"/>.
  /// </summary>
  /// <param name="meta">Technical facts of the catalog; null for none.</param>
  /// <returns>Pixels per meter; null when the catalog gives none.</returns>
  public static ModelLimit? TextureResolution(ThmCatalogMeta? meta) => meta?.TextureRes is { } general ? new ModelLimit(general, "default of the catalog") : null;

  /// <summary>
  /// Finds the highest number among assets that share a model.
  /// </summary>
  /// <param name="asset">Asset that is asked about. Its number is taken when another one is the same.</param>
  /// <param name="sharing">Other assets with the same model, by key.</param>
  /// <param name="own">Gets the number set for an asset; null for none.</param>
  /// <param name="general">Gets what the catalog says about an asset without a number of its own; null for nothing.</param>
  /// <returns>Highest number; null when there is none.</returns>
  private static ModelLimit? Highest(
    ThmAsset asset, IReadOnlyList<KeyValuePair<string, ThmAsset>> sharing, Func<ThmAsset, int?> own, Func<ThmAsset, ModelLimit?> general)
  {
    ArgumentNullException.ThrowIfNull(asset);
    ArgumentNullException.ThrowIfNull(sharing);
    ModelLimit? highest = own(asset) is { } number ? new ModelLimit(number, OwnSource) : general(asset);
    foreach ((string key, ThmAsset other) in sharing)
    {
      ModelLimit? limit = own(other) is { } set
        ? new ModelLimit(set, SourceOf(key))
        : general(other) is { } found ? found with { Source = $"{found.Source}, of {key}, same model" } : null;
      if (limit != null && (highest == null || limit.Number > highest.Number)) highest = limit;
    }
    return highest;
  }

  /// <summary>
  /// Names the source of what another asset with the same model says.
  /// </summary>
  /// <param name="key">Key of that asset.</param>
  /// <returns>Text.</returns>
  private static string SourceOf(string key) => $"set for {key}, same model";

  /// <summary>
  /// Counts the pixels of an image.
  /// </summary>
  /// <param name="size">Its size.</param>
  /// <returns>Number of pixels.</returns>
  private static long PixelsOf(ThmPixelSize size) => (long)size.Width * size.Height;

  /// <summary>
  /// Finds the highest budget among tags.
  /// </summary>
  /// <param name="tags">Tags of an asset.</param>
  /// <param name="meta">Technical facts of the catalog; null for none.</param>
  /// <returns>Budget and its tag; null when no tag has one.</returns>
  private static ModelLimit? OfTags(IReadOnlyList<string> tags, ThmCatalogMeta? meta) => meta == null ? null : tags
    .Where(meta.TriangleBudget.ContainsKey)
    .Select(tag => new ModelLimit(meta.TriangleBudget[tag], tag))
    .MaxBy(limit => limit.Number);
}
