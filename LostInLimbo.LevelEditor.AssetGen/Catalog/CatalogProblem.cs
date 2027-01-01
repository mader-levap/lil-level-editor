namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Something wrong in a catalog.
/// </summary>
/// <param name="File">Name of the file with the entry; the first one's when several entries don't fit together.</param>
/// <param name="Message">What is wrong, with the key of the entry.</param>
public sealed record CatalogProblem(string File, string Message);
