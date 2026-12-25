using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// A rectangle drawn for a piece, in the piece's own frame.
/// </summary>
/// <param name="SurfaceKey">Its surface.</param>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner.</param>
/// <param name="Normal">Direction it faces.</param>
internal sealed record DrawnRectangle(string SurfaceKey, NumVector3 Min, NumVector3 Max, NumVector3 Normal)
{
  /// <summary>Lengths that rounding may add, meters.</summary>
  public const float Slack = 1e-4f;

  /// <summary>Pivot of the drawn pieces.</summary>
  private static readonly NumVector3 Pivot = new(2, 3, 4);

  /// <summary>
  /// Draws a shape as a piece in a wall and collects its rectangles.
  /// </summary>
  /// <param name="shape">The shape.</param>
  /// <param name="axis">Normal of the wall.</param>
  /// <param name="isTowardPlus">Whether the piece's front looks toward plus.</param>
  /// <param name="catalog">Catalog with the shape's materials; null for none.</param>
  /// <returns>The rectangles in the order of their surfaces.</returns>
  public static DrawnRectangle[] Of(PieceShape shape, EnDimension axis, bool isTowardPlus = true, ThmCatalog? catalog = null)
  {
    NumQuaternion rotation = PanelMap.HalfPanelRotation(axis, isTowardPlus), back = NumQuaternion.Conjugate(rotation);
    var rectangles = new ChunkRectangles();
    Assert.True(ShapeRectangles.TryAdd(rectangles, new LilPiece { Position = Pivot, Rotation = rotation, Scale = NumVector3.One }, shape, catalog), "Refused.");
    return rectangles.BySurface.SelectMany(group => group.Value, (group, rectangle) =>
    {
      BoundingBox bounds = rectangle.Bounds;
      NumVector3 one = NumVector3.Transform(ToLibrary(bounds.Minimum) - Pivot, back), other = NumVector3.Transform(ToLibrary(bounds.Maximum) - Pivot, back);
      NumVector3 normal = NumVector3.Transform(ToLibrary(rectangle.Normal), back);
      return new DrawnRectangle(group.Key, NumVector3.Min(one, other), NumVector3.Max(one, other), new NumVector3(MathF.Round(normal.X), MathF.Round(normal.Y), MathF.Round(normal.Z)));
    }).ToArray();

    // Stride (x, y, z) = library (x, z, -y).
    static NumVector3 ToLibrary(Vector3 point) => new(point.X, -point.Z, point.Y);
  }

  /// <summary>Whether another rectangle faces the same way on the same plane and overlaps this one in more than an edge.</summary>
  public bool IsOver(DrawnRectangle other)
  {
    if (Normal != other.Normal || MathF.Abs(NumVector3.Dot(Min - other.Min, Normal)) > Slack) return false;
    NumVector3 overlap = NumVector3.Min(Max, other.Max) - NumVector3.Max(Min, other.Min);
    return Enumerable.Range(0, 3).All(axis => Normal[axis] != 0 || overlap[axis] > Slack);
  }

  /// <summary>Whether a point lies on the rectangle.</summary>
  public bool Holds(NumVector3 point) => IsWithin(point, Min, Max);

  /// <summary>Whether a point lies in or on a box.</summary>
  public static bool IsWithin(NumVector3 point, NumVector3 min, NumVector3 max) => Enumerable.Range(0, 3).All(axis => point[axis] >= min[axis] - Slack && point[axis] <= max[axis] + Slack);
}
