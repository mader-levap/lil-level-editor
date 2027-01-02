using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Another material that a slot has in some looks, or in another asset with the same model.
/// </summary>
/// <param name="Material">Key of the catalog's material.</param>
/// <param name="UsedBy">
/// Looks of the asset, such as <c>look c.old</c>, or, only if none has it, other assets, such as <c>asset home.door.interior</c>;
/// at least one.
/// </param>
/// <param name="Description">What the material looks like; null when nobody wrote it.</param>
/// <param name="Color">Its color as in the catalog, <c>#RRGGBB</c>, or the first one of its color set; null when it has none.</param>
/// <param name="Shared">Id of its shared Stride material; null when it names none.</param>
/// <param name="Wear">How it wears out, by name; null when it names no way, so that it stays new.</param>
/// <param name="Numbers">What the catalog says about it in numbers.</param>
public sealed record BriefReplacement(string Material, IReadOnlyList<string> UsedBy, string? Description, string? Color, string? Shared, string? Wear,
                                      MaterialNumbers Numbers)
{
  /// <summary>The colors it can have, when it names a color set; otherwise null.</summary>
  public BriefColorSet? ColorSet { get; init; }

  /// <summary>The pictures it can show, when it names a texture set; otherwise null.</summary>
  public BriefTextureSet? TextureSet { get; init; }
}
