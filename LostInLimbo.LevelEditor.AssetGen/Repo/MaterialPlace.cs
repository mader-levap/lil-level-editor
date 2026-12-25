using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Repo;

/// <summary>
/// Where the files of a material are, whether it is shared or belongs to one model. Any of its images may be missing.
/// </summary>
/// <param name="Name">Name of the asset.</param>
/// <param name="Url">URL of the material.</param>
/// <param name="AssetFile">Its Stride asset.</param>
/// <param name="Color">Its color image.</param>
/// <param name="Normal">Its normal map.</param>
/// <param name="Specular">How strongly it reflects, for surfaces that aren't metal.</param>
/// <param name="Metal">Where it is metal; only for surfaces with metal, instead of <paramref name="Specular"/>.</param>
/// <param name="Roughness">How rough it is, so how blurred its reflection.</param>
/// <param name="Occlusion">How much ambient light reaches it.</param>
/// <param name="Emissive">The color it glows in, black where it doesn't; only for what glows.</param>
/// <param name="IsShared">Whether it is shared. The editor tints shared materials; those of one model have their real colors.</param>
public sealed record MaterialPlace(
  string Name, string Url, string AssetFile,
  ImagePlace Color, ImagePlace Normal, ImagePlace Specular, ImagePlace Metal, ImagePlace Roughness, ImagePlace Occlusion,
  ImagePlace Emissive, bool IsShared)
{
  /// <summary>All images it can have.</summary>
  public IReadOnlyList<ImagePlace> Images => [Color, Normal, Specular, Metal, Roughness, Occlusion, Emissive];
}

/// <summary>
/// Where an image of a material and its texture are.
/// </summary>
/// <param name="File">Image.</param>
/// <param name="Url">URL of its texture.</param>
/// <param name="TextureFile">Stride asset of its texture.</param>
public sealed record ImagePlace(string File, string Url, string TextureFile);
