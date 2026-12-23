using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Graphics.GeometricPrimitives;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="LevelRectangle"/>: where its matrix puts the <see cref="UnitRectangle"/>.
/// </summary>
public sealed class LevelRectangleTests
{
  /// <summary>Slack for rounding, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Center used by the tests.</summary>
  private static readonly Vector3 Center = new(10, 20, 30);

  /// <summary>The six directions a rectangle can face.</summary>
  public static TheoryData<Vector3> Directions =>
    [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ];

  /// <summary>Asserts that two vectors are equal up to rounding.</summary>
  private static void AssertNear(Vector3 expected, Vector3 actual, string what) =>
    Assert.True((expected - actual).Length() <= Tolerance, $"{what}: expected {expected}, got {actual}.");

  /// <summary>Corners of a rectangle in the world, in the order of <see cref="UnitRectangle.Corners"/>.</summary>
  private static Vector3[] CornersOf(LevelRectangle rectangle)
  {
    Matrix matrix = rectangle.ToMatrix();
    return UnitRectangle.Corners.Select(corner => Vector3.TransformCoordinate(corner, matrix)).ToArray();
  }

  /// <summary>Normal of a triangle by the order of its corners.</summary>
  private static Vector3 Winding(Vector3 a, Vector3 b, Vector3 c) => Vector3.Normalize(Vector3.Cross(b - a, c - a));

  /// <summary>
  /// A 0.6 m wide and 0.2 m high rectangle has its top left and bottom right corner where a viewer in front of it sees
  /// them. On floors up is north (−Z), on ceilings south.
  /// </summary>
  [Theory]
  [InlineData(1, 0, 0, /* top left */ 0, 0.1f, 0.3f)]
  [InlineData(-1, 0, 0, 0, 0.1f, -0.3f)]
  [InlineData(0, 0, 1, -0.3f, 0.1f, 0)]
  [InlineData(0, 0, -1, 0.3f, 0.1f, 0)]
  [InlineData(0, 1, 0, -0.3f, 0, -0.1f)]
  [InlineData(0, -1, 0, -0.3f, 0, 0.1f)]
  public void ToMatrix_PutsCornersWhereTheViewerSeesThem(float normalX, float normalY, float normalZ, float left, float top, float depth)
  {
    // Arrange
    var normal = new Vector3(normalX, normalY, normalZ);
    var topLeft = new Vector3(left, top, depth);

    // Act
    Vector3[] corners = CornersOf(new LevelRectangle(Center, normal, 0.6f, 0.2f));

    // Assert: Opposite corners mirror each other about the center.
    AssertNear(Center + topLeft, corners[0], "Top left");
    AssertNear(Center - topLeft, corners[2], "Bottom right");
  }

  /// <summary>
  /// The matrix turns the mesh's normal into the rectangle's, mirrors nothing and keeps scale 1 along the normal, so that
  /// Stride can invert it.
  /// </summary>
  [Theory]
  [MemberData(nameof(Directions))]
  public void ToMatrix_KeepsHandednessAndNormal(Vector3 normal)
  {
    // Arrange
    var rectangle = new LevelRectangle(Center, normal, 0.6f, 0.2f);

    // Act
    Matrix matrix = rectangle.ToMatrix();

    // Assert: A positive determinant (width × height × 1) means not mirrored.
    AssertNear(normal, Vector3.TransformNormal(UnitRectangle.Normal, matrix), "Normal");
    AssertNear(normal, Vector3.Cross(rectangle.Right, rectangle.Up), "Right × up");
    Assert.Equal(0.6f * 0.2f, matrix.Determinant(), Tolerance);
  }

  /// <summary>
  /// The triangles show their front to the side the normal points to, like those of Stride's own cube.
  /// </summary>
  [Theory]
  [MemberData(nameof(Directions))]
  public void Triangles_FaceLikeStridesCube(Vector3 normal)
  {
    // Arrange: Whether the corners of the cube's triangles turn the same way as their normals.
    GeometricMeshData<VertexPositionNormalTexture> cube = GeometricPrimitive.Cube.New(Vector3.One, toLeftHanded: false);
    float CubeSign(int triangle)
    {
      VertexPositionNormalTexture Vertex(int corner) => cube.Vertices[cube.Indices[triangle * 3 + corner]];
      return Vector3.Dot(Winding(Vertex(0).Position, Vertex(1).Position, Vertex(2).Position), Vertex(0).Normal);
    }
    float[] signs = Enumerable.Range(0, cube.Indices.Length / 3).Select(CubeSign).ToArray();

    // Act
    Vector3[] corners = CornersOf(new LevelRectangle(Center, normal, 0.6f, 0.2f));

    // Assert: Both triangles turn as every one of the cube does.
    Assert.Equal(6, UnitRectangle.Indices.Count);
    for (int first = 0; first < UnitRectangle.Indices.Count; first += 3)
    {
      Vector3 winding = Winding(corners[UnitRectangle.Indices[first]], corners[UnitRectangle.Indices[first + 1]], corners[UnitRectangle.Indices[first + 2]]);
      float sign = Vector3.Dot(winding, normal);
      Assert.All(signs, cubeSign => Assert.Equal(cubeSign, sign, 1e-3f));
    }
  }

