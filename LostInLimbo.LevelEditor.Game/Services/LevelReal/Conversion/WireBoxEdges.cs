using System.Collections.Generic;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Edges of a wireframe box as line segment end points (two points per segment), for a line-list mesh.
/// Engine-free.
/// </summary>
public static class WireBoxEdges
{
  /// <summary>Half size of the unit box.</summary>
  private const float Half = 0.5f;

  /// <summary>
  /// The 12 edges of the unit box from (−0.5, −0.5, −0.5) to (0.5, 0.5, 0.5): 24 points, two per edge.
  /// </summary>
  public static IReadOnlyList<Vector3> UnitCube { get; } = CreateUnitCube();

  /// <summary>
  /// Builds the edges of the unit box: for each axis, the four edges parallel to it.
  /// </summary>
  /// <returns>Segment end points.</returns>
  private static Vector3[] CreateUnitCube()
  {
    var points = new List<Vector3>(24);
    float[] signs = [-Half, Half];
    foreach (float a in signs)
    {
      foreach (float b in signs)
      {
        points.Add(new Vector3(-Half, a, b)); // along X
        points.Add(new Vector3(Half, a, b));
        points.Add(new Vector3(a, -Half, b)); // along Y
        points.Add(new Vector3(a, Half, b));
        points.Add(new Vector3(a, b, -Half)); // along Z
        points.Add(new Vector3(a, b, Half));
      }
    }
    return points.ToArray();
  }
}
