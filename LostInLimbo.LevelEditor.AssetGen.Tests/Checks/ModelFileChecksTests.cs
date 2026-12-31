using System.Numerics;
using System.Text.Json.Nodes;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Glb;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Checks;

/// <summary>
/// Tests of <see cref="ModelFileChecks"/>: a good model, and one wrong example for each check.
/// </summary>
public class ModelFileChecksTests
{
  /// <summary>Lower corner of the chair's box.</summary>
  private static readonly Vector3 Min = new(-0.25f, -0.25f, 0f);

  /// <summary>Upper corner of the chair's box.</summary>
  private static readonly Vector3 Max = new(0.25f, 0.25f, 1f);

  /// <summary>
  /// Checks a model against the chair.
  /// </summary>
  /// <param name="glb">Model.</param>
  /// <param name="texturedSlots">Slots whose material has a texture.</param>
  /// <returns>Findings.</returns>
  private static IReadOnlyList<Finding> Check(TestGlb glb, params string[] texturedSlots) =>
    Check(glb, TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).Brief(TestCatalogs.Chair), texturedSlots);

  /// <summary>
  /// Checks a model.
  /// </summary>
  /// <param name="glb">Model.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="texturedSlots">Slots whose material has a texture.</param>
  /// <returns>Findings.</returns>
  private static IReadOnlyList<Finding> Check(TestGlb glb, AssetBrief brief, params string[] texturedSlots) =>
    ModelFileChecks.Check("chair.glb", GlbReader.Parse(glb.ToBytes()), brief, new MappedSlots(texturedSlots.ToHashSet(), new HashSet<string>()));

  /// <summary>
  /// Checks that there is one finding.
  /// </summary>
  /// <param name="isError">Whether it is an error.</param>
  /// <param name="text">Part of its message.</param>
  /// <param name="findings">Findings.</param>
  private static void AssertSingle(bool isError, string text, IReadOnlyList<Finding> findings)
  {
    Finding finding = Assert.Single(findings);
    Assert.Equal(isError, finding.IsError);
    Assert.Contains(text, finding.Message);
  }

  /// <summary>Nothing is found for a good model, also with a difference below the tolerance.</summary>
  [Fact]
  public void Good_HasNoFindings()
  {
    // Act, Assert
    Assert.Empty(Check(TestGlb.Box(Min, Max, "body"), "body"));
    Assert.Empty(Check(TestGlb.Box(Min, Max + new Vector3(0.004f), "body")));
    Assert.Empty(Check(TestGlb.Box(Min, Max - new Vector3(0.004f), "body")));
  }

  /// <summary>Too large is an error, with the side and by how much.</summary>
  [Fact]
  public void Bounds_Outside_IsError() =>
    AssertSingle(true, "outside of its box at +Y by 10 mm.", Check(TestGlb.Box(Min, Max + new Vector3(0f, 0.01f, 0f), "body")));

  /// <summary>Too small is a warning.</summary>
  [Fact]
  public void Bounds_Inside_IsWarning() =>
    AssertSingle(false, "doesn't fill its box at -X by 50 mm.", Check(TestGlb.Box(Min + new Vector3(0.05f, 0f, 0f), Max, "body")));

  /// <summary>A closed moving part fills the box as the model does. It excuses nothing that sticks out.</summary>
  [Fact]
  public void Bounds_MovingPart_FillsToo()
  {
    // Arrange: The door of a cabinet, 5 cm deep.
    AssetBrief brief = TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).Brief(TestCatalogs.Chair);
    AssetBrief cabinet = brief with { MovingParts = [new BriefBox("moving part 1", Max - new Vector3(0.5f, 0.05f, 1f), Max)] };
    TestGlb corpus = TestGlb.Box(Min, Max - new Vector3(0f, 0.05f, 0f), "body");

    // Act, Assert
    AssertSingle(false, "at +Y by 50 mm.", Check(corpus, brief));
    Assert.Empty(Check(corpus, cabinet));
    AssertSingle(true, "outside of its box at +Y", Check(TestGlb.Box(Min, Max + new Vector3(0f, 0.01f, 0f), "body"), cabinet));
  }

  /// <summary>Only a frame without a lower edge may reach further down.</summary>
  [Fact]
  public void Bounds_OpenBelow_MayReachDown()
  {
    // Arrange
    AssetBrief brief = TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).Brief(TestCatalogs.Chair);
    TestGlb low = TestGlb.Box(Min - new Vector3(0f, 0f, 0.1f), Max, "body");

    // Act, Assert
    AssertSingle(true, "-Z", Check(low, brief));
    Assert.Empty(Check(low, brief with { Bounds = brief.Bounds! with { OpenBelow = true } }));
  }

  /// <summary>A material that is no slot, a slot without surfaces, and surfaces without a material.</summary>
  [Fact]
  public void Slots_Different_AreErrors()
  {
    // Arrange
    TestGlb glb = TestGlb.Box(Min, Max, "Body");
    glb.AddBox(Min, Max, null);

    // Act
    IReadOnlyList<Finding> findings = Check(glb);

    // Assert
    Assert.Equal(3, findings.Count(finding => finding.IsError));
    Assert.Contains(findings, finding => finding.Message.Contains("\"Body\" is no slot"));
    Assert.Contains(findings, finding => finding.Message.Contains("No surface has the material \"body\""));
    Assert.Contains(findings, finding => finding.Message.Contains("\"part1\" has surfaces without a material"));
  }

  /// <summary>Texture coordinates are needed only for a material with a texture.</summary>
  [Fact]
  public void TexCoords_MissingForTexture_IsError()
  {
    // Arrange
    var glb = new TestGlb();
    glb.AddBox(Min, Max, "body", hasTexCoords: false);

    // Act, Assert
    Assert.Empty(Check(glb));
    AssertSingle(true, "no texture coordinates", Check(glb, "body"));
  }

  /// <summary>With a normal map, surfaces may not be mirrored on the image, and have to cover some of it.</summary>
  [Fact]
  public void Layout_WrongForNormalMap_IsError()
  {
    // Arrange
    AssetBrief brief = TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).Brief(TestCatalogs.Chair);
    HashSet<string> body = ["body"];
    var good = TestGlb.Box(Min, Max, "body");
    var mirrored = new TestGlb();
    mirrored.AddBox(Min, Max, "body", isMirrored: true);
    var empty = new TestGlb();
    empty.Add([Min, new(Max.X, Max.Y, Min.Z), Max], [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX], [Vector2.One, Vector2.One, Vector2.One], [0, 1, 2], "body");

    // Act, Assert: Only a normal map cares.
    Assert.Empty(CheckWith(good, body));
    Assert.Empty(CheckWith(mirrored, []));
    AssertSingle(true, "12 triangle(s) that are mirrored", CheckWith(mirrored, body));
    Assert.Contains(CheckWith(empty, body), finding => finding.IsError && finding.Message.Contains("cover nothing of the image"));

    IReadOnlyList<Finding> CheckWith(TestGlb glb, HashSet<string> normalMapped) =>
      ModelFileChecks.Check("chair.glb", GlbReader.Parse(glb.ToBytes()), brief, new MappedSlots(body, normalMapped));
  }

  /// <summary>Normals that are missing or have another length.</summary>
  [Fact]
  public void Normals_Wrong_AreErrors()
  {
    // Arrange: One triangle over the whole box, so only the normals are wrong.
    Vector3[] points = [Min, new(Max.X, Max.Y, Min.Z), Max];
    var missing = new TestGlb();
    missing.Add(points, null, null, [0, 1, 2], "body");
    var wrong = new TestGlb();
    wrong.Add(points, [Vector3.UnitX, Vector3.UnitX, Vector3.Zero], null, [0, 1, 2], "body");

    // Act, Assert
    AssertSingle(true, "has no normals", Check(missing));
    AssertSingle(true, "has 1 normal(s)", Check(wrong));
  }

  /// <summary>Triangles without area.</summary>
  [Fact]
  public void EmptyTriangles_AreErrors()
  {
    // Arrange
    Vector3[] points = [Min, new(Max.X, Max.Y, Min.Z), Max];
    var glb = new TestGlb();
    glb.Add(points, [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX], null, [0, 1, 2, 0, 1, 1], "body");

    // Act, Assert
    AssertSingle(true, "1 triangle(s) without area", Check(glb));
  }

  /// <summary>Too many triangles, and other things in the file.</summary>
  [Fact]
  public void TooMuch_IsWarning()
  {
    // Arrange: 26 boxes with 12 triangles each.
    TestGlb many = TestGlb.Box(Min, Max, [.. Enumerable.Repeat("body", 26)]);
    AssetBrief brief = TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).Brief(TestCatalogs.Chair);
    TestGlb camera = TestGlb.Box(Min, Max, "body");
    camera.Json["cameras"] = new JsonArray(new JsonObject());

    // Act, Assert
    AssertSingle(false, "312 triangles; 311 should be enough (t.chair)", Check(many, brief with { TriangleLimit = new ModelLimit(311, "t.chair") }));
    Assert.Empty(Check(many, brief with { TriangleLimit = new ModelLimit(312, "t.chair") }));
    Assert.Empty(Check(many));
    AssertSingle(false, "1 camera(s)", Check(camera));
  }

  /// <summary>A file without shapes.</summary>
  [Fact]
  public void Empty_IsError() => AssertSingle(true, "no triangles", Check(new TestGlb()));
}
