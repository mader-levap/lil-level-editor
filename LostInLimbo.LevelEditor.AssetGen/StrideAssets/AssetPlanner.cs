using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Assets.Materials;
using Stride.Assets.Models;
using Stride.Assets.Textures;
using Stride.Core.Assets;
using Stride.Core.IO;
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
  /// <param name="materials">Shared materials that the catalog names, with what it says about them in numbers; those without a Stride material are left out.</param>
  /// <returns>Changes; empty when everything is as it should be.</returns>
  /// <exception cref="AssetGenException">A file can't be read.</exception>
  public IReadOnlyList<AssetChange> Plan(IEnumerable<CatalogModel> models, IEnumerable<(AssetLocation Location, MaterialNumbers Numbers)> materials)
  {
    ArgumentNullException.ThrowIfNull(models);
    ArgumentNullException.ThrowIfNull(materials);

    var changes = new List<AssetChange>();
    var roots = new List<AssetReference>();
    foreach ((AssetLocation material, MaterialNumbers numbers) in materials)
    {
      if (File.Exists(paths.AssetFile(material))) roots.Add(new AssetReference(CompleteMaterial(paths.SharedMaterial(material), numbers, changes), material.Url));
    }
    foreach (CatalogModel model in models)
    {
      if (!File.Exists(paths.GlbFile(model.Location))) continue;
      // Its own materials are compiled along with it, because it refers to them.
      roots.Add(new AssetReference(PlanModel(model, changes), model.Location.Url));
      // Nothing refers to the pictures of its light: the editor loads them by name.
      foreach (ImagePlace picture in model.LightPictures.Select(picture => paths.LightPicture(model.Location, picture.Look)).Where(picture => File.Exists(picture.File)))
        roots.Add(new AssetReference(PlanLoose(picture, LightTextures.Create, changes), picture.Url));
    }
    if (PlanRootAssets(roots) is { } package) changes.Add(package);
    return changes;
  }

  /// <summary>
  /// Makes the first version of a shared material: rather matt, not metal, with the images that are there for it, tintable, and able to
  /// be damaged unless it glows with an image. Frosted glass blurs what is behind it.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <param name="numbers">What the catalog says about it in numbers.</param>
  /// <returns>Changes.</returns>
  /// <exception cref="AssetGenException">The material exists already.</exception>
  public IReadOnlyList<AssetChange> PlanMaterial(AssetLocation material, MaterialNumbers numbers)
  {
    ArgumentNullException.ThrowIfNull(material);
    ArgumentNullException.ThrowIfNull(numbers);
    MaterialPlace place = paths.SharedMaterial(material);
    if (File.Exists(place.AssetFile)) throw new AssetGenException($"{paths.Show(place.AssetFile)} exists already. Change it in Game Studio.");

    var changes = new List<AssetChange>();
    CreateMaterial(place, numbers, changes);
    return changes;
  }

  /// <summary>
  /// Works out what the images need that the editor draws on surfaces itself: patterns and wear sets of all themes. Nothing refers to
  /// their textures, so all are always compiled.
  /// </summary>
  /// <returns>Changes; empty when everything is as it should be.</returns>
  /// <exception cref="AssetGenException">A file can't be read.</exception>
  public IReadOnlyList<AssetChange> PlanSurfaces()
  {
    var changes = new List<AssetChange>();
    var roots = new List<AssetReference>();
    foreach (SurfaceImage image in paths.SurfaceImages())
      roots.Add(new AssetReference(PlanLoose(image.Place, source => SurfaceTextures.Create(image.Kind, source), changes), image.Place.Url));
    if (PlanRootAssets(roots) is { } package) changes.Add(package);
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
  /// <param name="changes">Gets the changes, if there are any.</param>
  /// <returns>Id of its asset.</returns>
  private AssetId PlanModel(CatalogModel model, List<AssetChange> changes)
  {
    string file = paths.AssetFile(model.Location);
    (string Name, Material? Material, bool CastsShadow)[] wanted =
      [.. model.Main.Slots.Select(slot => (slot.Name, MaterialOf(model.Location, slot, changes), !slot.Numbers.IsTransparent))];
    if (!File.Exists(file))
    {
      var created = new ModelAsset { Source = StrideFiles.RelativeSource(file, paths.GlbFile(model.Location)) };
      foreach ((string name, Material? material, bool castsShadow) in wanted) created.Materials.Add(NewSlot(name, material, castsShadow));
      changes.Add(new AssetChange(file, "created", StrideFiles.Write(file, created, null)));
      return created.Id;
    }

    AssetLoadResult<ModelAsset> loaded = Read<ModelAsset>(file);
    List<ModelMaterial> slots = loaded.Asset.Materials;
    string[] existing = [.. slots.Select(slot => slot.Name)];
    IReadOnlyList<PlannedSlot> planned = SlotPlan.Arrange(existing, [.. model.Main.Slots.Select(slot => slot.Name)]);
    var what = new List<string>();
    if (SlotPlan.Describe(existing, planned) is { } arranged) what.Add(arranged);
    // A slot without a material would only be white. One that has a material keeps it: it may have been set in Game Studio.
    for (int i = 0; i < planned.Count; i++)
      if (planned[i].Existing is { } index && slots[index].MaterialInstance?.Material == null && wanted[i].Material is { } material)
      {
        MaterialInstance instance = slots[index].MaterialInstance ??= new MaterialInstance();
        instance.Material = material;
        instance.IsShadowCaster &= wanted[i].CastsShadow;
        what.Add($"slot \"{planned[i].Name}\" gets {AttachedReferenceManager.GetUrl(material)}");
      }
    if (what.Count == 0) return loaded.Asset.Id;

    // Stride gives each slot an id of its own, which belongs to its place in the list and has to move along.
    CollectionItemIdentifiers ids = CollectionItemIdHelper.GetCollectionItemIds(slots);
    ItemId[] existingIds = [.. Enumerable.Range(0, slots.Count).Select(i => ids[i])];
    ModelMaterial[] existingSlots = [.. slots];
    slots.Clear();
    ids.Clear();
    for (int i = 0; i < planned.Count; i++)
    {
      PlannedSlot slot = planned[i];
      ModelMaterial entry = slot.Existing is { } index ? existingSlots[index] : NewSlot(slot.Name, wanted[i].Material, wanted[i].CastsShadow);
      entry.Name = slot.Name;
      slots.Add(entry);
      ids[i] = slot.Existing is { } old ? existingIds[old] : ItemId.New();
    }
    changes.Add(new AssetChange(file, string.Join(", ", what), StrideFiles.Write(file, loaded.Asset, loaded.YamlMetadata)));
    return loaded.Asset.Id;
  }

  /// <summary>
  /// Makes a slot.
  /// </summary>
  /// <param name="name">Name.</param>
  /// <param name="material">Its material; null for none.</param>
  /// <param name="castsShadow">Whether it casts shadows. Glass doesn't, unless the catalog tells the editor otherwise (<c>castsShadow</c>).</param>
  /// <returns>Slot.</returns>
  private static ModelMaterial NewSlot(string name, Material? material, bool castsShadow) =>
    new() { Name = name, MaterialInstance = new MaterialInstance { Material = material, IsShadowCaster = castsShadow } };

  #endregion

  #region Materials

  /// <summary>
  /// Refers to the material that a slot gets: the shared one that the catalog names, otherwise the model's own. The model's own is
  /// created if there is an image for it.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="slot">Slot of the catalog.</param>
  /// <param name="changes">Gets the changes, if there are any.</param>
  /// <returns>Material; null when there is none.</returns>
  private Material? MaterialOf(AssetLocation model, BriefSlot slot, List<AssetChange> changes)
  {
    if (paths.MaterialOf(model, slot.Name, slot.Shared) is not { } place) return null;
    AssetId id;
    if (File.Exists(place.AssetFile))
    {
      // Shared materials are completed on their own, and only once.
      id = place.IsShared ? Read<MaterialAsset>(place.AssetFile).Asset.Id : CompleteMaterial(place, slot.Numbers, changes);
    }
    else if (!place.IsShared && place.Images.Any(image => File.Exists(image.File))) id = CreateMaterial(place, slot.Numbers, changes);
    else return null;
    return AttachedReferenceManager.CreateProxyObject<Material>(id, place.Url);
  }

  /// <summary>
  /// Makes the first version of a material.
  /// </summary>
  /// <param name="place">Its files.</param>
  /// <param name="numbers">What the catalog says about it in numbers.</param>
  /// <param name="changes">Gets the changes.</param>
  /// <returns>Id of the material.</returns>
  private AssetId CreateMaterial(MaterialPlace place, MaterialNumbers numbers, List<AssetChange> changes)
  {
    IComputeColor color = new ComputeColor(Color4.White);
    Texture? texture = TextureOf(place.Color, new ColorTextureType(), changes);
    if (texture != null)
    {
      var map = new ComputeTextureColor(texture);
      // The tint is on the right side; the editor finds it by the key of the color (see BLENDER-NOTES.md).
      color = new ComputeBinaryColor(map, color, BinaryOperator.Multiply);
    }
    IMaterialSpecularFeature reflection = ReflectionOf(place, numbers, changes);
    IMaterialEmissiveFeature? ownGlow = OwnGlowOf(place, texture, numbers);
    var asset = new MaterialAsset
    {
      Attributes = new MaterialAttributes
      {
        Surface = NormalMapOf(place, changes),
        Diffuse = new MaterialDiffuseMapFeature(color),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        MicroSurface = MicroSurfaceOf(place, numbers.Roughness, changes),
        Specular = reflection,
        SpecularModel = SurfaceMaps.CreateSpecularModel(reflection),
        Occlusion = OcclusionOf(place, changes),
        Emissive = ownGlow ?? GlowOf(place, changes) ?? (numbers.IsTransparent ? FrostOf(numbers) : WearOf(place)),
        Transparency = numbers.Opacity is { } opacity ? SurfaceMaps.CreateTransparency(opacity) : null,
        ClearCoat = numbers.IsTransparent && ownGlow == null ? GlassWearOf(place) : null,
      },
    };
    if (NormalMaps.IsMissing(asset.Attributes)) asset.Attributes.Surface = NormalMaps.CreateFlat();
    TextureScale.Set(asset.Attributes, numbers.Repeat);
    changes.Add(new AssetChange(place.AssetFile, "created", StrideFiles.Write(place.AssetFile, asset, null)));
    return asset.Id;
  }

  /// <summary>
  /// Adds what an existing material lacks: textures of its images, its maps, that it can be damaged, if it is shared,
  /// and the size of its images and that glass blurs what is behind it, if the catalog says so.
  /// What was set in Game Studio stays; only numbers for metalness and roughness give way to a map.
  /// </summary>
  /// <param name="place">Its files.</param>
  /// <param name="numbers">What the catalog says about it in numbers.</param>
  /// <param name="changes">Gets the changes, if there are any.</param>
  /// <returns>Id of the material.</returns>
  private AssetId CompleteMaterial(MaterialPlace place, MaterialNumbers numbers, List<AssetChange> changes)
  {
    AssetLoadResult<MaterialAsset> loaded = Read<MaterialAsset>(place.AssetFile);
    Texture? color = TextureOf(place.Color, new ColorTextureType(), changes);
    MaterialAttributes attributes = loaded.Asset.Attributes;
    var added = new List<string>();
    if (NormalMapOf(place, changes) is { } normalMap && !NormalMaps.HasMap(attributes.Surface))
    {
      attributes.Surface = normalMap;
      added.Add(place.Normal.Url);
    }
    IMaterialSpecularFeature reflection = ReflectionOf(place, numbers, changes);
    bool hasMetalMap = SurfaceMaps.HasMetalMap(reflection);
    if ((hasMetalMap || SurfaceMaps.HasSpecularMap(reflection)) && attributes.Specular is null or MaterialMetalnessMapFeature { MetalnessMap: null or ComputeFloat })
    {
      attributes.Specular = reflection;
      added.Add(hasMetalMap ? place.Metal.Url : place.Specular.Url);
    }
    IMaterialMicroSurfaceFeature microSurface = MicroSurfaceOf(place, null, changes);
    if (SurfaceMaps.HasRoughnessMap(microSurface) && attributes.MicroSurface is null or MaterialGlossinessMapFeature { GlossinessMap: null or ComputeFloat })
    {
      attributes.MicroSurface = microSurface;
      added.Add(place.Roughness.Url);
    }
    if (added.Contains(place.Metal.Url) || added.Contains(place.Specular.Url) || added.Contains(place.Roughness.Url))
    {
      // Nothing reflects without all three.
      attributes.Specular ??= reflection;
      attributes.SpecularModel ??= SurfaceMaps.CreateSpecularModel(attributes.Specular);
      attributes.MicroSurface ??= microSurface;
    }
    if (OcclusionOf(place, changes) is { } occlusion && attributes.Occlusion == null)
    {
      attributes.Occlusion = occlusion;
      added.Add(place.Occlusion.Url);
    }
    if (OwnGlowOf(place, color, numbers) is { } ownGlow && attributes.Emissive is null or WearFeature)
    {
      attributes.Emissive = ownGlow;
      // What glows does the damage as well, so glass would be damaged twice.
      if (attributes.ClearCoat is GlassWearFeature) attributes.ClearCoat = null;
      added.Add(MaterialNumbers.GlowParameter);
    }
    if (GlowOf(place, changes) is { } glow && attributes.Emissive is null or WearFeature)
    {
      attributes.Emissive = glow;
      added.Add(place.Emissive.Url);
    }
    if (attributes.Emissive == null && attributes.Transparency == null && WearOf(place) is { } wear)
    {
      attributes.Emissive = wear;
      added.Add("wear and corruption");
    }
    if (attributes.ClearCoat == null && attributes.Transparency != null && attributes.Emissive is not GlowingWearFeature && GlassWearOf(place) is { } glassWear)
    {
      attributes.ClearCoat = glassWear;
      added.Add("wear");
    }
    if (attributes.Emissive == null && attributes.Transparency != null && FrostOf(numbers) is { } frost)
    {
      attributes.Emissive = frost;
      added.Add(MaterialNumbers.FrostParameter);
    }
    if (NormalMaps.IsMissing(attributes))
    {
      attributes.Surface = NormalMaps.CreateFlat();
      added.Add("the relief that wear needs");
    }
    if (TextureScale.Set(attributes, numbers.Repeat)) added.Add(MaterialNumbers.RepeatParameter);
    if (added.Count > 0)
      changes.Add(new AssetChange(place.AssetFile, $"gets {string.Join(", ", added)}", StrideFiles.Write(place.AssetFile, loaded.Asset, loaded.YamlMetadata)));
    return loaded.Asset.Id;
  }

  /// <summary>
  /// Makes the part of a material that has the normal map.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="changes">Gets the change if the texture has to be created.</param>
  /// <returns>Part; null when there is no normal map.</returns>
  private MaterialNormalMapFeature? NormalMapOf(MaterialPlace place, List<AssetChange> changes) =>
    TextureOf(place.Normal, NormalMaps.CreateType(), changes) is { } texture ? new MaterialNormalMapFeature(new ComputeTextureColor(texture)) : null;

  /// <summary>
  /// Makes the part of a material that says how it reflects.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="numbers">What the catalog says about it in numbers.</param>
  /// <param name="changes">Gets the changes if textures have to be created.</param>
  /// <returns>Part.</returns>
  private IMaterialSpecularFeature ReflectionOf(MaterialPlace place, MaterialNumbers numbers, List<AssetChange> changes) =>
    SurfaceMaps.CreateReflection(TextureOf(place.Specular, SurfaceMaps.CreateType(), changes), TextureOf(place.Metal, SurfaceMaps.CreateType(), changes), numbers.Metal);

  /// <summary>
  /// Makes the part of a material that says how rough it is.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="number">Roughness without an image; null when the catalog has none.</param>
  /// <param name="changes">Gets the change if the texture has to be created.</param>
  /// <returns>Part.</returns>
  private IMaterialMicroSurfaceFeature MicroSurfaceOf(MaterialPlace place, float? number, List<AssetChange> changes) =>
    SurfaceMaps.CreateMicroSurface(TextureOf(place.Roughness, SurfaceMaps.CreateType(), changes), number);

  /// <summary>
  /// Makes the part of a material that has the occlusion map.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="changes">Gets the change if the texture has to be created.</param>
  /// <returns>Part; null when there is no occlusion map.</returns>
  private IMaterialOcclusionFeature? OcclusionOf(MaterialPlace place, List<AssetChange> changes) =>
    TextureOf(place.Occlusion, SurfaceMaps.CreateType(), changes) is { } texture ? SurfaceMaps.CreateOcclusion(texture) : null;

  /// <summary>
  /// Makes the part of a material that lets it glow in its own color, as the catalog says. A shared one can be damaged all the same.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="color">Texture of its color; null for none.</param>
  /// <param name="numbers">What the catalog says about it in numbers.</param>
  /// <returns>Part; null when the catalog wants no glow.</returns>
  private static IMaterialEmissiveFeature? OwnGlowOf(MaterialPlace place, Texture? color, MaterialNumbers numbers) =>
    numbers.Glow is { } glow ? SurfaceMaps.CreateOwnGlow(color, glow, canWear: place.IsShared) : null;

  /// <summary>
  /// Makes the part of a material that lets it glow with an image made for that.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <param name="changes">Gets the change if the texture has to be created.</param>
  /// <returns>Part; null when there is no emissive map.</returns>
  private IMaterialEmissiveFeature? GlowOf(MaterialPlace place, List<AssetChange> changes) =>
    TextureOf(place.Emissive, new ColorTextureType(), changes) is { } texture ? SurfaceMaps.CreateGlow(texture) : null;

  /// <summary>
  /// Makes the part of a material that lets the editor damage it. It takes the place of the glow, so a material has only one of them.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <returns>Part; null for the material of a single model: its images are laid out for that model, and damage needs coordinates in meters.</returns>
  private static WearFeature? WearOf(MaterialPlace place) => place.IsShared ? new WearFeature() : null;

  /// <summary>
  /// Makes the part of a transparent material that lets it get dirty and scratched. It takes the place of a clear coat. One that glows in
  /// its own color doesn't need it: <see cref="OwnGlowOf"/> does its damage.
  /// </summary>
  /// <param name="place">Files of the material.</param>
  /// <returns>Part; null for the material of a single model, as in <see cref="WearOf"/>.</returns>
  private static GlassWearFeature? GlassWearOf(MaterialPlace place) => place.IsShared ? new GlassWearFeature() : null;

  /// <summary>
  /// Makes the part of a transparent material that blurs what is behind it. It takes the place of the glow, too.
  /// </summary>
  /// <param name="numbers">What the catalog says about it in numbers.</param>
  /// <returns>Part; null when the catalog wants no blur.</returns>
  private static FrostFeature? FrostOf(MaterialNumbers numbers) => numbers.Frost is { } frost ? new FrostFeature { Frost = new ComputeFloat(frost) } : null;

  #endregion

  #region Textures

  /// <summary>
  /// Makes the asset of an image, if there is an image without one.
  /// </summary>
  /// <param name="image">Image.</param>
  /// <param name="type">What it is for.</param>
  /// <returns>Id of the texture and the change; null when there is nothing to do.</returns>
  private static (AssetId Id, AssetChange Change)? PlanTexture(ImagePlace image, ITextureType type)
  {
    if (!File.Exists(image.File) || File.Exists(image.TextureFile)) return null;
    var asset = new TextureAsset { Source = StrideFiles.RelativeSource(image.TextureFile, image.File), Type = type };
    return (asset.Id, new AssetChange(image.TextureFile, "created", StrideFiles.Write(image.TextureFile, asset, null)));
  }

  /// <summary>
  /// Makes the asset of an image that no other asset refers to, if it has none.
  /// </summary>
  /// <param name="image">Image, which exists.</param>
  /// <param name="create">Makes the asset for the path of the image.</param>
  /// <param name="changes">Gets the change if there is one.</param>
  /// <returns>Id of the texture.</returns>
  private AssetId PlanLoose(ImagePlace image, Func<UFile, TextureAsset> create, List<AssetChange> changes)
  {
    string file = image.TextureFile;
    if (File.Exists(file)) return Read<TextureAsset>(file).Asset.Id;
    TextureAsset asset = create(StrideFiles.RelativeSource(file, image.File));
    changes.Add(new AssetChange(file, "created", StrideFiles.Write(file, asset, null)));
    return asset.Id;
  }

  /// <summary>
  /// Refers to the texture of an image, and creates its asset if needed.
  /// </summary>
  /// <param name="image">Image.</param>
  /// <param name="type">What it is for.</param>
  /// <param name="changes">Gets the change if there is one.</param>
  /// <returns>Texture; null when there is none.</returns>
  private Texture? TextureOf(ImagePlace image, ITextureType type, List<AssetChange> changes)
  {
    AssetId id;
    if (PlanTexture(image, type) is { } planned)
    {
      changes.Add(planned.Change);
      id = planned.Id;
    }
    else if (File.Exists(image.TextureFile)) id = Read<TextureAsset>(image.TextureFile).Asset.Id;
    else return null;
    return AttachedReferenceManager.CreateProxyObject<Texture>(id, image.Url);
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
