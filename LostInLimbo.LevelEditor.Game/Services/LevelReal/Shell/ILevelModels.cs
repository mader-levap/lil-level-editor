using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core.Mathematics;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Models, their materials and the pictures of their light that are Stride assets.
/// </summary>
public interface ILevelModels
{
  /// <summary>
  /// Gets a model, loading it on first request.
  /// </summary>
  /// <param name="url">URL of the model.</param>
  /// <returns>Shared model, do not change it; null when there is no such asset.</returns>
  Model? GetModel(string url);

  /// <summary>
  /// Gets a model whose parts cast shadows otherwise than the asset says, making it on first request.
  /// </summary>
  /// <param name="url">URL of the model.</param>
  /// <param name="castsShadow">For each of its slots whether it casts a shadow; null for one that stays as it is in the asset.</param>
  /// <returns>Shared model, do not change it; null when there is no such asset.</returns>
  Model? GetModel(string url, IReadOnlyList<bool?> castsShadow);

  /// <summary>
  /// Gets the picture of a lamp's light, loading it on first request.
  /// </summary>
  /// <param name="url">URL of its texture.</param>
  /// <returns>Shared picture; null when there is no such asset, or one that can't be used.</returns>
  LampPicture? GetLightPicture(string url);

  /// <summary>
  /// Gets a copy of a material in another color that shows the damage of the level, making it on first request.
  /// </summary>
  /// <param name="url">URL of the material. Its diffuse color is a plain color, or a texture times one.</param>
  /// <param name="tint">The color (sRGB) that takes the place of the plain one.</param>
  /// <param name="wear">How it wears out; null when it can only be corrupted.</param>
  /// <param name="picture">Part of its images that it shows, in place of the scale and offset that the material itself has; null to keep those.</param>
  /// <returns>Shared copy, do not change its parameters; null when there is no such asset.</returns>
  Material? GetMaterial(string url, Color tint, WearSet? wear, TextureArea? picture);
}
