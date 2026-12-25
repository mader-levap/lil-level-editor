using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Headless tests for <see cref="FeatureRectangles"/>: the rectangles are compared with the boxes the old realizer draws.
/// </summary>
public sealed class FeatureRectanglesTests
{
  /// <summary>How far in front of a side is looked for another part, meters; less than <see cref="StairsLayout.TopStepDrop"/>.</summary>
  private const float Step = 0.0005f;

  /// <summary>Slack for rounding, meters.</summary>
  private const float Slack = 1e-4f;

  /// <summary>Spots looked at along each edge of a box's side.</summary>
  private const int SpotsPerEdge = 23;

  /// <summary>Place of the test features: off the grid, as beside a wall.</summary>
  private static readonly NumVector3 Position = new(3.9f, -7.35f, 0.1f);

  /// <summary>
  /// Sizes of stairs: the placeholder's, a narrowed one, a wide low one, one step, a hardly climbing one with steps over 1 m
  /// deep, a tiny one.
  /// </summary>
  public static TheoryData<float, float, float, int> Stairs => AllDirections((1, 5, 3), (0.75f, 5, 3.05f), (3, 2, 0.9f), (1, 1, 0.15f), (1.5f, 4, 0.5f), (0.05f, 0.06f, 0.3f));

  /// <summary>Sizes of ladders: the placeholder's, a high one, and ones too narrow, too shallow and too low for the usual measures.</summary>
  public static TheoryData<float, float, float, int> Ladders => AllDirections((0.45f, 0.15f, 3.2f), (0.6f, 0.4f, 7.7f), (0.09f, 0.15f, 2), (0.45f, 0.03f, 2), (0.45f, 0.15f, 0.2f));

  /// <summary>Every size with each of the four directions.</summary>
  private static TheoryData<float, float, float, int> AllDirections(params (float X, float Y, float Z)[] scales)
  {
    var data = new TheoryData<float, float, float, int>();
    foreach ((float x, float y, float z) in scales)
      for (int quarterTurns = 0; quarterTurns < 4; quarterTurns++) data.Add(x, y, z, quarterTurns);
    return data;
  }

