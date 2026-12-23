using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="BoxSides"/>, using the library's panel rotations (identity for Y faces, +90° about Z for
/// X faces, −90° about X for Z faces).
/// </summary>
public sealed class BoxSidesTests
{
  /// <summary>Slack for rounding, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>The six sides with their outward direction in the piece's own frame (library axes).</summary>
  private static readonly (EnPieceSides Side, NumVector3 Outward)[] Sides =
  [
    (EnPieceSides.MinX, -NumVector3.UnitX), (EnPieceSides.MaxX, NumVector3.UnitX),
    (EnPieceSides.MinY, -NumVector3.UnitY), (EnPieceSides.MaxY, NumVector3.UnitY),
    (EnPieceSides.MinZ, -NumVector3.UnitZ), (EnPieceSides.MaxZ, NumVector3.UnitZ),
  ];

  /// <summary>Rotations of panels on X, Y and Z faces.</summary>
  public static TheoryData<NumQuaternion> Rotations =>
  [
    NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f),
    NumQuaternion.Identity,
    NumQuaternion.CreateFromAxisAngle(NumVector3.UnitX, -MathF.PI / 2.0f),
  ];

  /// <summary>Rectangles of one side of a box.</summary>
  private static List<LevelRectangle> RectanglesOf(LevelBox box, EnPieceSides side)
  {
    var rectangles = new List<LevelRectangle>();
    BoxSides.Append(box, side, rectangles);
    return rectangles;
  }

  /// <summary>An unrotated box between two Stride X coordinates, 0.2 m high and deep.</summary>
  private static LevelBox Beam(float from, float to) =>
    new(new Vector3((from + to) / 2, 0.5f, 0.5f), Quaternion.Identity, new Vector3(to - from, 0.2f, 0.2f));

  /// <summary>Ends of the parts of a beam's front along X, in order.</summary>
  private static float[] CutsOf(LevelBox beam) =>
    RectanglesOf(beam, EnPieceSides.MinY).SelectMany(part => new[] { part.Bounds.Minimum.X, part.Bounds.Maximum.X }).ToArray();

  /// <summary>
  /// Every side of a turned box is one rectangle that faces outward and spans exactly that side.
  /// </summary>
  [Theory]
  [MemberData(nameof(Rotations))]
  public void Append_SmallBox_SpansTheSide(NumQuaternion rotation)
  {
    // Arrange: A box with three different sizes inside one cell, off the piece's pivot.
    var pivot = new NumVector3(2, -3, 4);
    NumVector3 min = new(0.1f, 0.2f, 0.3f), max = new(0.9f, 0.5f, 0.7f);
    LevelBox box = LocalFrame.ToStrideBox(pivot, rotation, min, max);

    foreach ((EnPieceSides side, NumVector3 outward) in Sides)
    {
      // Act
      LevelRectangle rectangle = Assert.Single(RectanglesOf(box, side));

      // Assert: The side's corners in the piece's frame, turned into the world by hand.
      NumVector3 low = min, high = max;
      if (outward.X + outward.Y + outward.Z > 0) low = min * (NumVector3.One - outward) + max * outward;
      else high = max * (NumVector3.One + outward) - min * outward;
      Vector3 first = LevelCoordinates.ToStridePosition(pivot + NumVector3.Transform(low, rotation));
      Vector3 second = LevelCoordinates.ToStridePosition(pivot + NumVector3.Transform(high, rotation));
      Vector3 normal = LevelCoordinates.ToStridePosition(NumVector3.Transform(outward, rotation));
      Assert.True((rectangle.Normal - normal).Length() < Tolerance, $"{side}: faces {rectangle.Normal}, expected {normal}.");
      Assert.True((rectangle.Bounds.Minimum - Vector3.Min(first, second)).Length() < Tolerance, $"{side}: from {rectangle.Bounds.Minimum}.");
      Assert.True((rectangle.Bounds.Maximum - Vector3.Max(first, second)).Length() < Tolerance, $"{side}: to {rectangle.Bounds.Maximum}.");
    }
  }

  /// <summary>
  /// A side over 1 m is cut at whole meters; its parts follow each other without gaps or overlaps. A shorter one stays whole.
  /// </summary>
  [Theory]
  [InlineData(0.25f, 0.75f, new[] { 0.25f, 0.75f })]
  [InlineData(0.25f, 1.25f, new[] { 0.25f, 1.25f })]
  [InlineData(0.25f, 1.5f, new[] { 0.25f, 1, 1, 1.5f })]
  [InlineData(0, 3, new[] { 0f, 1, 1, 2, 2, 3 })]
  [InlineData(-1.5f, 0.5f, new[] { -1.5f, -1, -1, 0, 0, 0.5f })]
  [InlineData(8000.5f, 8002.5f, new[] { 8000.5f, 8001, 8001, 8002, 8002, 8002.5f })]
  public void Append_LongSide_IsCutAtWholeMetres(float from, float to, float[] expected)
  {
    // Act + Assert: The numbers are exact in binary.
    Assert.Equal(expected, CutsOf(Beam(from, to)));
  }

  /// <summary>
  /// A side that is long both ways is cut both ways: its parts cover it exactly once.
  /// </summary>
  [Fact]
  public void Append_LongBothWays_CoversTheSideOnce()
  {
    // Arrange: 2.5 m along X, 1.75 m up.
    var box = new LevelBox(new Vector3(1.25f, 0.875f, 0), Quaternion.Identity, new Vector3(2.5f, 1.75f, 0.5f));

    // Act
    List<LevelRectangle> parts = RectanglesOf(box, EnPieceSides.MinY);

    // Assert: 3 × 2 different parts with the side's area, all on its plane and inside it.
    Assert.Equal(6, parts.Select(part => part.Center).Distinct().Count());
    Assert.Equal(6, parts.Count);
    Assert.Equal(2.5f * 1.75f, parts.Sum(part => part.Width * part.Height), Tolerance);
    BoundingBox around = parts.Aggregate(BoundingBox.Empty, (bounds, part) => BoundingBox.Merge(bounds, part.Bounds));
    Assert.Equal(new BoundingBox(new Vector3(0, 0, 0.25f), new Vector3(2.5f, 1.75f, 0.25f)), around);
  }

  /// <summary>
  /// An end that misses a whole meter only by rounding gives no sliver, and no part gets too long for a rectangle.
  /// </summary>
  [Theory]
  [InlineData(0.9999f, 2, 1)]
  [InlineData(1, 2.0001f, 1)]
  [InlineData(0.9998f, 2.0002f, 1)]
  [InlineData(0.9998f, 3.0002f, 2)]
  [InlineData(0.99f, 2, 2)]
  public void Append_EndBesideWholeMetre_GivesNoSliver(float from, float to, int expected)
  {
    // Act
    float[] cuts = CutsOf(Beam(from, to));

    // Assert: The parts still reach both ends.
    Assert.Equal(expected, cuts.Length / 2);
    Assert.Equal(from, cuts[0], Tolerance);
    Assert.Equal(to, cuts[^1], Tolerance);
  }

  /// <summary>
  /// A side far thinner than the coordinates can resolve still has its own size.
  /// </summary>
  [Fact]
  public void Append_ThinSideFarAway_KeepsItsSize()
  {
    // Arrange: 0.1 mm thick at 8 km, where neighboring numbers are 0.5 mm apart.
    var box = new LevelBox(new Vector3(8000.5f, 0.5f, 0.5f), Quaternion.Identity, new Vector3(0.0001f, 1, 1));

    // Act + Assert: The thickness it was given.
    Assert.Equal(0.0001f, Assert.Single(RectanglesOf(box, EnPieceSides.MinY)).Width);
  }

  /// <summary>
  /// Rounding in a rotation is accepted, as far as <see cref="PieceTransformCheck"/> does for its length; a tilt isn't.
  /// </summary>
  [Theory]
  [InlineData(90.0f, 1.0f, true)]
  [InlineData(90.0f, 1.0009f, true)]
  [InlineData(-180.001f, 0.9991f, true)]
  [InlineData(90.1f, 1.0f, false)]
  [InlineData(45.0f, 1.0f, false)]
  public void CanConvert_QuarterTurnsOnly(float degrees, float length, bool expected)
  {
    // Arrange: Every axis to turn about.
    foreach (Vector3 axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
    {
      Quaternion rotation = Quaternion.RotationAxis(axis, MathUtil.DegreesToRadians(degrees)) * length;
      var box = new LevelBox(Vector3.Zero, rotation, new Vector3(1, 0.5f, 0.2f));

      // Act + Assert: What is accepted can be appended; what isn't is refused.
      Assert.Equal(expected, BoxSides.CanConvert(box));
      if (expected) Assert.Single(RectanglesOf(box, EnPieceSides.MaxZ));
      else Assert.Throws<ArgumentException>(() => RectanglesOf(box, EnPieceSides.MaxZ));
    }
  }

  /// <summary>
  /// Sizes and positions only corrupt data can have are refused instead of giving millions of parts.
  /// </summary>
  [Theory]
  [InlineData(0, 1e30f)]
  [InlineData(0, 300)]
  [InlineData(0, 0)]
  [InlineData(0, float.NaN)]
  [InlineData(1e30f, 1)]
  [InlineData(-200_000, 1)]
  [InlineData(float.NaN, 1)]
  public void CanConvert_OutOfAllBounds_IsFalse(float at, float size)
  {
    // Act + Assert: On every axis.
    foreach (Vector3 axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
    {
      Vector3 other = Vector3.One - axis;
      var center = new Vector3(axis.X > 0 ? at : 0, axis.Y > 0 ? at : 0, axis.Z > 0 ? at : 0);
      var scale = new Vector3(other.X > 0 ? 1 : size, other.Y > 0 ? 1 : size, other.Z > 0 ? 1 : size);
      Assert.False(BoxSides.CanConvert(new LevelBox(center, Quaternion.Identity, scale)));
    }
  }

  /// <summary>
  /// No side or several sides at once are refused.
  /// </summary>
  [Theory]
  [InlineData(EnPieceSides.None)]
  [InlineData(EnPieceSides.MinX | EnPieceSides.MaxX)]
  public void Append_NotOneSide_Throws(EnPieceSides side)
  {
    // Act + Assert: Refused.
    Assert.Throws<ArgumentOutOfRangeException>(() => RectanglesOf(Beam(0, 1), side));
  }
}
