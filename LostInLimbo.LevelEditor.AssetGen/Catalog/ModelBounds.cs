using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Box a model has to fill, in meters relative to its pivot: X to the right, +Y the front, Z up.
/// </summary>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner.</param>
/// <param name="OpenBelow">
/// Whether the model may reach further down than the box: the sides of a door's frame and lining go down to the floor, and the catalog doesn't
/// say how far that is.
/// </param>
public sealed record ModelBounds(Vector3 Min, Vector3 Max, bool OpenBelow = false);
