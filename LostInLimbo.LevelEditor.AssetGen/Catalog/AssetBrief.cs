using System.Collections.Generic;
using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Everything the catalog says about the model of one asset.
/// </summary>
public sealed record AssetBrief
{
  /// <summary>Key of the asset.</summary>
  public required string Key { get; init; }

  /// <summary>Kind, as in the catalog.</summary>
  public required string Kind { get; init; }

  /// <summary>Logical id of its model; null when the catalog names none.</summary>
  public string? Model { get; init; }

  /// <summary>What it looks like; null when nobody wrote it.</summary>
  public string? Description { get; init; }

  /// <summary>What holds for all assets; null when nobody wrote it.</summary>
  public string? General { get; init; }

  /// <summary>Other assets with the same model, sorted by key. The model has to suit them too.</summary>
  public IReadOnlyList<string> SharedWith { get; init; } = [];

  /// <summary>Tags, as in the catalog. Some hint at the look, for example <c>c.modern</c>.</summary>
  public IReadOnlyList<string> Tags { get; init; } = [];

  /// <summary>What it is mounted on, as in the catalog; null for nothing in particular.</summary>
  public string? Mount { get; init; }

  /// <summary>Sides at which this version needs a wall, for example <c>XMinus, YMinus</c>; null for an asset that needs none.</summary>
  public string? NeedsWalls { get; init; }

  /// <summary>Where those walls are: the side of the box at each, as flat as a wall's surface; empty without them.</summary>
  public IReadOnlyList<BriefBox> Walls { get; init; } = [];

  /// <summary>Sides it may lie on, for example <c>Bottom, XMinus</c>; null when the catalog doesn't say.</summary>
  public string? RestFaces { get; init; }

  /// <summary>How it looks from above, as in the catalog; null when nobody wrote it. A simplified drawing for plans.</summary>
  public string? TopDown { get; init; }

  /// <summary>Corners of the shapes in <see cref="TopDown"/>, meters relative to the pivot; empty without them.</summary>
  public IReadOnlyList<IReadOnlyList<Vector2>> Outlines { get; init; } = [];

  /// <summary>Its light; null when it is no lamp.</summary>
  public BriefLight? Light { get; init; }

  /// <summary>Assets that belong to it but have models of their own, and those it belongs to, in words.</summary>
  public IReadOnlyList<string> Related { get; init; } = [];

  /// <summary>Box the model has to fill; null when the catalog says none (see <see cref="Notes"/>).</summary>
  public ModelBounds? Bounds { get; init; }

  /// <summary>Where the pivot is, in words.</summary>
  public required string Pivot { get; init; }

  /// <summary>Axes along which the model is stretched, for example <c>X, Z</c>; <c>None</c> for none.</summary>
  public required string Stretch { get; init; }

  /// <summary>Number of triangles that should be enough; null when the catalog gives none.</summary>
  public ModelLimit? TriangleLimit { get; init; }

  /// <summary>Longest side its color images should have, in pixels; null when only <see cref="TextureResolution"/> counts.</summary>
  public ModelLimit? TextureSize { get; init; }

  /// <summary>Resolution its textures should have, in pixels per meter; null when the catalog gives none, or there is a <see cref="TextureSize"/>.</summary>
  public ModelLimit? TextureResolution { get; init; }

  /// <summary>Material slots in the order of the catalog.</summary>
  public IReadOnlyList<BriefSlot> Slots { get; init; } = [];

  /// <summary>Places where things stand, the clear area of an opening, the box that stays out of walls, and <see cref="MovingParts"/>.</summary>
  public IReadOnlyList<BriefBox> Boxes { get; init; } = [];

  /// <summary>Where the moving parts are while closed. They are models of their own, but belong into the box of this one.</summary>
  public IReadOnlyList<BriefBox> MovingParts { get; init; } = [];

  /// <summary>Where the pivot of each thing is that the asset holds.</summary>
  public IReadOnlyList<Vector3> Holds { get; init; } = [];

  /// <summary>Further things to know.</summary>
  public IReadOnlyList<string> Notes { get; init; } = [];
}
