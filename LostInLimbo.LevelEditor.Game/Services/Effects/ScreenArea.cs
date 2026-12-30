using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Upright rectangle on the screen that something takes up at most. The screen goes from -1 to 1 on both axes, with Y up.
/// </summary>
/// <param name="Left">Lowest X.</param>
/// <param name="Bottom">Lowest Y.</param>
/// <param name="Right">Highest X.</param>
/// <param name="Top">Highest Y.</param>
public readonly record struct ScreenArea(float Left, float Bottom, float Right, float Top)
{
  /// <summary>Distance from the camera (m) below which a point can't be placed on the screen any more.</summary>
  private const float NearestDistance = 0.01f;

  /// <summary>All there is, also beside the screen.</summary>
  public static ScreenArea Everything { get; } = new(float.NegativeInfinity, float.NegativeInfinity, float.PositiveInfinity, float.PositiveInfinity);

  /// <summary>
  /// Gets the area of a box in the world.
  /// </summary>
  /// <param name="box">The box.</param>
  /// <param name="viewProjection">View and projection of the camera, multiplied. The projection has to be a perspective one.</param>
  /// <returns>The area; <see cref="Everything"/> when the box reaches behind the camera.</returns>
  public static ScreenArea Of(BoundingBoxExt box, Matrix viewProjection)
  {
    var low = new Vector2(float.PositiveInfinity);
    var high = new Vector2(float.NegativeInfinity);
    for (int corner = 0; corner < 8; corner++)
    {
      var side = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
      Vector4 point = Vector4.Transform(new Vector4(box.Center + box.Extent * side, 1f), viewProjection);
      if (!(point.W > NearestDistance)) return Everything;
      var place = new Vector2(point.X / point.W, point.Y / point.W);
      low = Vector2.Min(low, place);
      high = Vector2.Max(high, place);
    }
    return new ScreenArea(low.X, low.Y, high.X, high.Y);
  }

  /// <summary>
  /// Whether another area overlaps this one, or almost.
  /// </summary>
  /// <param name="other">The other area.</param>
  /// <param name="margin">Gap between them that still counts as overlapping, at least 0.</param>
  /// <returns>True when it does.</returns>
  public bool Overlaps(ScreenArea other, float margin) =>
    MathF.Max(Left, other.Left) - MathF.Min(Right, other.Right) <= margin && MathF.Max(Bottom, other.Bottom) - MathF.Min(Top, other.Top) <= margin;
}
