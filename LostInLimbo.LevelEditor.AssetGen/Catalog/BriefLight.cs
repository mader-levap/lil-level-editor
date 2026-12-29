using System.Collections.Generic;
using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// The light of a lamp. The model doesn't contain it, but has to look as if it came from there.
/// </summary>
/// <param name="Kind">Shape, as in the catalog.</param>
/// <param name="Color">Color, <c>#RRGGBB</c>.</param>
/// <param name="Position">Where it is, in meters relative to the pivot; may be outside of the model.</param>
/// <param name="Direction">Where a spot shines, or where a profile starts; null for other lights.</param>
/// <param name="Angle">Full angle of a spot's cone in degrees; null for other lights.</param>
/// <param name="Profile">
/// Brightness at equal steps of angle from the direction, up to the opposite one or to the edge of the cone; empty when it is even.
/// </param>
public sealed record BriefLight(string Kind, string Color, Vector3 Position, Vector3? Direction, float? Angle, IReadOnlyList<float> Profile);
