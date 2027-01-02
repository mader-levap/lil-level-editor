using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Assets.Materials;
using Stride.Assets.Models;
using Stride.Assets.Textures;
using Stride.Core.Assets;
using Stride.Core.Mathematics;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// Reads what the checks need from Stride's files, without any type of Stride.
/// </summary>
public static class AssetReader
{
  /// <summary>
  /// Reads a model asset.
  /// </summary>
  /// <param name="path">Path of the <c>.sdm3d</c>.</param>
  /// <returns>Model asset.</returns>
  /// <exception cref="AssetGenException">The file can't be read.</exception>
  public static ModelAssetInfo ReadModel(string path)
  {
    ModelAsset asset = StrideFiles.Load<ModelAsset>(path).Asset;
    return new ModelAssetInfo(
      asset.Id.ToString(),
      StrideFiles.FullSource(path, asset.Source),
      [.. asset.Materials.Select(slot => slot.Name)],
      [.. asset.Materials.Where(slot => slot.MaterialInstance?.Material == null).Select(slot => slot.Name)],
      asset.ScaleImport == 1f && asset.PivotPosition == Vector3.Zero);
  }

  /// <summary>
  /// Reads a material asset.
  /// </summary>
  /// <param name="path">Path of the <c>.sdmat</c>.</param>
  /// <returns>Material asset.</returns>
  /// <exception cref="AssetGenException">The file can't be read.</exception>
  public static MaterialAssetInfo ReadMaterial(string path)
  {
    MaterialAsset asset = StrideFiles.Load<MaterialAsset>(path).Asset;
    IComputeColor? diffuse = (asset.Attributes.Diffuse as MaterialDiffuseMapFeature)?.DiffuseMap;
    (bool isTintable, bool isTextured) = diffuse switch
    {
      ComputeColor => (true, false),
      ComputeTextureColor => (false, true),
      ComputeBinaryColor { Operator: BinaryOperator.Multiply, LeftChild: ComputeTextureColor, RightChild: ComputeColor } => (true, true),
      ComputeBinaryColor { Operator: BinaryOperator.Multiply, LeftChild: ComputeColor, RightChild: ComputeTextureColor } => (true, true),
      _ when ColorMaps.IsPrint(diffuse) => (true, true),
      // Anything may be in there, so rather ask for texture coordinates than draw smeared textures.
      _ => (false, true),
    };
    MaterialAttributes attributes = asset.Attributes;
    bool isTransparent = attributes.Transparency != null;
    bool hasNormalMap = NormalMaps.HasMap(attributes.Surface), hasOcclusionMap = SurfaceMaps.HasOcclusionMap(attributes.Occlusion);
    bool hasSpecularMap = SurfaceMaps.HasSpecularMap(attributes.Specular), hasMetalMap = SurfaceMaps.HasMetalMap(attributes.Specular);
    bool hasRoughnessMap = SurfaceMaps.HasRoughnessMap(attributes.MicroSurface), hasEmissiveMap = SurfaceMaps.HasEmissiveMap(attributes.Emissive);
    var frost = attributes.Emissive as FrostFeature;
    return new MaterialAssetInfo(
      asset.Id.ToString(), isTintable,
      isTextured || hasNormalMap || hasSpecularMap || hasMetalMap || hasRoughnessMap || hasOcclusionMap || hasEmissiveMap,
      hasNormalMap, hasSpecularMap, hasMetalMap, hasRoughnessMap, hasOcclusionMap, hasEmissiveMap, isTransparent,
      Number((attributes.Transparency as MaterialTransparencyBlendFeature)?.Alpha), frost != null, Number(frost?.Frost),
      SurfaceMaps.OwnGlow(attributes.Emissive), Number((attributes.Specular as MaterialMetalnessMapFeature)?.MetalnessMap), TextureScale.RepeatOf(attributes),
      // What glows is damaged by the same part, transparent or not.
      (isTransparent && attributes.Emissive is not GlowingWearFeature ? (object?)attributes.ClearCoat : attributes.Emissive) == null || NormalMaps.IsMissing(attributes),
      ColorMaps.IsPrint(diffuse));

    static float? Number(IComputeScalar? value) => (value as ComputeFloat)?.Value;
  }

  /// <summary>
  /// Reads a texture asset.
  /// </summary>
  /// <param name="path">Path of the <c>.sdtex</c>.</param>
  /// <returns>Texture asset.</returns>
  /// <exception cref="AssetGenException">The file can't be read.</exception>
  public static TextureAssetInfo ReadTexture(string path)
  {
    TextureAsset asset = StrideFiles.Load<TextureAsset>(path).Asset;
    return new TextureAssetInfo(asset.Id.ToString(), StrideFiles.FullSource(path, asset.Source), NormalMaps.IsRight(asset.Type), SurfaceMaps.IsRight(asset.Type), ColorMaps.IsRightForPrint(asset.Type));
  }

  /// <summary>
  /// Reads the texture asset of an image that the editor draws on surfaces itself.
  /// </summary>
  /// <param name="image">Image.</param>
  /// <returns>Texture asset.</returns>
  /// <exception cref="AssetGenException">The file can't be read.</exception>
  public static SurfaceTextureInfo ReadSurface(SurfaceImage image)
  {
    TextureAsset asset = StrideFiles.Load<TextureAsset>(image.Place.TextureFile).Asset;
    return new SurfaceTextureInfo(asset.Id.ToString(), StrideFiles.FullSource(image.Place.TextureFile, asset.Source), SurfaceTextures.ProblemOf(image.Kind, asset));
  }

  /// <summary>
  /// Reads the texture asset of a picture of a lamp's light.
  /// </summary>
  /// <param name="path">Path of the <c>.sdtex</c>.</param>
  /// <returns>Texture asset.</returns>
  /// <exception cref="AssetGenException">The file can't be read.</exception>
  public static SurfaceTextureInfo ReadLightPicture(string path)
  {
    TextureAsset asset = StrideFiles.Load<TextureAsset>(path).Asset;
    return new SurfaceTextureInfo(asset.Id.ToString(), StrideFiles.FullSource(path, asset.Source), LightTextures.ProblemOf(asset));
  }

  /// <summary>
  /// Reads which assets are always compiled.
  /// </summary>
  /// <param name="path">Path of the <c>.sdpkg</c>.</param>
  /// <returns>Assets, in the order of the file.</returns>
  /// <exception cref="AssetGenException">The file can't be read.</exception>
  public static IReadOnlyList<RootAssetInfo> ReadRootAssets(string path) =>
    [.. StrideFiles.Load<Package>(path).Asset.RootAssets.Select(asset => new RootAssetInfo(asset.Id.ToString(), asset.Location.ToString()))];
}