  /// <summary>
  /// The two triangles cover the whole rectangle: their areas add up to its area and they use all four corners.
  /// </summary>
  [Fact]
  public void Triangles_CoverTheRectangle()
  {
    // Act
    float area = UnitRectangle.Indices.Chunk(3).Sum(triangle => Vector3.Cross(
      UnitRectangle.Corners[triangle[1]] - UnitRectangle.Corners[triangle[0]], UnitRectangle.Corners[triangle[2]] - UnitRectangle.Corners[triangle[0]]).Length() / 2);

    // Assert: The area of the unit rectangle, and all four corners used.
    Assert.Equal(1.0f, area, Tolerance);
    Assert.Equal(4, UnitRectangle.Indices.Distinct().Count());
  }

  /// <summary>
  /// The bounds are the smallest box around the placed corners.
  /// </summary>
  [Theory]
  [MemberData(nameof(Directions))]
  public void Bounds_FitTheCorners(Vector3 normal)
  {
    // Arrange
    var rectangle = new LevelRectangle(Center, normal, 0.6f, 0.2f);

    // Act
    Vector3[] corners = CornersOf(rectangle);

    // Assert: The corners' smallest and largest coordinates.
    AssertNear(corners.Aggregate(Vector3.Min), rectangle.Bounds.Minimum, "Minimum");
    AssertNear(corners.Aggregate(Vector3.Max), rectangle.Bounds.Maximum, "Maximum");
  }

  /// <summary>
  /// A normal with rounding noise, as from a rotation, is moved onto its axis.
  /// </summary>
  [Fact]
  public void New_NormalWithNoise_IsPutOnItsAxis()
  {
    // Act
    var rectangle = new LevelRectangle(Center, new Vector3(-3e-8f, -0.9999999f, 2e-8f), 1, 1);

    // Assert: Number by number, since Stride's vectors also count as equal when they nearly are.
    Assert.Equal((0.0f, -1.0f, 0.0f), (rectangle.Normal.X, rectangle.Normal.Y, rectangle.Normal.Z));
  }

  /// <summary>
  /// A normal that is not a unit vector along an axis is refused.
  /// </summary>
  [Theory]
  [InlineData(0, 0, 0)]
  [InlineData(0.70710678f, 0.70710678f, 0)]
  [InlineData(0.99f, 0.1f, 0)]
  [InlineData(0, 2, 0)]
  [InlineData(0, 1, 1)]
  [InlineData(float.NaN, 0, 1)]
  public void New_NormalOffAxis_Throws(float x, float y, float z) =>
    Assert.Equal("normal", Assert.Throws<ArgumentException>(() => new LevelRectangle(Center, new Vector3(x, y, z), 1, 1)).ParamName);

  /// <summary>
  /// A size of zero, below zero, not finite or over 1 m is refused, for width and height alike.
  /// </summary>
  [Theory]
  [InlineData(0)]
  [InlineData(-0.5f)]
  [InlineData(1.01f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void New_BadSize_Throws(float size)
  {
    // Act + Assert: Refused, naming the bad size.
    Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => new LevelRectangle(Center, Vector3.UnitX, size, 1)).ParamName);
    Assert.Equal("height", Assert.Throws<ArgumentOutOfRangeException>(() => new LevelRectangle(Center, Vector3.UnitX, 1, size)).ParamName);
  }

  /// <summary>
  /// One meter that came out slightly larger through rounding is accepted.
  /// </summary>
  [Fact]
  public void New_OneMetreWithRounding_IsAccepted()
  {
    // Arrange: As the difference of two positions far from the origin can come out.
    float size = 1.00003f;

    // Act
    var rectangle = new LevelRectangle(Center, Vector3.UnitX, size, size);

    // Assert: Kept as given.
    Assert.Equal((size, size), (rectangle.Width, rectangle.Height));
  }

  /// <summary>
  /// A center that is not finite is refused.
  /// </summary>
  [Fact]
  public void New_CentreNotFinite_Throws() =>
    Assert.Equal("center", Assert.Throws<ArgumentException>(() => new LevelRectangle(new Vector3(0, float.NaN, 0), Vector3.UnitX, 1, 1)).ParamName);
}
