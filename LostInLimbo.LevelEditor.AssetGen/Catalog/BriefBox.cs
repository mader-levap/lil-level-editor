using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A box to respect while modelling, in meters relative to the pivot.
/// </summary>
/// <param name="Name">What it is, for example <c>surface 1</c>.</param>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner; may equal <paramref name="Min"/> on an axis.</param>
public sealed record BriefBox(string Name, Vector3 Min, Vector3 Max);
