using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Works out which box a model has to fill. Most assets say it themselves; the size of an opening follows from its clear area and
/// frame, and that of an opening's part from the openings that use it. The rules are in <c>UNDERTAKING_04.md</c> of the library.
/// </summary>
public static class BoundsRules
{
  /// <summary>Depth of a model that is stretched from one surface of the wall to the other.</summary>
  private const float UnitDepth = 1f;

  /// <summary>Boxes that differ by less, in meters, are the same.</summary>
  private const float SameTolerance = 0.0001f;

  /// <summary>
  /// Box of an asset's model.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">Asset.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <param name="problem">Why there is no box; null when there is one.</param>
  /// <returns>Box; null when the catalog doesn't say it.</returns>
  public static ModelBounds? Find(string key, ThmAsset asset, IReadOnlyDictionary<string, ThmAsset> assets, out string? problem)
  {
    ArgumentNullException.ThrowIfNull(key);
    ArgumentNullException.ThrowIfNull(asset);
    ArgumentNullException.ThrowIfNull(assets);

    problem = null;
    if (asset.Box is { } box) return new ModelBounds(box.Min, box.Max);
    ModelBounds? bounds = asset.Kind switch
    {
      EnThmAssetKind.Opening => OfOpening(asset, out problem),
      EnThmAssetKind.OpeningPart => OfPart(key, asset, assets, out problem),
      _ => null,
    };
    if (bounds == null) problem ??= "The catalog has no box for it. Assets of this kind are drawn in code.";
    return bounds;
  }

  /// <summary>
  /// Clear area of an opening, as deep as its model.
  /// </summary>
  /// <param name="asset">Opening.</param>
  /// <returns>Box relative to the opening's pivot; null when the catalog lacks a size.</returns>
  public static BriefBox? ClearArea(ThmAsset asset)
  {
    ArgumentNullException.ThrowIfNull(asset);
    if (asset is not { Clear: { } clear, Frame: { } frame } || OfOpening(asset, out _) is not { } bounds) return null;
    return new BriefBox(
      "clear area",
      new Vector3(frame.MinU, bounds.Min.Y, frame.MinV),
      new Vector3(frame.MinU + clear.Width, bounds.Max.Y, frame.MinV + clear.Height));
  }

  /// <summary>
  /// An opening's own model: the outline of its frame.
  /// </summary>
  /// <param name="asset">Opening.</param>
  /// <param name="problem">Why there is no box.</param>
  /// <returns>Box; null when the catalog lacks a size.</returns>
  private static ModelBounds? OfOpening(ThmAsset asset, out string? problem)
  {
    problem = null;
    if (asset is { Clear: { } clear, Frame: { } frame, Depth: { } depth })
      return Outline(clear, frame, asset.Place, depth, asset.FrameProtrusion);
    problem = "The catalog lacks its clear size, frame or depth.";
    return null;
  }

  /// <summary>
  /// A part of openings: all that use it have to agree.
  /// </summary>
  /// <param name="key">Key of the part.</param>
  /// <param name="part">Part.</param>
  /// <param name="assets">All assets of the catalog.</param>
  /// <param name="problem">Why there is no box.</param>
  /// <returns>Box; null when it isn't clear.</returns>
  private static ModelBounds? OfPart(string key, ThmAsset part, IReadOnlyDictionary<string, ThmAsset> assets, out string? problem)
  {
    var found = new List<(string Opening, ModelBounds Bounds)>();
    foreach ((string openingKey, ThmAsset opening) in assets.OrderBy(entry => entry.Key, StringComparer.Ordinal))
      foreach (ThmOpeningComponent component in opening.Components)
      {
        if (!MayBe(component, key)) continue;
        if (InOpening(part, component, opening) is { } bounds) found.Add((openingKey, bounds));
      }

    problem = null;
    if (found.Count == 0)
    {
      problem = "It has no box, and no opening that uses it says its size.";
      return null;
    }
    foreach ((string opening, ModelBounds bounds) in found)
    {
      if (IsSame(found[0].Bounds, bounds)) continue;
      problem = $"It has no box, and {found[0].Opening} and {opening} need different sizes.";
      return null;
    }
    return found[0].Bounds;
  }

