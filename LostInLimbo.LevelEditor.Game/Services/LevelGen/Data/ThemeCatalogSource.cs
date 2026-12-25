namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// A theme catalog the editor can make levels from: how it is named and where its files are.
/// </summary>
/// <param name="Id">
/// Id of the catalog, as in its files (<c>ThmAssets.Id</c>). Levels keep it, so it must never change. Upper and lower case make no
/// difference.
/// </param>
/// <param name="Name">Name shown to the user.</param>
/// <param name="Folder">Folder of its content, as in <c>Resources/Game/&lt;folder&gt;/Catalog/</c>.</param>
public sealed record ThemeCatalogSource(string Id, string Name, string Folder);
