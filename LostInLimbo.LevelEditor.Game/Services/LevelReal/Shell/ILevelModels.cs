using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Models and materials that are Stride assets.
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
  /// Gets a copy of a material in another color that shows the damage of the level, making it on first request.
  /// </summary>
  /// <param name="url">URL of the material. Its diffuse color is a plain color, or a texture times one.</param>
  /// <param name="tint">The color (sRGB) that takes the place of the plain one.</param>
  /// <param name="wear">How it wears out; null when it can only be corrupted.</param>
  /// <returns>Shared copy, do not change its parameters; null when there is no such asset.</returns>
  Material? GetMaterial(string url, Color tint, WearSet? wear);
}