  /// <summary>
  /// Whether a component of an opening may be drawn with an asset: its own one, or one of its alternatives.
  /// </summary>
  /// <param name="component">Component.</param>
  /// <param name="key">Key of the asset, in any spelling.</param>
  /// <returns>True when it may.</returns>
  public static bool MayBe(ThmOpeningComponent component, string key)
  {
    ArgumentNullException.ThrowIfNull(component);
    return component.GetAssets().Contains(key, StringComparer.OrdinalIgnoreCase);
  }

  /// <summary>
  /// A part without a box, as one opening uses it.
  /// </summary>
  /// <param name="part">Part.</param>
  /// <param name="component">How the opening uses it.</param>
  /// <param name="opening">Opening.</param>
  /// <returns>Box; null when the catalog lacks a size.</returns>
  private static ModelBounds? InOpening(ThmAsset part, ThmOpeningComponent component, ThmAsset opening)
  {
    if (opening is not { Clear: { } clear, Frame: { } frame }) return null;
    float? depth = component.Place == EnOpeningPlace.Through ? UnitDepth : part.Depth;
    if (depth is not { } deep) return null;

    // At the back a piece is turned round, so seen from its own front, left and right swap.
    LilInset seen = component.Place == EnOpeningPlace.Back ? new LilInset(frame.MaxU, frame.MinV, frame.MinU, frame.MaxV) : frame;
    if (component.Anchor is not { } anchor) return Outline(clear, seen, component.Place, deep, opening.FrameProtrusion);

    (float back, float front) = Depth(component.Place, deep, opening.FrameProtrusion);
    var corner = new Vector2(-anchor.X * clear.Width, -anchor.Y * clear.Height);
    return new ModelBounds(new Vector3(corner.X, back, corner.Y), new Vector3(corner.X + clear.Width, front, corner.Y + clear.Height));
  }

  /// <summary>
  /// Outline of a frame: the clear area and the frame around it, with the pivot at the lower corner.
  /// </summary>
  /// <param name="clear">Clear size.</param>
  /// <param name="frame">Width of the frame on each side.</param>
  /// <param name="place">Where it stands in the wall.</param>
  /// <param name="depth">Depth of the model.</param>
  /// <param name="protrusion">How far it stands out of the wall.</param>
  /// <returns>Box.</returns>
  private static ModelBounds Outline(ThmClear clear, LilInset frame, EnOpeningPlace place, float depth, float protrusion)
  {
    (float back, float front) = Depth(place, depth, protrusion);
    // Without a lower edge, the sides go down to the floor: in front of the wall, and through it where no threshold is.
    bool openBelow = frame.MinV == 0f && place is (EnOpeningPlace.Front or EnOpeningPlace.Back or EnOpeningPlace.Through);
    return new ModelBounds(
      new Vector3(0f, back, 0f),
      new Vector3(frame.MinU + clear.Width + frame.MaxU, front, frame.MinV + clear.Height + frame.MaxV),
      openBelow);
  }

  /// <summary>
  /// Where a piece is in depth, relative to its pivot.
  /// </summary>
  /// <param name="place">Where it stands in the wall.</param>
  /// <param name="depth">Its depth.</param>
  /// <param name="protrusion">How far it stands out of the wall.</param>
  /// <returns>Its back and front along Y.</returns>
  private static (float Back, float Front) Depth(EnOpeningPlace place, float depth, float protrusion) =>
    // In the middle, 0 is the middle of the wall; at the front and back it is the wall's surface.
    place is EnOpeningPlace.Front or EnOpeningPlace.Back ? (protrusion - depth, protrusion) : (-depth / 2f, depth / 2f);

  /// <summary>
  /// Whether two boxes are the same.
  /// </summary>
  /// <param name="first">First box.</param>
  /// <param name="second">Second box.</param>
  /// <returns>True when they are.</returns>
  public static bool IsSame(ModelBounds? first, ModelBounds? second)
  {
    if (first == null || second == null) return first == second;
    return first.OpenBelow == second.OpenBelow
      && Vector3.Distance(first.Min, second.Min) < SameTolerance
      && Vector3.Distance(first.Max, second.Max) < SameTolerance;
  }
}
