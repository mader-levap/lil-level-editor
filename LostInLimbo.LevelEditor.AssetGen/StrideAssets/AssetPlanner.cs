using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using Stride.Assets.Materials;
using Stride.Assets.Models;
using Stride.Assets.Textures;
using Stride.Core.Assets;
using Stride.Core.Mathematics;
using Stride.Core.Reflection;
using Stride.Core.Serialization;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// Works out which Stride assets have to be created or changed for exported files. It changes as little as possible: ids stay,
/// and so does everything that was set in Game Studio.
/// </summary>
/// <param name="paths">Repository.</param>
public sealed class AssetPlanner(RepoPaths paths)
{
  #region Plan

  /// <summary>
  /// Works out what models need.
  /// </summary>
  /// <param name="models">Models that the catalog names; those without an exported file are left out.</param>
  /// <param name="materials">Shared materials that the catalog names; those without a Stride material are left out.</param>
  /// <returns>Changes; empty when everything is as it should be.</returns>
  /// <exception cref="AssetGenException">A file can't be read.</exception>
  public IReadOnlyList<AssetChange> Plan(IEnumerable<CatalogModel> models, IEnumerable<AssetLocation> materials)
  {
    ArgumentNullException.ThrowIfNull(models);
    ArgumentNullException.ThrowIfNull(materials);

    var changes = new List<AssetChange>();
    var roots = new List<AssetReference>();
    foreach (AssetLocation material in materials)
    {
      if (PlanTexture(material) is { } texture) changes.Add(texture.Change);
      if (File.Exists(paths.AssetFile(material))) roots.Add(new AssetReference(Read<MaterialAsset>(paths.AssetFile(material)).Asset.Id, material.Url));
    }
    foreach (CatalogModel model in models)
    {
      if (!File.Exists(paths.GlbFile(model.Location))) continue;
      (AssetId id, AssetChange? change) = PlanModel(model);
      if (change != null) changes.Add(change);
      roots.Add(new AssetReference(id, model.Location.Url));
    }
    if (PlanRootAssets(roots) is { } package) changes.Add(package);
    return changes;
  }

