namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A material slot of a model.
/// </summary>
/// <param name="Name">Name; the material in Blender has the same.</param>
/// <param name="Material">Key of the catalog's material; null when the place in the level decides.</param>
/// <param name="Description">What that material looks like; null when nobody wrote it.</param>
/// <param name="Color">Its color as in the catalog, <c>#RRGGBB</c>; null when it has none.</param>
/// <param name="Shared">Id of its shared Stride material; null when it names none.</param>
public sealed record BriefSlot(string Name, string? Material, string? Description, string? Color, string? Shared);
