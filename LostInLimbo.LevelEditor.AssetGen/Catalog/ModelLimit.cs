namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A number that a model should keep to, and why.
/// </summary>
/// <param name="Number">Number, above 0.</param>
/// <param name="Source">Where the catalog says it, for example <c>t.lamp</c> or <c>set for this asset</c>.</param>
public sealed record ModelLimit(int Number, string Source);
