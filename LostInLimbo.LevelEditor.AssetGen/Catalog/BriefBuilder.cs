using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Collects what the catalog says about the model of an asset.
/// </summary>
public static class BriefBuilder
{
  /// <summary>Triangles that should be enough for furniture, lamps, doors and windows, as in the catalog's general description.</summary>
  public const int TriangleLimit = 300;

  /// <summary>Triangles that should be enough for stairs and ladders, as in the catalog's general description.</summary>
  public const int FeatureTriangleLimit = 1000;

  /// <summary>Parameter of a material with its color.</summary>
  private const string ColorParameter = "color";

  /// <summary>
  /// Collects the data.
  /// </summary>
  /// <param name="key">Key of the asset, as in <paramref name="assets"/>.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <param name="materials">All materials of the catalog.</param>
  /// <param name="general">What holds for all assets; null when nobody wrote it.</param>
  /// <returns>Brief.</returns>
  public static AssetBrief Build(string key, IReadOnlyDictionary<string, ThmAsset> assets, IReadOnlyDictionary<string, ThmMaterial> materials, string? general)
  {
    ArgumentNullException.ThrowIfNull(key);
    ArgumentNullException.ThrowIfNull(assets);
    ArgumentNullException.ThrowIfNull(materials);

    ThmAsset asset = assets[key];
    ModelBounds? bounds = BoundsRules.Find(key, asset, assets, out string? problem);
    return new AssetBrief
    {
      Key = key,
      Kind = asset.Kind.ToString(),
      Model = AssetCatalog.Text(asset.Model),
      Description = AssetCatalog.Text(asset.Description),
      General = general,
      Bounds = bounds,
      Pivot = PivotOf(key, asset, assets),
      Stretch = asset.Stretch.ToString(),
      TriangleLimit = asset.Kind == EnThmAssetKind.Feature ? FeatureTriangleLimit : TriangleLimit,
      Slots = [.. asset.MaterialSlots.Select(slot => SlotOf(slot, materials))],
      Boxes = BoxesOf(asset),
      Notes = NotesOf(asset, bounds, problem),
    };
  }

  /// <summary>
  /// Describes a slot with its material.
  /// </summary>
  /// <param name="slot">Slot.</param>
  /// <param name="materials">All materials of the catalog.</param>
  /// <returns>Slot of the brief.</returns>
  private static BriefSlot SlotOf(ThmMaterialSlot slot, IReadOnlyDictionary<string, ThmMaterial> materials)
  {
    ThmMaterial? material = slot.Material != null ? materials.GetValueOrDefault(slot.Material) : null;
    return new BriefSlot(
      slot.Slot,
      slot.Material,
      AssetCatalog.Text(material?.Description),
      AssetCatalog.Text(material?.Params.GetValueOrDefault(ColorParameter)),
      material != null ? AssetCatalog.Shared(material) : null);
  }

  /// <summary>
  /// Boxes to respect while modelling.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <returns>Surfaces and clear area.</returns>
  private static IReadOnlyList<BriefBox> BoxesOf(ThmAsset asset)
  {
    var boxes = new List<BriefBox>();
    for (int i = 0; i < asset.Surfaces.Count; i++)
      boxes.Add(new BriefBox($"surface {i + 1}", asset.Surfaces[i].Min, asset.Surfaces[i].Max));
    if (BoundsRules.ClearArea(asset) is { } clear) boxes.Add(clear);
    return boxes;
  }

  /// <summary>
  /// Says where the pivot is.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">Asset.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>Sentence.</returns>
  private static string PivotOf(string key, ThmAsset asset, IReadOnlyDictionary<string, ThmAsset> assets) => asset.Kind switch
  {
    EnThmAssetKind.Opening => "The lower corner of the frame's outline at its -X end. " + DepthOf(asset.Place),
    EnThmAssetKind.OpeningPart when Component(key, assets) is { } component => component switch
    {
      { Anchor: { } anchor, Moves: true } => $"The hinge, at {Fractions(anchor)} of the clear area's width and height. {DepthOf(component.Place)}",
      { Anchor: { } anchor } => $"At {Fractions(anchor)} of the clear area's width and height. {DepthOf(component.Place)}",
      _ => $"The lower corner of the frame's outline at its -X end. {DepthOf(component.Place)}",
    },
    EnThmAssetKind.Dressing => $"At {Fractions(asset.Anchor ?? new Vector2(0.5f, 0.5f))} of the clear area's width and height, on the wall's surface. On stretched axes at the lower end.",
    _ => "The origin of the box's numbers.",
  };

  /// <summary>
  /// Says where Y = 0 is.
  /// </summary>
  /// <param name="place">Where the piece stands in the wall.</param>
  /// <returns>Sentence.</returns>
  private static string DepthOf(EnOpeningPlace place) =>
    place is EnOpeningPlace.Front or EnOpeningPlace.Back ? "Y = 0 is the wall's surface, +Y points away from it." : "Y = 0 is the middle of the wall.";

  /// <summary>
  /// Finds out how a part is used.
  /// </summary>
  /// <param name="key">Key of the part.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>The first use by key of the opening; null when no opening uses it.</returns>
  private static ThmOpeningComponent? Component(string key, IReadOnlyDictionary<string, ThmAsset> assets) =>
    assets.OrderBy(entry => entry.Key, StringComparer.Ordinal)
      .SelectMany(entry => entry.Value.Components)
      .FirstOrDefault(component => string.Equals(component.Asset, key, StringComparison.OrdinalIgnoreCase));

  /// <summary>
  /// Fractions as text.
  /// </summary>
  /// <param name="fractions">Fractions.</param>
  /// <returns>For example <c>(0.5, 1)</c>.</returns>
  private static string Fractions(Vector2 fractions) => FormattableString.Invariant($"({fractions.X:0.###}, {fractions.Y:0.###})");

  /// <summary>
  /// Further things to know.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="bounds">Box of the model.</param>
  /// <param name="problem">Why there is no box.</param>
  /// <returns>Sentences.</returns>
  private static IReadOnlyList<string> NotesOf(ThmAsset asset, ModelBounds? bounds, string? problem)
  {
    var notes = new List<string>();
    if (problem != null) notes.Add(problem);
    if (bounds is { OpenBelow: true }) notes.Add("The sides may reach further down than the box, to the floor in front of the wall.");
    if (asset.Stretch != EnThmAxes.None) notes.Add($"The model is stretched along {asset.Stretch}, so it has to look right at any size.");
    if (asset.Variants.Count > 0) notes.Add($"It has {asset.Variants.Count} further look(s) with other materials on the same model.");
    if (asset.Kind == EnThmAssetKind.Opening) notes.Add("The model is never scaled. Its outer edge has to be solid, or a gap to the wall shows.");
    return notes;
  }
}
