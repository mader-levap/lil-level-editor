using System.Collections.Generic;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Shape of the shared rectangle that <see cref="LevelRectangle.ToMatrix"/> places: 1 × 1 m in local X/Y, centered on its
/// origin, seen from local +Z only. Engine-free.
/// </summary>
public static class UnitRectangle
{
  /// <summary>Half the edge length.</summary>
  private const float Half = 0.5f;

  /// <summary>Direction the rectangle faces.</summary>
  public static readonly Vector3 Normal = Vector3.UnitZ;

  /// <summary>
  /// Tangent for normal maps: the image's right. W = 1 means that the image's up is normal × tangent, for maps whose green
  /// points up.
  /// </summary>
  public static readonly Vector4 Tangent = new(1.0f, 0.0f, 0.0f, 1.0f);

  /// <summary>Corners: top left, top right, bottom right, bottom left, as seen from the front.</summary>
  public static readonly IReadOnlyList<Vector3> Corners =
    [new(-Half, Half, 0.0f), new(Half, Half, 0.0f), new(Half, -Half, 0.0f), new(-Half, -Half, 0.0f)];

  /// <summary>Corners of the two triangles, as indices into <see cref="Corners"/>.</summary>
  public static readonly IReadOnlyList<ushort> Indices = [0, 1, 2, 0, 2, 3];

  /// <summary>
  /// Bounds to give the mesh: those of a unit cube, although the rectangle is flat. Stride finds the bounds of an instanced
  /// group from the instances' positions and the mesh's bounds without turning them, so these must hold for every direction.
  /// With flat bounds, groups vanish at the screen edge.
  /// </summary>
  public static readonly BoundingBox MeshBounds = new(new Vector3(-Half), new Vector3(Half));
}
