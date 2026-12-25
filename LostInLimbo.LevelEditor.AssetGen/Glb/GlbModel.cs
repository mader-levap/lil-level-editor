using System.Collections.Generic;
using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Glb;

/// <summary>
/// What a <c>.glb</c> file holds, in the axes of the catalog and of Blender: X to the right, +Y the front, Z up.
/// </summary>
/// <param name="Surfaces">Triangles, one entry for each material of each object.</param>
/// <param name="Extras">What a model shouldn't have, for example <c>1 camera(s)</c>.</param>
public sealed record GlbModel(IReadOnlyList<GlbSurface> Surfaces, IReadOnlyList<string> Extras);

/// <summary>
/// Triangles of one object with one material.
/// </summary>
/// <param name="Object">Name of the object.</param>
/// <param name="Material">Name of the material, which is the slot; null for none.</param>
/// <param name="Positions">Corners, meters relative to the pivot.</param>
/// <param name="Normals">Normals of the corners, as long as in the file; empty when there are none.</param>
/// <param name="TexCoords">Texture coordinates of the corners, as in Blender: V goes up. Empty when there are none.</param>
/// <param name="Indices">Three corners for each triangle.</param>
public sealed record GlbSurface(
  string Object, string? Material, IReadOnlyList<Vector3> Positions, IReadOnlyList<Vector3> Normals, IReadOnlyList<Vector2> TexCoords, IReadOnlyList<int> Indices)
{
  /// <summary>Corners of a triangle.</summary>
  public const int CornersPerTriangle = 3;

  /// <summary>Whether there are texture coordinates.</summary>
  public bool HasTexCoords => TexCoords.Count > 0;

  /// <summary>Number of triangles.</summary>
  public int TriangleCount => Indices.Count / CornersPerTriangle;
}
