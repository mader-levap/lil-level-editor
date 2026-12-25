using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// What the checks need to know about a Stride model asset.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="Source">Full path of the model file; null when there is none.</param>
/// <param name="Slots">Names of the slots, in order.</param>
/// <param name="KeepsSize">Whether the model is imported as it is, neither scaled nor moved.</param>
public sealed record ModelAssetInfo(string Id, string? Source, IReadOnlyList<string> Slots, bool KeepsSize);

/// <summary>
/// What the checks need to know about a Stride material asset.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="IsTintable">Whether its diffuse color is a plain color or a texture times a color, so that the editor can tint it.</param>
/// <param name="IsTextured">Whether it has a texture, so that models need texture coordinates.</param>
public sealed record MaterialAssetInfo(string Id, bool IsTintable, bool IsTextured);

/// <summary>
/// What the checks need to know about a Stride texture asset.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="Source">Full path of the image; null when there is none.</param>
public sealed record TextureAssetInfo(string Id, string? Source);

/// <summary>
/// An asset that Stride compiles although nothing refers to it.
/// </summary>
/// <param name="Id">Id of the asset.</param>
/// <param name="Url">URL of the asset.</param>
public sealed record RootAssetInfo(string Id, string Url);
