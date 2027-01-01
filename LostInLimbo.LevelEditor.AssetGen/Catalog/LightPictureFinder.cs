using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Finds the lamps whose light needs a picture: those that shine in all directions and have a part that lets some of the light through.
/// </summary>
/// <param name="data">Shared tables of the catalog, in which upper and lower case of keys make no difference.</param>
internal sealed class LightPictureFinder(ThmAssets data)
{
  /// <summary>
  /// Finds the pictures of an asset.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <returns>One picture for each look that needs one, in their order.</returns>
  public IReadOnlyList<LightPicture> Find(ThmAsset asset)
  {
    if (asset.Light is not { Kind: EnThmLightKind.Point } light) return [];
    var pictures = new List<LightPicture>();
    for (int look = 0; look <= asset.Variants.Count; look++)
    {
      IReadOnlyDictionary<string, string>? replaced = look > 0 ? asset.Variants[look - 1].Materials : null;
      (string Name, ThmMaterial? Material)[] slots =
        [.. asset.MaterialSlots.Select(slot => (slot.Slot, data.Materials.GetValueOrDefault(replaced?.GetValueOrDefault(slot.Slot) ?? slot.Material ?? string.Empty)))];
      (string Name, ThmMaterial? Material, MaterialLight Light)[] read =
        [.. slots.Select(slot => (slot.Name, slot.Material, slot.Material == null ? MaterialLight.None : MaterialLight.Read(slot.Material).Light))];
      if (!read.Any(slot => slot.Light.IsShade)) continue;
      pictures.Add(new LightPicture(look, light.Offset,
      [
        .. read.Where(slot => slot.Light is { CastsShadow: false, Through: not 1f }).Select(slot => new LightPictureSlot(
          slot.Name, slot.Material == null ? null : AssetCatalog.Color(data, slot.Material), slot.Material == null ? null : AssetCatalog.Shared(slot.Material),
          slot.Light.Through ?? 0f, slot.Light.Blur) { ColorSet = slot.Material == null ? null : MaterialColorSets.SetOf(slot.Material) }),
      ]));
    }
    return pictures;
  }

  /// <summary>
  /// Whether two assets need the same pictures.
  /// </summary>
  /// <param name="first">Pictures of one.</param>
  /// <param name="second">Pictures of the other.</param>
  /// <returns>True when they do.</returns>
  public static bool IsSame(IReadOnlyList<LightPicture> first, IReadOnlyList<LightPicture> second) =>
    first.Count == second.Count && first.Zip(second).All(pair => pair.First.IsSame(pair.Second));
}
