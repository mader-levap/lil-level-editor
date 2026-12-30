using System;
using System.Collections.Generic;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Models whose parts cast shadows otherwise than the model asset says.
/// </summary>
public static class ModelShadows
{
  /// <summary>
  /// Copies a model and changes which of its slots cast shadows. Stride keeps that with the model, not with the entity that shows it.
  /// </summary>
  /// <param name="model">The model; stays as it is.</param>
  /// <param name="castsShadow">For each of its slots whether it casts a shadow; null for one that stays as it is in the model.</param>
  /// <returns>Copy with the same meshes and materials. It owns nothing, so it lasts only as long as the model.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The number of slots differs.</exception>
  public static Model Copy(Model model, IReadOnlyList<bool?> castsShadow)
  {
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(castsShadow);
    if (model.Materials.Count != castsShadow.Count)
      throw new ArgumentException($"The model has {model.Materials.Count} slot(s), not {castsShadow.Count}.", nameof(castsShadow));

    var copy = new Model { BoundingBox = model.BoundingBox, BoundingSphere = model.BoundingSphere, Skeleton = model.Skeleton };
    foreach (Mesh mesh in model.Meshes) copy.Meshes.Add(mesh);
    for (int slot = 0; slot < castsShadow.Count; slot++)
    {
      MaterialInstance own = model.Materials[slot];
      copy.Materials.Add(new MaterialInstance(own.Material) { IsShadowCaster = castsShadow[slot] ?? own.IsShadowCaster });
    }
    return copy;
  }
}
