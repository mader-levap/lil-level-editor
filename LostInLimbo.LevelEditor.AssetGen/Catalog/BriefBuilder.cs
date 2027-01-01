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
  /// <summary>
  /// Collects the data.
  /// </summary>
  /// <param name="key">Key of the asset, as in <paramref name="data"/>.</param>
  /// <param name="data">Shared tables of the catalog, in which upper and lower case of keys make no difference.</param>
  /// <param name="general">What holds for all assets; null when nobody wrote it.</param>
  /// <param name="meta">Technical facts that hold for all assets; null for none.</param>
  /// <returns>Brief.</returns>
  public static AssetBrief Build(string key, ThmAssets data, string? general, ThmCatalogMeta? meta)
  {
    ArgumentNullException.ThrowIfNull(key);
    ArgumentNullException.ThrowIfNull(data);

    IReadOnlyDictionary<string, ThmAsset> assets = data.Assets;
    ThmAsset asset = assets[key];
    ModelBounds? bounds = BoundsRules.Find(key, asset, assets, out string? problem);
    string? topDown = AssetCatalog.Text(asset.TopDown), outlineProblem = null;
    IReadOnlyList<IReadOnlyList<Vector2>> outlines = [];
    if (topDown != null) TopDownOutline.TryParse(topDown, out outlines, out outlineProblem);
    IReadOnlyList<string> sharing = SharingModel(key, asset, assets);
    KeyValuePair<string, ThmAsset>[] others = [.. sharing.Select(other => KeyValuePair.Create(other, assets[other]))];
    ModelLimit? size = ModelLimits.TextureSize(asset, others);
    IReadOnlyList<BriefBox> movingParts = MovingPartsOf(asset, assets);
    return new AssetBrief
    {
      Key = key,
      Kind = asset.Kind.ToString(),
      Model = AssetCatalog.Text(asset.Model),
      SharedWith = sharing,
      Description = AssetCatalog.Text(asset.Description),
      General = general,
      Bounds = bounds,
      Pivot = PivotOf(key, asset, assets),
      Stretch = asset.Stretch.ToString(),
      TriangleLimit = ModelLimits.Triangles(asset, others, meta),
      TextureSize = size,
      TextureResolution = size == null ? ModelLimits.TextureResolution(meta) : null,
      Tags = asset.Tags,
      Mount = asset.Mount == EnThmMount.None ? null : asset.Mount.ToString(),
      NeedsWalls = asset.NeedsWalls == EnThmSides.None ? null : asset.NeedsWalls.ToString(),
      Walls = WallsOf(asset),
      RestFaces = asset.RestFaces?.ToString(),
      TopDown = topDown,
      Outlines = outlines,
      Light = asset.Light is { } light ? new BriefLight(light.Kind.ToString(), light.Color, light.Offset, light.Direction, light.Angle, light.Profile) : null,
      Related = RelatedTo(key, asset, assets),
      Slots = new BriefSlotBuilder(data).Build(asset, sharing),
      Boxes = [.. BoxesOf(asset), .. movingParts],
      MovingParts = movingParts,
      Holds = [.. asset.Holds.Select(hold => hold.Position)],
      Notes = [.. NotesOf(asset, bounds, problem), .. WallNotesOf(key, asset, assets), .. outlineProblem != null ? [outlineProblem] : Array.Empty<string>()],
    };
  }

  /// <summary>
  /// Finds the other assets with the same model.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">Asset.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>Keys, sorted.</returns>
  private static IReadOnlyList<string> SharingModel(string key, ThmAsset asset, IReadOnlyDictionary<string, ThmAsset> assets) =>
    AssetCatalog.Text(asset.Model) is not { } model
      ? []
      : [.. assets.Where(other => other.Value.Model == model && other.Key != key).Select(other => other.Key).Order(StringComparer.Ordinal)];

  /// <summary>
  /// Tells which other assets belong to an asset. They aren't part of its model.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">Asset.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>One text for each.</returns>
  private static IReadOnlyList<string> RelatedTo(string key, ThmAsset asset, IReadOnlyDictionary<string, ThmAsset> assets)
  {
    var related = new List<string>();
    foreach (ThmOpeningComponent component in asset.Components)
      related.Add($"has the part {component.Asset} (place {component.Place}{(component.Moves ? ", moves" : string.Empty)}){InsteadOf(component)}");
    foreach (ThmMovingPart part in asset.MovingParts) related.Add($"has the moving part {part.Asset}, closed at {BriefText.Point(part.Position)}; {MotionOf(part)}");
    if (asset.Parts is { } parts) related.Add($"joined in a row, it is replaced by {parts.Left}, {parts.Middle} and {parts.Right}");
    if (asset.Mirror is { } mirror) related.Add($"mirrored, it is {mirror}");
    if (asset.VersionOf is { } origin) related.Add($"is a version of {origin}, which needs no wall");
    foreach ((string version, ThmAsset other) in VersionsOf(asset.VersionOf ?? key, assets))
      if (!string.Equals(version, key, StringComparison.OrdinalIgnoreCase)) related.Add($"with walls at {other.NeedsWalls}, it is replaced by {version}");
    foreach ((string opening, ThmAsset other) in assets.OrderBy(entry => entry.Key, StringComparer.Ordinal))
      foreach (ThmOpeningComponent component in other.Components)
      {
        if (!BoundsRules.MayBe(component, key)) continue;
        bool isOwn = string.Equals(component.Asset, key, StringComparison.OrdinalIgnoreCase);
        related.Add($"is a part of {opening} (place {component.Place}){(isOwn ? string.Empty : $", instead of {component.Asset}")}");
      }
    foreach ((string entity, ThmAsset other) in assets.OrderBy(entry => entry.Key, StringComparer.Ordinal))
      foreach (ThmMovingPart part in other.MovingParts)
        if (IsMovingPart(part, key)) related.Add($"is a moving part of {entity}, closed at {BriefText.Point(part.Position)}; {MotionOf(part)}");
    foreach (ThmHold hold in asset.Holds) related.Add($"holds {HeldBy(hold, assets)} at {BriefText.Point(hold.Position)}");
    foreach ((string entity, ThmAsset other) in assets.OrderBy(entry => entry.Key, StringComparer.Ordinal))
      foreach (ThmHold hold in other.Holds)
        if (asset.Kind == EnThmAssetKind.Entity && asset.Tags.Contains(hold.Takes)) related.Add($"is held by {entity}, its pivot at {BriefText.Point(hold.Position)} there");
    return related;
  }

  /// <summary>
  /// Names what may be held at a place.
  /// </summary>
  /// <param name="hold">The place.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>Keys of the assets with its tag, sorted; the tag when there are none.</returns>
  private static string HeldBy(ThmHold hold, IReadOnlyDictionary<string, ThmAsset> assets)
  {
    string[] keys = [.. assets.Where(entry => entry.Value.Kind == EnThmAssetKind.Entity && entry.Value.Tags.Contains(hold.Takes)).Select(entry => entry.Key).Order(StringComparer.Ordinal)];
    return keys.Length > 0 ? string.Join(" or ", keys) : $"what has the tag {hold.Takes}";
  }

  /// <summary>
  /// Finds the versions of an asset for walls.
  /// </summary>
  /// <param name="key">Key of the asset without walls, in any spelling.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>Versions, sorted by key.</returns>
  private static IEnumerable<KeyValuePair<string, ThmAsset>> VersionsOf(string key, IReadOnlyDictionary<string, ThmAsset> assets) =>
    assets.Where(entry => string.Equals(entry.Value.VersionOf, key, StringComparison.OrdinalIgnoreCase)).OrderBy(entry => entry.Key, StringComparer.Ordinal);

  /// <summary>
  /// Works out where the walls are that a version needs.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <returns>The side of the box at each wall; empty without walls or a box.</returns>
  private static IReadOnlyList<BriefBox> WallsOf(ThmAsset asset)
  {
    var walls = new List<BriefBox>();
    if (asset.Box is not { } box) return walls;
    foreach (EnThmSides side in new[] { EnThmSides.XMinus, EnThmSides.XPlus, EnThmSides.YMinus, EnThmSides.YPlus })
    {
      if ((asset.NeedsWalls & side) == 0) continue;
      (Vector3 min, Vector3 max) = side switch
      {
        EnThmSides.XMinus => (box.Min, box.Max with { X = box.Min.X }),
        EnThmSides.XPlus => (box.Min with { X = box.Max.X }, box.Max),
        EnThmSides.YMinus => (box.Min, box.Max with { Y = box.Min.Y }),
        _ => (box.Min with { Y = box.Max.Y }, box.Max),
      };
      walls.Add(new BriefBox($"wall {side}", min, max));
    }
    return walls;
  }

  /// <summary>
  /// Says on which walls the model may rely, when there are versions for some.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">Asset.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>One sentence or none.</returns>
  private static IEnumerable<string> WallNotesOf(string key, ThmAsset asset, IReadOnlyDictionary<string, ThmAsset> assets)
  {
    if (asset.NeedsWalls != EnThmSides.None)
      yield return $"It stands only where a wall touches its box at {asset.NeedsWalls}: there it may be open and be fixed to the wall. Every other side has to look finished and may not rely on a wall.";
    else if (VersionsOf(key, assets).Any())
      yield return "It stands where no version for walls suits, also in the middle of a room: every side has to look finished, and nothing may rely on a wall.";
  }

  /// <summary>Whether a moving part is a certain asset. Keys are compared in any spelling, as elsewhere.</summary>
  private static bool IsMovingPart(ThmMovingPart part, string key) => string.Equals(part.Asset, key, StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// Says how a moving part opens.
  /// </summary>
  /// <param name="part">Part.</param>
  /// <returns>For example <c>it opens by sliding [0.4, 0, 0]</c>.</returns>
  private static string MotionOf(ThmMovingPart part)
  {
    var ways = new List<string>();
    if (part.Slide != Vector3.Zero) ways.Add($"sliding {BriefText.Point(part.Slide)}");
    if (part.OpenAngle != 0f) ways.Add(FormattableString.Invariant($"turning about {part.Axis} by {part.OpenAngle:0.###} degrees (right-handed)"));
    return ways.Count == 0 ? "it doesn't move" : $"it opens by {string.Join(" and ", ways)}";
  }

  /// <summary>
  /// Names the assets that may be drawn instead of a component's own one.
  /// </summary>
  /// <param name="component">Component.</param>
  /// <returns>For example <c>, or instead a (weight 0.5) or b (weight 1)</c>; empty when there are none.</returns>
  private static string InsteadOf(ThmOpeningComponent component) => component.Alternatives.Count == 0
    ? string.Empty
    : ", or instead " + string.Join(" or ", component.Alternatives.Select(other => FormattableString.Invariant($"{other.Asset} (weight {other.Weight:0.###})")));

  /// <summary>
  /// Boxes to respect while modelling.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <returns>Surfaces, clear area and inner box.</returns>
  private static IReadOnlyList<BriefBox> BoxesOf(ThmAsset asset)
  {
    var boxes = new List<BriefBox>();
    for (int i = 0; i < asset.Surfaces.Count; i++)
      boxes.Add(new BriefBox($"surface {i + 1}", asset.Surfaces[i].Min, asset.Surfaces[i].Max));
    if (BoundsRules.ClearArea(asset) is { } clear) boxes.Add(clear);
    if (asset.InnerBox is { } inner && inner != asset.Box) boxes.Add(new BriefBox("inner box", inner.Min, inner.Max));
    return boxes;
  }

  /// <summary>
  /// Works out where the moving parts of an entity are while closed.
  /// </summary>
  /// <param name="asset">Asset.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>The box of each part that has one.</returns>
  private static IReadOnlyList<BriefBox> MovingPartsOf(ThmAsset asset, IReadOnlyDictionary<string, ThmAsset> assets)
  {
    var boxes = new List<BriefBox>();
    for (int i = 0; i < asset.MovingParts.Count; i++)
    {
      ThmMovingPart part = asset.MovingParts[i];
      if (assets.FirstOrDefault(entry => IsMovingPart(part, entry.Key)).Value?.Box is { } box)
        boxes.Add(new BriefBox($"moving part {i + 1}", box.Min + part.Position, box.Max + part.Position));
    }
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
      { Anchor: { } anchor, Hinge: { } hinge } =>
        $"The hinge, at {Fractions(anchor)} of the clear area's width and height, and from there {BriefText.Point(hinge.Offset)}. {DepthOf(component.Place, hinge.Offset.Y)} "
        + FormattableString.Invariant($"It turns about {hinge.Axis}, by {hinge.OpenAngle:0.###} degrees until it is open (right-handed)."),
      { Anchor: { } anchor, Moves: true } => $"The hinge, at {Fractions(anchor)} of the clear area's width and height. {DepthOf(component.Place)}",
      { Anchor: { } anchor } => $"At {Fractions(anchor)} of the clear area's width and height. {DepthOf(component.Place)}",
      _ => $"The lower corner of the frame's outline at its -X end. {DepthOf(component.Place)}",
    },
    EnThmAssetKind.Dressing => $"At {Fractions(asset.Anchor ?? new Vector2(0.5f, 0.5f))} of the clear area's width and height, on the wall's surface. On stretched axes at the lower end.",
    // Only the threshold of a door is stretched along all axes; the others are strips along an edge.
    EnThmAssetKind.Seam when asset.Stretch == (EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z) => "The lower corner, at the -X end, of the gap below the door. Y = 0 is the middle of the wall.",
    EnThmAssetKind.Seam => "The -X end of the edge that it covers. Y = 0 is the surface on which it lies, Z = 0 is where the two finishes meet.",
    EnThmAssetKind.EntityPart => "The origin of the box's numbers. A part that turns has its axis there.",
    _ => "The origin of the box's numbers.",
  };

  /// <summary>
  /// Says where Y = 0 is.
  /// </summary>
  /// <param name="place">Where the piece stands in the wall.</param>
  /// <param name="offset">How far its hinge lies in front of that, meters; negative for behind.</param>
  /// <returns>Sentence.</returns>
  private static string DepthOf(EnOpeningPlace place, float offset = 0f)
  {
    string distance = offset == 0f ? string.Empty : FormattableString.Invariant($"{MathF.Abs(offset):0.###} m {(offset > 0f ? "in front of" : "behind")} ");
    return place is EnOpeningPlace.Front or EnOpeningPlace.Back ? $"Y = 0 is {distance}the wall's surface, +Y points away from it." : $"Y = 0 is {distance}the middle of the wall.";
  }

  /// <summary>
  /// Finds out how a part is used.
  /// </summary>
  /// <param name="key">Key of the part.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <returns>The first use by key of the opening; null when no opening uses it.</returns>
  private static ThmOpeningComponent? Component(string key, IReadOnlyDictionary<string, ThmAsset> assets) =>
    assets.OrderBy(entry => entry.Key, StringComparer.Ordinal)
      .SelectMany(entry => entry.Value.Components)
      .FirstOrDefault(component => BoundsRules.MayBe(component, key));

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
    if (bounds is { OpenBelow: true }) notes.Add("The sides may reach further down than the box, to the floor.");
    if (asset.Stretch != EnThmAxes.None) notes.Add($"The model is stretched along {asset.Stretch}, so it has to look right at any size.");
    if (asset.Variants.Count > 0) notes.Add($"It has {asset.Variants.Count} further look(s) with other materials on the same model.");
    if (asset.InnerBox is { } inner && inner != asset.Box) notes.Add("What is outside of the inner box may be hidden in a wall or slab.");
    if (asset.Light != null) notes.Add("The light isn't part of the model, and may be outside of it. What glows should look as if the light came from it.");
    if (asset.MaterialSlots.Any(slot => BriefSlotBuilder.IsGlass(asset, slot)))
      notes.Add(asset.Kind == EnThmAssetKind.Opening
        ? "The glass is a flat pane over the clear area, in the middle of the depth: two faces 4 mm apart, without edges. It ends 1 cm inside the boards, and exactly at the end of the clear area where there is no board."
        : "The glass is a flat pane in the middle of the depth: two faces 4 mm apart, without edges. It ends 1 cm inside the bars around it.");
    if (asset.MovingParts.Count > 0) notes.Add("Its moving parts are models of their own: leave their place free, also on the way they take.");
    if (asset.Holds.Count > 0) notes.Add("What it holds is a model of its own with its pivot at the given place: leave room for it, and let the two touch where one carries the other. It is often missing, so the model has to look right without it.");
    if (asset.Kind == EnThmAssetKind.EntityPart) notes.Add("The game moves it. Model it closed, with what gets visible when it opens, and nothing that hits its entity on the way.");
    if (asset.Kind == EnThmAssetKind.Opening) notes.Add("The model is never scaled. Its outer edge has to be solid, or a gap to the wall shows.");
    return notes;
  }
}
