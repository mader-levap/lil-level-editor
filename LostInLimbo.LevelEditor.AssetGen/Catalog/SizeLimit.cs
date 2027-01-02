using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A size that the color images of a model should have, and why.
/// </summary>
/// <param name="Size">Width and height in pixels, above 0.</param>
/// <param name="Source">Where the catalog says it, for example <c>set for this asset</c>.</param>
public sealed record SizeLimit(ThmPixelSize Size, string Source);
