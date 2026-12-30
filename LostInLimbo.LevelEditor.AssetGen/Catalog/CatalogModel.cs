using System.Collections.Generic;
using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A model that the catalog names, with all assets that use it.
/// </summary>
/// <param name="Location">Where it is.</param>
/// <param name="Assets">Assets that name it, sorted by key; at least one.</param>
/// <param name="Problems">Why the assets can't share it: another box or other slots; empty when they can.</param>
public sealed record CatalogModel(AssetLocation Location, IReadOnlyList<AssetBrief> Assets, IReadOnlyList<string> Problems)
{
  /// <summary>The asset that says size and slots. The others say the same, or there are <see cref="Problems"/>.</summary>
  public AssetBrief Main => Assets[0];

  /// <summary>Pictures of its light that the editor needs, in the order of the looks; empty for all but lamps with a shade.</summary>
  public IReadOnlyList<LightPicture> LightPictures { get; init; } = [];
}
