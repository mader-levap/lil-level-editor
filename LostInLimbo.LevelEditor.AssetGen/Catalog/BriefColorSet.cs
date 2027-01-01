using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// The colors that a material can have, when it names a color set instead of a color. The level decides which one a thing gets, so the image
/// of the material has to be grey: it is tinted.
/// </summary>
/// <param name="Name">Key of the color set.</param>
/// <param name="Colors">Its colors with their weights, in the order of the catalog; empty when the catalog has no such set.</param>
public sealed record BriefColorSet(string Name, IReadOnlyList<BriefColor> Colors);

/// <summary>
/// One color of a set.
/// </summary>
/// <param name="Color">The color, <c>#RRGGBB</c>.</param>
/// <param name="Weight">How often it is drawn, compared with the others.</param>
public sealed record BriefColor(string Color, float Weight);
