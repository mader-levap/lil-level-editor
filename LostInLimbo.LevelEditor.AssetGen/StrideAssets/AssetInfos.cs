using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// What the checks need to know about a Stride model asset.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="Source">Full path of the model file; null when there is none.</param>
/// <param name="Slots">Names of the slots, in order.</param>
/// <param name="EmptySlots">Names of the slots without a material.</param>
/// <param name="KeepsSize">Whether the model is imported as it is, neither scaled nor moved.</param>
public sealed record ModelAssetInfo(string Id, string? Source, IReadOnlyList<string> Slots, IReadOnlyList<string> EmptySlots, bool KeepsSize);

/// <summary>
/// What the checks need to know about a Stride material asset.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="IsTintable">Whether its diffuse color is a plain color, a texture times a color or a print over a color, so that the editor can tint it.</param>
/// <param name="IsTextured">Whether it has a texture, so that models need texture coordinates.</param>
/// <param name="HasNormalMap">Whether it has a normal map.</param>
/// <param name="HasSpecularMap">Whether it has a specular map.</param>
/// <param name="HasMetalMap">Whether it has a metalness map.</param>
/// <param name="HasRoughnessMap">Whether it has a roughness map.</param>
/// <param name="HasOcclusionMap">Whether it has an ambient occlusion map.</param>
/// <param name="HasEmissiveMap">Whether it glows with the colors of an image made for that.</param>
/// <param name="IsTransparent">Whether something shows through.</param>
/// <param name="Opacity">How little shows through, 0 to 1; null when it is opaque, or when that is no plain number.</param>
/// <param name="IsFrosted">Whether what is behind it is blurred.</param>
/// <param name="Frost">How much, 0 to 1; null when it isn't, or when that is no plain number.</param>
/// <param name="Glow">How strongly it glows in its own color, as the catalog says it; null when it doesn't, or when that is no plain number.</param>
/// <param name="Metal">Its metalness, 0 to 1; null when that is no plain number, or it has a specular map.</param>
/// <param name="Repeat">How many meters its images cover along each side; null without images, or when they differ.</param>
/// <param name="LacksWear">Whether the editor can't damage it although nothing speaks against that: it neither has the setting for it, nor something else in its place (glow, or a clear coat on glass), or it lacks the relief that this needs.</param>
/// <param name="IsPrinted">Whether its color image is a print that lies over its color, see <see cref="ColorMaps"/>.</param>
public sealed record MaterialAssetInfo(
  string Id, bool IsTintable, bool IsTextured, bool HasNormalMap, bool HasSpecularMap, bool HasMetalMap, bool HasRoughnessMap,
  bool HasOcclusionMap, bool HasEmissiveMap, bool IsTransparent, float? Opacity, bool IsFrosted, float? Frost, float? Glow, float? Metal, float? Repeat, bool LacksWear,
  bool IsPrinted);

/// <summary>
/// What the checks need to know about a Stride texture asset.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="Source">Full path of the image; null when there is none.</param>
/// <param name="IsRightNormalMap">Whether it is imported in the way that normal maps need, see <see cref="NormalMaps"/>.</param>
/// <param name="HasPlainNumbers">Whether it is imported in the way that specular, metalness, roughness and occlusion maps need, see <see cref="SurfaceMaps"/>.</param>
/// <param name="IsRightForPrint">Whether it is imported in the way that the color image of a print needs, see <see cref="ColorMaps"/>.</param>
public sealed record TextureAssetInfo(string Id, string? Source, bool IsRightNormalMap, bool HasPlainNumbers, bool IsRightForPrint);

/// <summary>
/// What the checks need to know about the texture of an image that the editor loads by name: one that it draws on surfaces itself, or a
/// picture of a lamp's light.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="Source">Full path of the image; null when there is none.</param>
/// <param name="Problem">What is wrong with its settings, see <see cref="SurfaceTextures"/> and <see cref="LightTextures"/>; null when they are right.</param>
public sealed record SurfaceTextureInfo(string Id, string? Source, string? Problem);

/// <summary>
/// An asset that Stride compiles although nothing refers to it.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="Url">URL of the asset.</param>
public sealed record RootAssetInfo(string Id, string Url);
