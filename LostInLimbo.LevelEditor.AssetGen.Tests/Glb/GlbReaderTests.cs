using System.Numerics;
using System.Text.Json.Nodes;
using LostInLimbo.LevelEditor.AssetGen.Glb;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Glb;

/// <summary>
/// Tests of <see cref="GlbReader"/>.
/// </summary>
public class GlbReaderTests
{
  /// <summary>Largest difference that comes from rounding.</summary>
  private const float Tolerance = 0.0001f;

  /// <summary>
  /// Bounds of a model.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <returns>Minimum and maximum corner.</returns>
  private static (Vector3 Min, Vector3 Max) Bounds(GlbModel model)
  {
    Vector3[] points = [.. model.Surfaces.SelectMany(surface => surface.Positions)];
    return (points.Aggregate(Vector3.Min), points.Aggregate(Vector3.Max));
  }

  /// <summary>
  /// Checks that two points are the same.
  /// </summary>
  /// <param name="expected">Expected point.</param>
  /// <param name="actual">Point.</param>
  private static void AssertNear(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"{expected} but was {actual}");

  /// <summary>Positions and normals come in the axes of the catalog.</summary>
  [Fact]
  public void Box_HasAxesOfCatalog()
  {
    // Arrange: Different on each side.
    byte[] file = TestGlb.Box(new(-1f, -2f, -3f), new(4f, 5f, 6f), "body").ToBytes();

    // Act
    GlbModel model = GlbReader.Parse(file);

    // Assert
    GlbSurface surface = Assert.Single(model.Surfaces);
    Assert.Equal("body", surface.Material);
    Assert.Equal("part0", surface.Object);
    Assert.Equal(12, surface.TriangleCount);
    Assert.True(surface.HasTexCoords);
    Assert.Equal([Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY], surface.TexCoords.Take(4));
    Assert.Empty(model.Extras);
    (Vector3 min, Vector3 max) = Bounds(model);
    AssertNear(new(-1f, -2f, -3f), min);
    AssertNear(new(4f, 5f, 6f), max);
    // Assert: Each normal points away from the middle.
    for (int i = 0; i < surface.Positions.Count; i++)
      Assert.True(Vector3.Dot(surface.Normals[i], surface.Positions[i] - (min + max) / 2f) > 0f);
  }

  /// <summary>Objects may be moved, turned, scaled and below others.</summary>
  [Fact]
  public void Nodes_AreTransformed()
  {
    // Arrange: A child, turned by 90° about glTF's Y and twice as large, below an object that is moved by 10 along glTF's X.
    var glb = new TestGlb();
    JsonObject child = glb.AddBox(new(0f, 0f, 0f), new(1f, 2f, 3f), "body");
    child["rotation"] = new JsonArray(0f, MathF.Sqrt(0.5f), 0f, MathF.Sqrt(0.5f));
    child["scale"] = new JsonArray(2f, 2f, 2f);
    ((JsonArray)glb.Json["nodes"]!).Add((JsonNode)new JsonObject { ["children"] = new JsonArray(0), ["translation"] = new JsonArray(10f, 0f, 0f) });
    glb.Json["scenes"]![0]!["nodes"] = new JsonArray(1);

    // Act
    GlbModel model = GlbReader.Parse(glb.ToBytes());

    // Assert: X becomes +Y and Y becomes -X.
    (Vector3 min, Vector3 max) = Bounds(model);
    AssertNear(new(6f, 0f, 0f), min);
    AssertNear(new(10f, 2f, 6f), max);
    // Assert: Scaling doesn't change the length of normals.
    Assert.All(model.Surfaces[0].Normals, normal => Assert.Equal(1f, normal.Length(), Tolerance));
  }

  /// <summary>A matrix does the same as move, turn and scale.</summary>
  [Fact]
  public void Node_WithMatrix_IsTransformed()
  {
    // Arrange: Column by column, moved by (1, 2, 3) in glTF.
    var glb = new TestGlb();
    glb.AddBox(Vector3.Zero, Vector3.One, "body")["matrix"] = new JsonArray(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 1, 2, 3, 1);

    // Act
    (Vector3 min, _) = Bounds(GlbReader.Parse(glb.ToBytes()));

    // Assert
    AssertNear(new(1f, -3f, 2f), min);
  }

