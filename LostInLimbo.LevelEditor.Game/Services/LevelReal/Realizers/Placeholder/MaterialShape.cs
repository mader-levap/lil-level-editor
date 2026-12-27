using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Shape of a thing without a model, which the first material of its asset may name: markers are spheres, so that nobody takes them
/// for a piece of furniture. Engine-free.
/// </summary>
public static class MaterialShape
{
  /// <summary>Parameter of a catalog's material that names the shape. Without it, a thing is drawn as its box.</summary>
  public const string ShapeParameter = "shape";

  /// <summary>Value of <see cref="ShapeParameter"/> for a sphere.</summary>
  public const string Sphere = "sphere";

  /// <summary>
  /// Whether a piece is drawn as a sphere.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="catalog">Catalog of its world.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="problem">What is wrong with the shape, which leaves the box; null when nothing is, or for a broken piece.</param>
  /// <returns>True for an entity or a dressing whose first material asks for it.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool IsSphere(LilMap map, ThmCatalog catalog, LilPiece piece, ThmAsset asset, out string? problem)
  {
    ArgumentNullException.ThrowIfNull(catalog);
    ArgumentNullException.ThrowIfNull(asset);
    problem = null;
    if (asset.Kind is not (EnThmAssetKind.Entity or EnThmAssetKind.Dressing)
        || !SlotMaterials.TryResolveFirst(map, piece, asset, out string? key, out _)
        || !catalog.Assets.Materials.TryGetValue(key, out ThmMaterial? material)
        || !material.Params.TryGetValue(ShapeParameter, out string? shape)) return false;
    if (shape == Sphere) return true;
    problem = $"the shape \"{shape}\" of the material {key} is unknown";
    return false;
  }

  /// <summary>
  /// Lays out the sphere of a piece: in the middle of its box, as wide as the smallest side.
  /// </summary>
  /// <param name="box">Box of the piece.</param>
  /// <returns>The cube around the sphere.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="box"/> is null.</exception>
  public static LevelBox SphereIn(LevelBox box)
  {
    ArgumentNullException.ThrowIfNull(box);
    return box with { Scale = new Vector3(MathF.Min(box.Scale.X, MathF.Min(box.Scale.Y, box.Scale.Z))) };
  }
}
