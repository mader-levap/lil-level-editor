using System.Collections.Generic;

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

  /// <summary>Box the model has to fill; null when the catalog says none (see <see cref="Notes"/>).</summary>
  public ModelBounds? Bounds { get; init; }

  /// <summary>Where the pivot is, in words.</summary>
  public required string Pivot { get; init; }

  /// <summary>Axes along which the model is stretched, for example <c>X, Z</c>; <c>None</c> for none.</summary>
  public required string Stretch { get; init; }

  /// <summary>Number of triangles that should be enough.</summary>
  public required int TriangleLimit { get; init; }

  /// <summary>Material slots in the order of the catalog.</summary>
  public IReadOnlyList<BriefSlot> Slots { get; init; } = [];

  /// <summary>Places where things stand, and the clear area of an opening.</summary>
  public IReadOnlyList<BriefBox> Boxes { get; init; } = [];

  /// <summary>Further things to know.</summary>
  public IReadOnlyList<string> Notes { get; init; } = [];
}