  /// <summary>
  /// Makes the first version of a shared material: matt, in the color of its texture if it has one, and tintable.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <returns>Changes.</returns>
  /// <exception cref="AssetGenException">The material exists already.</exception>
  public IReadOnlyList<AssetChange> PlanMaterial(AssetLocation material)
  {
    ArgumentNullException.ThrowIfNull(material);
    string file = paths.AssetFile(material);
    if (File.Exists(file)) throw new AssetGenException($"{paths.Show(file)} exists already. Change it in Game Studio.");

    var changes = new List<AssetChange>();
    IComputeColor color = new ComputeColor(Color4.White);
    if (ColorTexture(material, changes) is { } texture)
    {
      var map = new ComputeTextureColor(texture);
      // The tint is on the right side; the editor finds it by the key of the color (see BLENDER-NOTES.md).
      color = new ComputeBinaryColor(map, color, BinaryOperator.Multiply);
    }
    var asset = new MaterialAsset
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(color),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
      },
    };
    changes.Add(new AssetChange(file, "created", StrideFiles.Write(file, asset, null)));
    return changes;
  }

  /// <summary>
  /// Writes changes. Each file is replaced as a whole or not at all.
  /// </summary>
  /// <param name="changes">Changes.</param>
  public static void Apply(IEnumerable<AssetChange> changes)
  {
    ArgumentNullException.ThrowIfNull(changes);
    foreach (AssetChange change in changes)
    {
      Directory.CreateDirectory(Path.GetDirectoryName(change.File)!);
      string temporary = change.File + ".tmp";
      File.WriteAllBytes(temporary, change.Content.ToArray());
      File.Move(temporary, change.File, overwrite: true);
    }
  }

  #endregion

  #region Models

  /// <summary>
  /// Works out what one model needs.
  /// </summary>
  /// <param name="model">Model with an exported file.</param>
  /// <returns>Id of its asset, and the change; null when nothing changes.</returns>
  private (AssetId Id, AssetChange? Change) PlanModel(CatalogModel model)
  {
    string file = paths.AssetFile(model.Location);
    if (!File.Exists(file))
    {
      var created = new ModelAsset { Source = StrideFiles.RelativeSource(file, paths.GlbFile(model.Location)) };
      foreach (BriefSlot slot in model.Main.Slots) created.Materials.Add(NewSlot(model.Location, slot));
      return (created.Id, new AssetChange(file, "created", StrideFiles.Write(file, created, null)));
    }

    AssetLoadResult<ModelAsset> loaded = Read<ModelAsset>(file);
    List<ModelMaterial> slots = loaded.Asset.Materials;
    string[] existing = [.. slots.Select(slot => slot.Name)];
    IReadOnlyList<PlannedSlot> planned = SlotPlan.Arrange(existing, [.. model.Main.Slots.Select(slot => slot.Name)]);
    if (SlotPlan.Describe(existing, planned) is not { } what) return (loaded.Asset.Id, null);

    // Stride gives each slot an id of its own, which belongs to its place in the list and has to move along.
    CollectionItemIdentifiers ids = CollectionItemIdHelper.GetCollectionItemIds(slots);
    ItemId[] existingIds = [.. Enumerable.Range(0, slots.Count).Select(i => ids[i])];
    ModelMaterial[] existingSlots = [.. slots];
    slots.Clear();
    ids.Clear();
    for (int i = 0; i < planned.Count; i++)
    {
      PlannedSlot slot = planned[i];
      ModelMaterial material = slot.Existing is { } index ? existingSlots[index] : NewSlot(model.Location, model.Main.Slots[i]);
      material.Name = slot.Name;
      slots.Add(material);
      ids[i] = slot.Existing is { } old ? existingIds[old] : ItemId.New();
    }
    return (loaded.Asset.Id, new AssetChange(file, what, StrideFiles.Write(file, loaded.Asset, loaded.YamlMetadata)));
  }

  /// <summary>
  /// Makes a slot with the shared material that the catalog names.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="slot">Slot of the catalog.</param>
  /// <returns>Slot; without material when the catalog names none or it doesn't exist yet.</returns>
  private ModelMaterial NewSlot(AssetLocation model, BriefSlot slot)
  {
    var instance = new MaterialInstance();
    if (AssetLocation.IsId(slot.Shared) && new AssetLocation(model.Theme, EnAssetGroup.Materials, slot.Shared!) is { } shared && File.Exists(paths.AssetFile(shared)))
      instance.Material = AttachedReferenceManager.CreateProxyObject<Material>(Read<MaterialAsset>(paths.AssetFile(shared)).Asset.Id, shared.Url);
    return new ModelMaterial { Name = slot.Name, MaterialInstance = instance };
  }

  #endregion

  #region Textures

  /// <summary>
  /// Makes the asset of a material's color image, if there is an image without one.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <returns>Id of the texture and the change; null when there is nothing to do.</returns>
  private (AssetId Id, AssetChange Change)? PlanTexture(AssetLocation material)
  {
    string image = paths.ColorImage(material), file = paths.ColorTextureFile(material);
    if (!File.Exists(image) || File.Exists(file)) return null;
    var asset = new TextureAsset { Source = StrideFiles.RelativeSource(file, image), Type = new ColorTextureType() };
    return (asset.Id, new AssetChange(file, "created", StrideFiles.Write(file, asset, null)));
  }

  /// <summary>
  /// Refers to the color texture of a material, and creates its asset if needed.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <param name="changes">Gets the change if there is one.</param>
  /// <returns>Texture; null when the material has none.</returns>
  private Texture? ColorTexture(AssetLocation material, List<AssetChange> changes)
  {
    AssetId id;
    if (PlanTexture(material) is { } planned)
    {
      changes.Add(planned.Change);
      id = planned.Id;
    }
    else if (File.Exists(paths.ColorTextureFile(material))) id = Read<TextureAsset>(paths.ColorTextureFile(material)).Asset.Id;
    else return null;
    return AttachedReferenceManager.CreateProxyObject<Texture>(id, material.UrlOf(material.Name + RepoPaths.ColorEnding));
  }

  #endregion

  #region Package

  /// <summary>
  /// Adds assets to those that are always compiled.
  /// </summary>
  /// <param name="needed">Assets that have to be there.</param>
  /// <returns>Change; null when all are there.</returns>
  private AssetChange? PlanRootAssets(IReadOnlyList<AssetReference> needed)
  {
    if (needed.Count == 0) return null;
    AssetLoadResult<Package> loaded = Read<Package>(paths.PackageFile);
    RootAssetCollection roots = loaded.Asset.RootAssets;
    AssetReference[] missing = [.. needed.Where(asset => !roots.Contains(asset)).OrderBy(asset => asset.Location.ToString(), StringComparer.Ordinal)];
    if (missing.Length == 0) return null;
    foreach (AssetReference asset in missing)
    {
      // An asset that was moved is still there with its old URL.
      foreach (AssetReference moved in roots.Where(root => root.Id == asset.Id).ToArray()) roots.Remove(moved);
      roots.Add(asset);
    }
    string what = $"added to RootAssets: {string.Join(", ", missing.Select(asset => asset.Location))}";
    return new AssetChange(paths.PackageFile, what, StrideFiles.Write(paths.PackageFile, loaded.Asset, loaded.YamlMetadata));
  }

  #endregion

  /// <summary>
  /// Reads a file, and names it if that fails.
  /// </summary>
  /// <typeparam name="T">Kind of the asset, or the package.</typeparam>
  /// <param name="path">Path.</param>
  /// <returns>Asset.</returns>
  private AssetLoadResult<T> Read<T>(string path)
  {
    try
    {
      return StrideFiles.Load<T>(path);
    }
    catch (AssetGenException exception)
    {
      throw new AssetGenException($"{paths.Show(path)}: {exception.Message}", exception);
    }
  }
}
