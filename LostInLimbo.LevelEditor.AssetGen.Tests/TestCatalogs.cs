using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.AssetGen.Tests;

/// <summary>
/// Small catalogs for tests.
/// </summary>
internal static class TestCatalogs
{
  /// <summary>Folder of the theme.</summary>
  public const string Theme = "Test";

  /// <summary>Key of the chair.</summary>
  public const string Chair = "test.chair";

  /// <summary>Id of the chair's model.</summary>
  public const string ChairModel = "props/chair";

  /// <summary>Id of the chair's shared material.</summary>
  public const string Wood = "wood/plain";

  /// <summary>
  /// A chair, 0.5 m wide and deep and 1 m high, with a model and the given slots.
  /// </summary>
  /// <param name="slots">Names of the slots; all have the material <c>test.wood</c>.</param>
  /// <returns>Asset.</returns>
  public static ThmAsset ChairAsset(params string[] slots) => new()
  {
    Kind = EnThmAssetKind.Entity,
    Box = new(new Vector3(-0.25f, -0.25f, 0f), new Vector3(0.25f, 0.25f, 1f)),
    Model = ChairModel,
    MaterialSlots = [.. slots.Select(slot => new ThmMaterialSlot { Slot = slot, From = EnThmMaterialSource.Fixed, Material = "test.wood" })],
  };

  /// <summary>
  /// Gives the material <c>test.wood</c> further parameters.
  /// </summary>
  /// <param name="data">Data.</param>
  /// <param name="parameters">Names and values.</param>
  /// <returns>Changed data.</returns>
  public static ThmAssets With(this ThmAssets data, params (string Name, string Value)[] parameters)
  {
    ThmMaterial wood = data.Materials["test.wood"];
    var all = new Dictionary<string, string>(wood.Params);
    foreach ((string name, string value) in parameters) all[name] = value;
    return data with { Materials = new Dictionary<string, ThmMaterial>(data.Materials) { ["test.wood"] = wood with { Params = all } } };
  }

  /// <summary>
  /// Data with the material <c>test.wood</c>.
  /// </summary>
  /// <param name="shared">Id of its shared material; null for none.</param>
  /// <param name="assets">Assets by key.</param>
  /// <returns>Data.</returns>
  public static ThmAssets Data(string? shared, params (string Key, ThmAsset Asset)[] assets) => new()
  {
    Id = "test",
    Description = "Everything is simple.",
    Materials = new Dictionary<string, ThmMaterial>
    {
      ["test.wood"] = new()
      {
        Description = "Plain wood.",
        Params = shared == null
          ? new Dictionary<string, string> { ["color"] = "#5A3C23" }
          : new Dictionary<string, string> { ["color"] = "#5A3C23", [AssetCatalog.SharedMaterialParameter] = shared },
      },
    },
    Assets = assets.ToDictionary(asset => asset.Key, asset => asset.Asset),
  };

  /// <summary>
  /// Catalog with the given assets.
  /// </summary>
  /// <param name="assets">Assets by key.</param>
  /// <returns>Catalog.</returns>
  public static AssetCatalog Of(params (string Key, ThmAsset Asset)[] assets) => new(Theme, Data(null, assets));
}
