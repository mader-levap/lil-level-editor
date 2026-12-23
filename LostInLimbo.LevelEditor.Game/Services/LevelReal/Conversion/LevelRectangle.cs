using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One flat rectangle to draw, seen from one side only and facing along an axis: a <see cref="UnitRectangle"/>, placed and
/// sized. Stride coordinates. Engine-free. The default value is not a valid rectangle.
/// </summary>
public readonly record struct LevelRectangle
{
  /// <summary>Greatest width and height, metres: a larger one could vanish at the screen edge (see <see cref="UnitRectangle.MeshBounds"/>).</summary>
  public const float MaxSize = 1.0f;

  /// <summary>How far a size may exceed <see cref="MaxSize"/> through rounding, metres.</summary>
  public const float SizeTolerance = 1e-3f;

  /// <summary>How far each component of a normal may be off its axis through rounding.</summary>
  private const float NormalTolerance = 1e-4f;

  /// <summary>
  /// Creates a rectangle.
  /// </summary>
  /// <param name="center">Centre, metres.</param>
  /// <param name="normal">Direction it faces: a unit vector along an axis, up to rounding.</param>
  /// <param name="width">Size along <see cref="Right"/>, metres; above 0, at most <see cref="MaxSize"/>.</param>
  /// <param name="height">Size along <see cref="Up"/>, metres; above 0, at most <see cref="MaxSize"/>.</param>
  /// <exception cref="ArgumentException">The centre is not finite, or the normal is not along an axis.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A size is not allowed.</exception>
  public LevelRectangle(Vector3 center, Vector3 normal, float width, float height)
  {
    if (!(float.IsFinite(center.X) && float.IsFinite(center.Y) && float.IsFinite(center.Z)))
      throw new ArgumentException($"The centre {center} is not finite.", nameof(center));
    Center = center;
    Normal = AlongAxis(normal);
    Width = CheckedSize(width, nameof(width));
    Height = CheckedSize(height, nameof(height));
  }

  /// <summary>Centre, metres.</summary>
  public Vector3 Center { get; }

  /// <summary>Direction it faces, exactly along an axis.</summary>
  public Vector3 Normal { get; }

  /// <summary>Size along <see cref="Right"/>, metres.</summary>
  public float Width { get; }

  /// <summary>Size along <see cref="Up"/>, metres.</summary>
  public float Height { get; }

  /// <summary>
  /// Upwards as seen from the front: +Y on walls. A floor's is north (library +Y, Stride −Z), a ceiling's south, so that
  /// <see cref="Right"/> is +X on both.
  /// </summary>
  public Vector3 Up => UpOf(Normal);

  /// <summary>To the right as seen from the front.</summary>
  public Vector3 Right => Vector3.Cross(Up, Normal);

  /// <summary>Smallest box around it; flat along <see cref="Normal"/>.</summary>
  public BoundingBox Bounds
  {
    get
    {
      Vector3 toCorner = (Right * Width + Up * Height) * 0.5f;
      var half = new Vector3(MathF.Abs(toCorner.X), MathF.Abs(toCorner.Y), MathF.Abs(toCorner.Z));
      return new BoundingBox(Center - half, Center + half);
    }
  }

  /// <summary>
  /// <see cref="Up"/> of a rectangle facing a direction.
  /// </summary>
  /// <param name="normal">Direction it faces, exactly along an axis.</param>
  /// <returns>Unit vector along an axis.</returns>
  public static Vector3 UpOf(Vector3 normal) => normal.Y > 0.0f ? -Vector3.UnitZ : normal.Y < 0.0f ? Vector3.UnitZ : Vector3.UnitY;

  /// <summary>
  /// World matrix that places the <see cref="UnitRectangle"/>. The scale along the normal is 1, since Stride inverts the matrix.
  /// </summary>
  /// <returns>The matrix.</returns>
  public Matrix ToMatrix()
  {
    Matrix matrix = Matrix.Identity;
    matrix.Row1 = new Vector4(Right * Width, 0.0f);
    matrix.Row2 = new Vector4(Up * Height, 0.0f);
    matrix.Row3 = new Vector4(Normal, 0.0f);
    matrix.Row4 = new Vector4(Center, 1.0f);
    return matrix;
  }

  /// <summary>
  /// Removes the rounding from a direction along an axis.
  /// </summary>
  /// <param name="normal">Direction.</param>
  /// <returns>The unit vector along the axis.</returns>
  /// <exception cref="ArgumentException">The direction is not a unit vector along an axis.</exception>
  private static Vector3 AlongAxis(Vector3 normal)
  {
    var rounded = new Vector3(MathF.Round(normal.X), MathF.Round(normal.Y), MathF.Round(normal.Z));
    Vector3 off = normal - rounded;
    bool isUnit = MathF.Abs(rounded.X) + MathF.Abs(rounded.Y) + MathF.Abs(rounded.Z) == 1.0f;
    bool isNear = MathF.Abs(off.X) <= NormalTolerance && MathF.Abs(off.Y) <= NormalTolerance && MathF.Abs(off.Z) <= NormalTolerance;
    // Rounding can give -0; adding 0 makes it 0, so equal rectangles have equal matrices.
    return isUnit && isNear ? rounded + Vector3.Zero : throw new ArgumentException($"The normal {normal} is not along an axis.", nameof(normal));
  }

  /// <summary>
  /// Checks a width or height.
  /// </summary>
  /// <param name="size">Size, metres.</param>
  /// <param name="name">Parameter name for the message.</param>
  /// <returns>The size.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The size is not allowed.</exception>
  private static float CheckedSize(float size, string name) => size > 0.0f && size <= MaxSize + SizeTolerance
    ? size
    : throw new ArgumentOutOfRangeException(name, size, $"A rectangle's size must be above 0 and at most {MaxSize} m.");
}
