using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A material slot of a model.
/// </summary>
/// <param name="Name">Name; the material in Blender has the same.</param>
/// <param name="Material">Key of the catalog's material; null when the place in the level decides.</param>
/// <param name="Description">What that material looks like; null when nobody wrote it.</param>
/// <param name="Color">Its color as in the catalog, <c>#RRGGBB</c>; null when it has none.</param>
/// <param name="Shared">Id of its shared Stride material; null when it names none.</param>
/// <param name="Wear">How it wears out, by name; null when it names no way, so that it stays new.</param>
/// <param name="Numbers">Its opacity and roughness, as far as the catalog has them.</param>
public sealed record BriefSlot(string Name, string? Material, string? Description, string? Color, string? Shared, string? Wear, MaterialNumbers Numbers)
{
  /// <summary>Other materials the slot can have, in the order of the looks.</summary>
  public IReadOnlyList<BriefReplacement> Replacements { get; init; } = [];

  /// <summary>Ids of other models that use <see cref="Material"/> in any of their looks, sorted.</summary>
  public IReadOnlyList<string> OtherModels { get; init; } = [];

  /// <summary>
  /// Whether an image made for this model alone isn't enough: the editor uses the model's own material only where the slot has
  /// <see cref="Material"/>, and identical materials aren't made twice.
  /// </summary>
  public bool NeedsShared => Material == null || Replacements.Count > 0 || OtherModels.Count > 0;
}
