using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A material slot of a model.
/// </summary>
/// <param name="Name">Name; the material in Blender has the same.</param>
/// <param name="Material">Key of the catalog's material; null when the place in the level decides.</param>
/// <param name="Description">What that material looks like; null when nobody wrote it.</param>
/// <param name="Color">Its color as in the catalog, <c>#RRGGBB</c>, or the first one of its color set; null when it has none.</param>
/// <param name="Shared">Id of its shared Stride material; null when it names none.</param>
/// <param name="Wear">How it wears out, by name; null when it names no way, so that it stays new.</param>
/// <param name="Numbers">What the catalog says about it in numbers.</param>
public sealed record BriefSlot(string Name, string? Material, string? Description, string? Color, string? Shared, string? Wear, MaterialNumbers Numbers)
{
  /// <summary>The colors <see cref="Material"/> can have, when it names a color set; otherwise null.</summary>
  public BriefColorSet? ColorSet { get; init; }

  /// <summary>The pictures <see cref="Material"/> can show, when it names a texture set; otherwise null.</summary>
  public BriefTextureSet? TextureSet { get; init; }

  /// <summary>Other materials the slot can have, in the order of the looks.</summary>
  public IReadOnlyList<BriefReplacement> Replacements { get; init; } = [];

  /// <summary>Ids of other models that use <see cref="Material"/> in any of their looks, sorted.</summary>
  public IReadOnlyList<string> OtherModels { get; init; } = [];

  /// <summary>Whether the slot has the finish of the wall the entity touches, and <see cref="Material"/> only without one.</summary>
  public bool TakesWall { get; init; }

  /// <summary>
  /// Whether an image made for this model alone isn't enough: the editor uses the model's own material only where the slot has
  /// <see cref="Material"/>, identical materials aren't made twice, and only a shared one is tinted in a color of a set or shows a picture of one.
  /// </summary>
  public bool NeedsShared => Material == null || TakesWall || ColorSet != null || TextureSet != null || Replacements.Count > 0 || OtherModels.Count > 0;
}