  /// <summary>A mirrored object still shows the fronts of its triangles.</summary>
  [Fact]
  public void MirroredNode_KeepsFronts()
  {
    // Arrange
    var glb = new TestGlb();
    glb.AddBox(Vector3.Zero, Vector3.One, "body")["scale"] = new JsonArray(-1f, 1f, 1f);

    // Act
    GlbSurface surface = Assert.Single(GlbReader.Parse(glb.ToBytes()).Surfaces);

    // Assert: Each triangle faces the way its normal points.
    foreach (int[] corners in surface.Indices.Chunk(GlbSurface.CornersPerTriangle))
    {
      Vector3 first = surface.Positions[corners[0]];
      Vector3 side = Vector3.Cross(surface.Positions[corners[1]] - first, surface.Positions[corners[2]] - first);
      Assert.True(Vector3.Dot(side, surface.Normals[corners[0]]) > 0f);
    }
  }

  /// <summary>Several materials, and none.</summary>
  [Fact]
  public void Materials_AreNamed()
  {
    // Arrange
    TestGlb glb = TestGlb.Box(Vector3.Zero, Vector3.One, "seat", "legs");
    glb.AddBox(Vector3.Zero, Vector3.One, null, hasTexCoords: false);

    // Act
    GlbModel model = GlbReader.Parse(glb.ToBytes());

    // Assert
    Assert.Equal(["seat", "legs", null], model.Surfaces.Select(surface => surface.Material));
    Assert.False(model.Surfaces[2].HasTexCoords);
  }

  /// <summary>Things that a model shouldn't have are told.</summary>
  [Fact]
  public void Extras_AreTold()
  {
    // Arrange
    TestGlb glb = TestGlb.Box(Vector3.Zero, Vector3.One, "body");
    glb.Json["cameras"] = new JsonArray(new JsonObject());
    glb.Json["extensions"] = new JsonObject { ["KHR_lights_punctual"] = new JsonObject { ["lights"] = new JsonArray(new JsonObject(), new JsonObject()) } };

    // Act, Assert
    Assert.Equal(["1 camera(s)", "2 light(s)"], GlbReader.Parse(glb.ToBytes()).Extras);
  }

  /// <summary>Files that can't be read right are refused, never read wrongly.</summary>
  [Fact]
  public void WrongFiles_AreRefused()
  {
    // Arrange
    byte[] good = TestGlb.Box(Vector3.Zero, Vector3.One, "body").ToBytes();
    TestGlb compressed = TestGlb.Box(Vector3.Zero, Vector3.One, "body");
    compressed.Json["extensionsRequired"] = new JsonArray("KHR_draco_mesh_compression");
    TestGlb missingCorner = new();
    missingCorner.Add([Vector3.Zero, Vector3.UnitX, Vector3.UnitY], null, null, [0, 1, 3], "body");
    TestGlb missingMesh = TestGlb.Box(Vector3.Zero, Vector3.One, "body");
    missingMesh.Json["nodes"]![0]!["mesh"] = 7;
    TestGlb circle = TestGlb.Box(Vector3.Zero, Vector3.One, "body");
    circle.Json["nodes"]![0]!["children"] = new JsonArray(0);
    TestGlb shortNumbers = TestGlb.Box(Vector3.Zero, Vector3.One, "body");
    shortNumbers.Json["accessors"]![0]!["count"] = 100000;

    // Act, Assert
    foreach (byte[] wrong in new[] { [], "no model at all"u8.ToArray(), good[..^10], compressed.ToBytes(), missingCorner.ToBytes(), missingMesh.ToBytes(), circle.ToBytes(), shortNumbers.ToBytes() })
      Assert.Throws<AssetGenException>(() => GlbReader.Parse(wrong));
  }
}
