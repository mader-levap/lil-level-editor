using LostInLimbo.LevelGen.Api.Map;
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

  /// <summary>Key of the lamp.</summary>
  public const string Lamp = "test.lamp";

  /// <summary>Id of the lamp's model.</summary>
  public const string LampModel = "props/lamp";

  /// <summary>Where the lamp's light is.</summary>
  public static Vector3 LampLight { get; } = new(0f, 0f, 0.5f);

  /// <summary>
  /// Data with a lamp as large as the chair, which has a shade of cloth, a wire that casts a shadow, a bulb and a holder. Its variant has a
  /// shade with the shared material <c>cloth/flowers</c>.
  /// </summary>
  /// <param name="lamp">Another lamp in its place; null for this one.</param>
  /// <returns>Data.</returns>
  public static ThmAssets LampData(ThmAsset? lamp = null)
  {
    ThmAssets data = Data(null, (Lamp, lamp ?? ChairAsset() with
    {
      Model = LampModel,
      MaterialSlots = [Slot("shade", "test.cloth"), Slot("wire", "test.wire"), Slot("bulb", "test.bulb"), Slot("holder", "test.wood")],
      Variants = [new() { Tags = ["c.old"], Materials = new Dictionary<string, string> { ["shade"] = "test.flowers" } }],
      Light = new() { Kind = EnThmLightKind.Point, Color = "#FFFFFF", Intensity = 1f, Range = 5f, Offset = LampLight },
    }));
    return data with
    {
      Materials = new Dictionary<string, ThmMaterial>(data.Materials)
      {
        ["test.cloth"] = Of(("color", "#DDBF8C"), (MaterialLight.ThroughParameter, "0.25"), (MaterialLight.BlurParameter, "5")),
        ["test.flowers"] = Of(("color", "#E39A55"), (AssetCatalog.SharedMaterialParameter, "cloth/flowers"), (MaterialLight.ThroughParameter, "0.25"), (MaterialLight.BlurParameter, "2")),
        ["test.wire"] = Of(("color", "#FFFFFF"), (MaterialLight.CastsShadowParameter, "true")),
        ["test.bulb"] = Of(("color", "#FFFFFF"), (MaterialLight.ThroughParameter, "1")),
      },
    };

    static ThmMaterialSlot Slot(string slot, string material) => new() { Slot = slot, From = EnThmMaterialSource.Fixed, Material = material };
    static ThmMaterial Of(params (string Name, string Value)[] parameters) => new() { Params = parameters.ToDictionary(entry => entry.Name, entry => entry.Value) };
  }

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
  /// Gives a material a color set, <c>test.set</c>, with the colors <c>#102030</c> and, three times as often, <c>#405060</c>.
  /// </summary>
  /// <param name="data">Data.</param>
  /// <param name="material">Key of the material.</param>
  /// <returns>Changed data.</returns>
  public static ThmAssets WithColorSet(this ThmAssets data, string material)
  {
    var parameters = new Dictionary<string, string>(data.Materials[material].Params) { ["color"] = "TEST.set" };
    return data with
    {
      ColorSets = new Dictionary<string, IReadOnlyList<ThmColor>> { ["test.set"] = [new ThmColor { Color = "#102030" }, new ThmColor { Color = "#405060", Weight = 3f }] },
      Materials = new Dictionary<string, ThmMaterial>(data.Materials) { [material] = data.Materials[material] with { Params = parameters } },
    };
  }

  /// <summary>
  /// Gives a material a texture set, <c>test.label</c>, with two pictures of 0.5 x 0.25 m in an image of 256 x 128 pixels.
  /// </summary>
  /// <param name="data">Data.</param>
  /// <param name="material">Key of the material.</param>
  /// <param name="second">Place of the second picture; null for one beside the first.</param>
  /// <returns>Changed data.</returns>
  public static ThmAssets WithTextureSet(this ThmAssets data, string material, ThmPixelRect? second = null)
  {
    var parameters = new Dictionary<string, string>(data.Materials[material].Params) { ["textureSet"] = "TEST.label" };
    return data with
    {
      TextureSets = new Dictionary<string, ThmTextureSet>
      {
        ["test.label"] = new()
        {
          Image = new ThmPixelSize(256, 128), Size = new Vector2(0.5f, 0.25f),
          Textures = [new ThmTexture { Rect = new ThmPixelRect(0, 0, 100, 50), Description = "Lemon" }, new ThmTexture { Rect = second ?? new ThmPixelRect(128, 0, 100, 50), Weight = 3f }],
        },
      },
      Materials = new Dictionary<string, ThmMaterial>(data.Materials) { [material] = data.Materials[material] with { Params = parameters } },
    };
  }

  /// <summary>
  /// Gives the material <c>test.wood</c> a wear set, <c>bark</c>, whose images have 16 x 16 pixels.
  /// </summary>
  /// <param name="data">Data.</param>
  /// <param name="wear">What the material names, when it isn't that set.</param>
  /// <returns>Changed data.</returns>
  public static ThmAssets WithWear(this ThmAssets data, string wear = "bark") => data.With((MaterialWearSets.WearParameter, wear)) with
  {
    WearSets = new Dictionary<string, ThmWearSet> { ["bark"] = new() { TextureSize = 16, Repeat = 1f, Loss = new ThmWearLoss { Color = "#102030" } } },
  };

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
