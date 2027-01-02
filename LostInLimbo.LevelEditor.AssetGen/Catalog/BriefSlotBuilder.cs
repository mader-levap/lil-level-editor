using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Collects what the catalog says about the material slots of a model.
/// </summary>
/// <param name="data">Shared tables of the catalog, in which upper and lower case of keys make no difference.</param>
internal sealed class BriefSlotBuilder(ThmAssets data)
{
  /// <summary>Slot of an opening or its part that is a pane of glass. The editor has the same name in <c>OpeningPieceReader</c>.</summary>
  private const string GlassSlot = "glass";

  /// <summary>
  /// Whether a slot is the pane of a door, a window or a part of one.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="slot">One of its slots.</param>
  /// <returns>True for the glass of openings and their parts. In a thing, a slot of that name can be anything.</returns>
  public static bool IsGlass(ThmAsset asset, ThmMaterialSlot slot) =>
    asset.Kind is EnThmAssetKind.Opening or EnThmAssetKind.OpeningPart && slot.Slot == GlassSlot;

  /// <summary>
  /// Describes the slots of an asset's model.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="sharing">Keys of the other assets with the same model.</param>
  /// <returns>Slots in the order of the catalog.</returns>
  public IReadOnlyList<BriefSlot> Build(ThmAsset asset, IReadOnlyList<string> sharing) =>
    [.. asset.MaterialSlots.Select(slot => Build(asset, slot, sharing))];

  /// <summary>
  /// Describes a slot with all its materials.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="slot">Slot.</param>
  /// <param name="sharing">Keys of the other assets with the same model.</param>
  /// <returns>Slot of the brief.</returns>
  private BriefSlot Build(ThmAsset asset, ThmMaterialSlot slot, IReadOnlyList<string> sharing)
  {
    (string? description, string? color, BriefColorSet? colorSet, BriefTextureSet? textureSet, string? shared, string? wear, MaterialNumbers numbers) = Look(slot.Material);
    return new BriefSlot(slot.Slot, slot.Material, description, color, shared, wear, numbers)
    {
      ColorSet = colorSet,
      TextureSet = textureSet,
      TakesWall = slot.From == EnThmMaterialSource.Wall,
      Replacements = Replacements(asset, slot, sharing),
      OtherModels = slot.Material == null ? [] : ModelsWith(slot.Material, AssetCatalog.Text(asset.Model)),
    };
  }

  /// <summary>
  /// Finds the other materials of a slot: in the looks of the asset, and in assets that share its model.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="slot">Slot.</param>
  /// <param name="sharing">Keys of the other assets with the same model.</param>
  /// <returns>Each material once.</returns>
  private IReadOnlyList<BriefReplacement> Replacements(ThmAsset asset, ThmMaterialSlot slot, IReadOnlyList<string> sharing)
  {
    var uses = new List<(string Material, string UsedBy)>();
    for (int i = 0; i < asset.Variants.Count; i++)
      if (asset.Variants[i].Materials.TryGetValue(slot.Slot, out string? material))
        uses.Add((material, $"look {(asset.Variants[i].Tags.Count > 0 ? string.Join(" ", asset.Variants[i].Tags) : i + 1)}"));
    // Of the others, only what the asset itself doesn't have.
    HashSet<string> known = [.. uses.Select(use => use.Material)];
    foreach (string key in sharing)
      foreach (string material in MaterialsOf(data.Assets[key], slot.Slot).Distinct(StringComparer.Ordinal))
        if (!known.Contains(material)) uses.Add((material, $"asset {key}"));
    // Compared as the editor does: a model's own material is only used where the key is exactly that of the slot.
    return
    [
      .. uses.Where(use => use.Material != slot.Material).GroupBy(use => use.Material, use => use.UsedBy, StringComparer.Ordinal).Select(group =>
      {
        (string? description, string? color, BriefColorSet? colorSet, BriefTextureSet? textureSet, string? shared, string? wear, MaterialNumbers numbers) = Look(group.Key);
        return new BriefReplacement(group.Key, [.. group], description, color, shared, wear, numbers) { ColorSet = colorSet, TextureSet = textureSet };
      }),
    ];
  }

  /// <summary>
  /// Finds the models that use a material.
  /// </summary>
  /// <param name="material">Key of the material.</param>
  /// <param name="except">Model to leave out; null for none.</param>
  /// <returns>Ids, sorted.</returns>
  private IReadOnlyList<string> ModelsWith(string material, string? except) =>
  [
    .. data.Assets.Values
      .Where(asset => asset.MaterialSlots.Any(slot => MaterialsOf(asset, slot.Slot).Contains(material, StringComparer.OrdinalIgnoreCase)))
      .Select(asset => AssetCatalog.Text(asset.Model))
      .OfType<string>()
      .Where(model => model != except)
      .Distinct(StringComparer.Ordinal)
      .Order(StringComparer.Ordinal),
  ];

  /// <summary>
  /// Lists the materials that a slot has in any look of an asset.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="slot">Name of the slot.</param>
  /// <returns>Keys; may repeat.</returns>
  private static IEnumerable<string> MaterialsOf(ThmAsset asset, string slot) =>
    asset.MaterialSlots.Where(candidate => candidate.Slot == slot).Select(candidate => candidate.Material)
      .Concat(asset.Variants.Select(variant => variant.Materials.GetValueOrDefault(slot)))
      .OfType<string>();

  /// <summary>
  /// Tells how a material looks.
  /// </summary>
  /// <param name="key">Its key; null for none.</param>
  /// <returns>
  /// Description, color, color set, texture set, id of the shared Stride material, way to wear out, and numbers; null where the catalog doesn't say.
  /// </returns>
  private (string? Description, string? Color, BriefColorSet? ColorSet, BriefTextureSet? TextureSet, string? Shared, string? Wear, MaterialNumbers Numbers) Look(string? key) =>
    key != null && data.Materials.TryGetValue(key, out ThmMaterial? material)
      ? (AssetCatalog.Text(material.Description), AssetCatalog.Color(data, material), ColorSetOf(material), TextureSetOf(material), AssetCatalog.Shared(material), AssetCatalog.Wear(material),
         MaterialNumbers.Read(material).Numbers)
      : (null, null, null, null, null, null, MaterialNumbers.None);

  /// <summary>
  /// Reads the color set of a material.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <returns>Set; null when the material names none.</returns>
  private BriefColorSet? ColorSetOf(ThmMaterial material) => MaterialColorSets.SetOf(material) is { } name
    ? new BriefColorSet(name, [.. data.ColorSets.GetValueOrDefault(name, []).Select(color => new BriefColor(color.Color, color.Weight))])
    : null;

  /// <summary>
  /// Reads the texture set of a material.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <returns>Set; null when the material names none.</returns>
  private BriefTextureSet? TextureSetOf(ThmMaterial material) =>
    MaterialTextureSets.SetOf(material) is { } name ? BriefTextureSet.Of(name, data.TextureSets.GetValueOrDefault(name)) : null;
}