  /// <summary>Makes a piece turned around the vertical.</summary>
  private static LilPiece Piece(float x, float y, float z, float angle) => new()
  {
    Position = Position, Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, angle), Scale = new NumVector3(x, y, z),
  };

  /// <summary>Makes a piece turned by quarter turns.</summary>
  private static LilPiece Piece(float x, float y, float z, int quarterTurns) => Piece(x, y, z, quarterTurns * MathF.PI / 2.0f);

  /// <summary>Material of the test features, and the surfaces of their edges and rungs.</summary>
  private const string Material = TestCatalogs.Wood;

  /// <summary>Surface of the edges of steps.</summary>
  private static readonly string Edge = SurfacePatterns.EdgeOf(Material);

  /// <summary>Surface of rungs.</summary>
  private static readonly string Rung = SurfacePatterns.RungOf(Material);

  /// <summary>Adds a piece whose size is its scale, with the pivot at its foot.</summary>
  private static bool TryAdd(ChunkRectangles target, LilPiece piece, bool isStairs)
  {
    NumVector3 half = new(piece.Scale.X / 2, 0, 0);
    var feature = new FeaturePieceData(1, isStairs ? EnFeatureKind.Stairs : EnFeatureKind.Ladder, isStairs ? EnFeatureShape.Straight : EnFeatureShape.None, new PieceBox(-half, piece.Scale - half), Material);
    return isStairs ? FeatureRectangles.TryAddStairs(target, piece, feature) : FeatureRectangles.TryAddLadder(target, piece, feature);
  }

  /// <summary>Collects the rectangles of a piece, by surface.</summary>
  private static ChunkRectangles Collect(LilPiece piece, bool isStairs)
  {
    var target = new ChunkRectangles();
    Assert.True(TryAdd(target, piece, isStairs), "The piece must be accepted.");
    return target;
  }

  /// <summary>World bounds of a box turned by quarter turns.</summary>
  private static BoundingBox BoundsOf(LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    return bounds;
  }

  /// <summary>Whether a point is inside a box or on its surface, with some slack (negative: only well inside).</summary>
  private static bool Contains(BoundingBox box, Vector3 point, float slack) =>
    point.X >= box.Minimum.X - slack && point.X <= box.Maximum.X + slack && point.Y >= box.Minimum.Y - slack && point.Y <= box.Maximum.Y + slack
    && point.Z >= box.Minimum.Z - slack && point.Z <= box.Maximum.Z + slack;

  /// <summary>
  /// Asserts that every spot on the outside of some boxes is covered by a rectangle facing outward, that rectangles over one
  /// another have the same surface (they look the same, so nothing flickers), and that every rectangle lies on the boxes and
  /// at least in part on their outside.
  /// </summary>
  private static void AssertCoversOutside(IEnumerable<LevelBox> parts, ChunkRectangles collected)
  {
    var surfaces = collected.BySurface.SelectMany(group => group.Value, (group, rectangle) => (group.Key, rectangle)).ToDictionary(entry => entry.rectangle, entry => entry.Key);
    LevelRectangle[] rectangles = [.. surfaces.Keys];
    BoundingBox[] boxes = parts.Select(BoundsOf).ToArray();
    var used = new HashSet<LevelRectangle>();
    foreach (BoundingBox box in boxes)
    {
      foreach (Vector3 normal in (Vector3[])[Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ])
      {
        Vector3 half = box.Extent, up = LevelRectangle.UpOf(normal), right = Vector3.Cross(up, normal);
        LevelRectangle[] onPlane = rectangles
          .Where(rectangle => rectangle.Normal == normal && MathF.Abs(Vector3.Dot(rectangle.Center - box.Center - half * normal, normal)) <= Slack).ToArray();
        for (int row = 0; row < SpotsPerEdge; row++)
        {
          for (int column = 0; column < SpotsPerEdge; column++)
          {
            // Off the middle, so no spot lies on a joint.
            float across = 2 * (column + 0.47f) / SpotsPerEdge - 1, along = 2 * (row + 0.53f) / SpotsPerEdge - 1;
            Vector3 spot = box.Center + half * normal + half * right * across + half * up * along;
            bool isInside = boxes.Any(other => Contains(other, spot + normal * Step, 0.0f));
            LevelRectangle[] covering = onPlane.Where(rectangle => Contains(rectangle.Bounds, spot, 1e-5f)).ToArray();
            if (isInside) continue; // a rectangle that is covered only in part may lie here
            if (covering.Select(rectangle => surfaces[rectangle]).Distinct().Count() != 1) Assert.Fail($"{covering.Length} rectangles at {spot} facing {normal}.");
            used.UnionWith(covering);
          }
        }
      }
    }
    // Rectangles smaller than the distance of the spots are looked at from their own middle.
    Assert.All(rectangles.Where(rectangle => !used.Contains(rectangle)), rectangle =>
      Assert.True(boxes.Any(box => Contains(box, rectangle.Center - rectangle.Normal * Step, 0.0f))
                  && !boxes.Any(box => Contains(box, rectangle.Center + rectangle.Normal * Step, 0.0f)), $"{rectangle} isn't on the outside."));
    // Nothing sticks out, up to the very corners.
    foreach (LevelRectangle rectangle in rectangles)
      foreach ((int across, int along) in ((int, int)[])[(-1, -1), (1, -1), (1, 1), (-1, 1), (0, 0)])
      {
        Vector3 corner = rectangle.Center + rectangle.Right * rectangle.Width * across / 2 + rectangle.Up * rectangle.Height * along / 2 - rectangle.Normal * Step;
        if (!boxes.Any(box => Contains(box, corner, Slack))) Assert.Fail($"{rectangle} sticks out at {corner}.");
      }
  }

  /// <summary>
  /// The rectangles of stairs are the outside of the steps, with nothing that lies only between two steps.
  /// </summary>
  [Theory]
  [MemberData(nameof(Stairs))]
  public void Stairs_CoverTheOutside(float width, float length, float rise, int quarterTurns)
  {
    // Arrange
    LilPiece piece = Piece(width, length, rise, quarterTurns);

    // Act
    ChunkRectangles rectangles = Collect(piece, isStairs: true);

    // Assert: All of the outside, and only it.
    AssertCoversOutside(StairsLayout.Layout(piece.Position, piece.Rotation, piece.Scale).Steps, rectangles);
  }

  /// <summary>
  /// The rectangles of a ladder are the outside of its rails and rungs, with nothing between a rung and a rail.
  /// </summary>
  [Theory]
  [MemberData(nameof(Ladders))]
  public void Ladder_CoversTheOutside(float width, float depth, float height, int quarterTurns)
  {
    // Arrange
    LilPiece piece = Piece(width, depth, height, quarterTurns);
    LadderParts ladder = LadderLayout.Layout(piece.Position, piece.Rotation, piece.Scale);

    // Act
    ChunkRectangles rectangles = Collect(piece, isStairs: false);

    // Assert: Rails and rungs as surfaces of their own, and all of the outside.
    // A very low ladder has no rungs.
    Assert.Equal(ladder.Rungs.Count > 0 ? [Material, Rung] : [Material], rectangles.BySurface.Keys);
    AssertCoversOutside([.. ladder.Rails, .. ladder.Rungs], rectangles);
  }

  /// <summary>
  /// Rectangles reach beyond the seams between two steps. If they only met there, single pixels would shine through, since
  /// rounding moves the edges of each rectangle a little.
  /// </summary>
  [Theory]
  [MemberData(nameof(Stairs))]
  public void Stairs_ReachBeyondTheSeamsBetweenSteps(float width, float length, float rise, int quarterTurns)
  {
    // Arrange
    LilPiece piece = Piece(width, length, rise, quarterTurns);
    StairsMeasures stairs = StairsMeasures.Of(piece.Scale);

    // Act
    List<LevelRectangle> rectangles = Collect(piece, isStairs: true).BySurface[Material];

    // Assert: At every seam, both flanks and the front reach beyond it.
    Vector3 across = Direction(NumVector3.UnitX), front = Direction(-NumVector3.UnitY);
    for (int step = 1; step < stairs.StepCount; step++)
    {
      float seam = step * stairs.Run, foot = step * stairs.Riser;
      foreach (float height in (float[])[0.1f, 0.5f, 0.9f])
      {
        AssertWellInside(new NumVector3(stairs.HalfWidth, seam, foot * height), across, "right flank");
        AssertWellInside(new NumVector3(-stairs.HalfWidth, seam, foot * height), -across, "left flank");
      }
      AssertWellInside(new NumVector3(0, seam, foot), front, "front");
    }

    Vector3 Direction(NumVector3 local) => LocalFrame.ToStrideBox(NumVector3.Zero, piece.Rotation, local - new NumVector3(0.5f), local + new NumVector3(0.5f)).Center;

    // Asserts that a spot in the local frame lies on a rectangle, away from the edges of it.
    void AssertWellInside(NumVector3 local, Vector3 normal, string what)
    {
      Vector3 spot = LocalFrame.ToStrideBox(piece.Position, piece.Rotation, local - new NumVector3(0.5f), local + new NumVector3(0.5f)).Center;
      Assert.True(rectangles.Any(rectangle =>
      {
        Vector3 offset = spot - rectangle.Center;
        return Vector3.Dot(rectangle.Normal, normal) > 0.9f && MathF.Abs(Vector3.Dot(offset, rectangle.Normal)) <= Slack
          && MathF.Abs(Vector3.Dot(offset, rectangle.Right)) <= rectangle.Width / 2 - Slack && MathF.Abs(Vector3.Dot(offset, rectangle.Up)) <= rectangle.Height / 2 - Slack;
      }), $"No {what} reaches beyond the seam at {local}.");
    }
  }

  /// <summary>
  /// Every step has its strip at the front of its top, over the full width, as deep as intended but at most a third of the step.
  /// </summary>
  /// <param name="length">Length of the stairs, meters.</param>
  /// <param name="depth">Expected depth of the strip, meters.</param>
  [Theory]
  [InlineData(5.1f, FeatureRectangles.EdgeDepth)]
  [InlineData(1.02f, 0.02f)]
  public void Stairs_HaveAStripAlongEveryFrontEdge(float length, float depth)
  {
    // Arrange: 17 steps, climbing to the north (Stride −Z).
    LilPiece piece = Piece(1, length, 3, 0);
    float run = length / 17;

    // Act
    List<LevelRectangle> strips = Collect(piece, isStairs: true).BySurface[Edge];

    // Assert: One strip per step, facing up, at the front edge and as deep as expected.
    Assert.Equal(17, strips.Count);
    for (int step = 0; step < strips.Count; step++)
    {
      BoundingBox bounds = strips[step].Bounds;
      Assert.Equal(Vector3.UnitY, strips[step].Normal);
      Assert.Equal(1.0f, bounds.Maximum.X - bounds.Minimum.X, Slack);
      Assert.Equal(-Position.Y - step * run, bounds.Maximum.Z, Slack);
      Assert.Equal(depth, bounds.Maximum.Z - bounds.Minimum.Z, Slack);
    }
  }

  /// <summary>
  /// Wide stairs have strips in several parts, none of them shorter than it is deep: the lines of the strip run along the longer
  /// side of each part. At this width, a cut at whole meters would leave 1 cm.
  /// </summary>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public void Stairs_PartsOfStripsRunAcrossTheClimb(int quarterTurns)
  {
    // Arrange
    const float width = 2.22f;
    LilPiece piece = Piece(width, 5.1f, 3, quarterTurns) with { Position = new NumVector3(3.9f, 3.9f, 0) };

    // Act
    List<LevelRectangle> strips = Collect(piece, isStairs: true).BySurface[Edge];

    // Assert: Every part as deep as a strip, and much longer across the climb.
    Assert.All(strips, strip =>
    {
      (float across, float along) = quarterTurns == 0 ? (strip.Width, strip.Height) : (strip.Height, strip.Width);
      Assert.Equal(FeatureRectangles.EdgeDepth, along, Slack);
      Assert.True(across > 10 * along, $"{strip} is too short.");
    });
    // Three parts per step, which overlap at both joints.
    Assert.Equal(17 * (width + 2 * ChunkRectangles.StripOverlap), strips.Sum(strip => MathF.Max(strip.Width, strip.Height)), 0.01f);
  }

  /// <summary>
  /// Rungs of a wide ladder are divided into parts, none of them shorter than it is thick, for the same reason as strips.
  /// </summary>
  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  public void Ladder_PartsOfRungsRunAcross(int quarterTurns)
  {
    // Arrange: 2.22 m between the rails.
    LilPiece piece = Piece(2.22f + 2 * LadderLayout.RailSize, 0.15f, 3, quarterTurns) with { Position = new NumVector3(3.9f, 3.9f, 0) };

    // Act
    List<LevelRectangle> rungs = Collect(piece, isStairs: false).BySurface[Rung];

    // Assert: Every part as thick as a rung, and much longer across.
    Assert.All(rungs, rung =>
    {
      Vector3 size = rung.Bounds.Maximum - rung.Bounds.Minimum;
      float across = quarterTurns == 0 ? size.X : size.Z, thickness = quarterTurns == 0 ? size.Z + size.Y : size.X + size.Y;
      Assert.Equal(LadderLayout.RungSize, thickness, Slack);
      Assert.True(across > 10 * thickness, $"{rung} is too short.");
    });
  }

  /// <summary>
  /// What can't be made of rectangles is refused, and nothing is added: features not along the axes or too high.
  /// </summary>
  /// <param name="isStairs">Stairs or a ladder.</param>
  /// <param name="height">Height, meters.</param>
  /// <param name="angle">Angle around the vertical.</param>
  [Theory]
  [InlineData(true, 3, 0.5f)]
  [InlineData(false, 3, 0.5f)]
  [InlineData(true, 1e9f, 0)]
  [InlineData(false, 1e9f, 0)]
  public void TryAdd_NotForRectangles_AddsNothing(bool isStairs, float height, float angle)
  {
    // Arrange
    var target = new ChunkRectangles();

    // Act + Assert: Refused, with nothing added.
    Assert.False(TryAdd(target, Piece(1, 5, height, angle), isStairs));
    Assert.Empty(target.BySurface);
  }

  /// <summary>
  /// A model with its pivot elsewhere is drawn at the same place: its box decides, not its pivot.
  /// </summary>
  /// <param name="isStairs">Stairs or a ladder.</param>
  /// <param name="quarterTurns">Quarter turns around the vertical.</param>
  [Theory]
  [InlineData(true, 0)]
  [InlineData(true, 1)]
  [InlineData(false, 0)]
  [InlineData(false, 3)]
  public void TryAdd_PivotElsewhere_DrawsTheSame(bool isStairs, int quarterTurns)
  {
    // Arrange: The same box with its pivot at the foot, and at the middle of the other end's top.
    LilPiece piece = Piece(1, 2, 3, quarterTurns);
    var pivot = new NumVector3(0, 2, 3);
    LilPiece moved = piece with { Position = piece.Position + NumVector3.Transform(pivot, piece.Rotation) };
    var feature = new FeaturePieceData(1, isStairs ? EnFeatureKind.Stairs : EnFeatureKind.Ladder, isStairs ? EnFeatureShape.Straight : EnFeatureShape.None, new PieceBox(new NumVector3(-0.5f, 0, 0) - pivot, new NumVector3(0.5f, 2, 3) - pivot), Material);
    var target = new ChunkRectangles();

    // Act
    Assert.True(isStairs ? FeatureRectangles.TryAddStairs(target, moved, feature) : FeatureRectangles.TryAddLadder(target, moved, feature), "Refused.");

    // Assert: The same rectangles.
    ChunkRectangles expected = Collect(piece, isStairs);
    Assert.Equal(expected.BySurface.Keys, target.BySurface.Keys);
    foreach ((string surface, List<LevelRectangle> rectangles) in expected.BySurface)
    {
      Assert.Equal(rectangles.Count, target.BySurface[surface].Count);
      Assert.All(rectangles.Zip(target.BySurface[surface]), pair =>
        Assert.True((pair.First.Center - pair.Second.Center).Length() < Slack && pair.First.Normal == pair.Second.Normal, $"{pair.Second} instead of {pair.First}."));
    }
  }
}
