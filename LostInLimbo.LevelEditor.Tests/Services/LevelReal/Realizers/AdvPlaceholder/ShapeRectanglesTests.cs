using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector2 = System.Numerics.Vector2;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Tests for <see cref="ShapeRectangles"/>: what is drawn of pieces made of boxes, in walls of any thickness.
/// Everything is looked at in the piece's own frame.
/// </summary>
public sealed class ShapeRectanglesTests
{
  /// <summary>Lengths that rounding may add, meters.</summary>
  private const float Slack = 1e-4f;

  /// <summary>Pivot of the test pieces.</summary>
  private static readonly NumVector3 Pivot = new(2, 3, 4);

  /// <summary>The three axes.</summary>
  private static readonly NumVector3[] Axes = [NumVector3.UnitX, NumVector3.UnitY, NumVector3.UnitZ];

  /// <summary>A drawn rectangle in the piece's frame.</summary>
  /// <param name="SurfaceKey">Its surface.</param>
  /// <param name="Min">Minimum corner.</param>
  /// <param name="Max">Maximum corner.</param>
  /// <param name="Normal">Direction it faces.</param>
  private sealed record Drawn(string SurfaceKey, NumVector3 Min, NumVector3 Max, NumVector3 Normal);

  /// <summary>
  /// The kinds of pieces in walls of every thickness, wooden (with grain) or plain: name, whether wooden, axis, thickness.
  /// </summary>
  public static TheoryData<string, bool, EnDimension, float> Pieces
  {
    get
    {
      var data = new TheoryData<string, bool, EnDimension, float>();
      foreach (string piece in (string[])["frame", "sill", "lining", "leaf", "threshold", "halves", "seam"])
        foreach (float thickness in (float[])[0.005f, 0.15f, 0.95f])
        {
          data.Add(piece, true, EnDimension.Y, thickness);
          data.Add(piece, false, EnDimension.X, thickness);
          data.Add(piece, true, EnDimension.Z, thickness);
        }
      return data;
    }
  }

  /// <summary>Lays out one of <see cref="Pieces"/>.</summary>
  private static PieceShape ShapeOf(string piece, bool isWooden, float thickness)
  {
    string material = isWooden ? SurfacePatterns.DoorKey : TestCatalogs.Concrete;
    var frame = new OpeningPieceData(1, new ThmClear(0.8f, 1.785f), new LilInset(0.1f, 0, 0.1f, 0.1f), 0, 0.02f, null, EnOpeningEdges.None, null, material, null, false);
    string other = isWooden ? SurfacePatterns.ThresholdKey : TestCatalogs.Wood;
    var gap = new SeamPieceData(new PieceBox(new NumVector3(0, -thickness / 2, 0), new NumVector3(1, thickness / 2, 0.115f)), EnDimension.Y, material, material);
    NumVector3 through = new(1, thickness, 1);
    return piece switch
    {
      "frame" => OpeningLayout.Layout(frame, NumVector3.One),
      "sill" => OpeningLayout.Layout(frame with { Clear = new ThmClear(0.9f, 0.9f), Frame = new LilInset(0.05f, 0.05f, 0.05f, 0.05f), MinY = -0.035f, MaxY = 0.035f }, NumVector3.One),
      "lining" => OpeningLayout.Layout(frame with { Closes = EnOpeningEdges.MinU | EnOpeningEdges.MaxU | EnOpeningEdges.MaxV, MinY = -0.5f, MaxY = 0.5f }, through),
      "leaf" => OpeningLayout.Layout(frame with { Anchor = NumVector2.Zero, MinY = -0.02f }, NumVector3.One),
      "threshold" => BoxLayout.Layout(gap),
      "halves" => BoxLayout.Layout(gap with { MaxMaterial = other }),
      _ => BoxLayout.Layout(new SeamPieceData(new PieceBox(new NumVector3(0, 0, -0.03f), new NumVector3(1, 0.01f, 0.03f)), EnDimension.Z, material, other)),
    };
  }

  /// <summary>Collects a shape's rectangles in the piece's frame.</summary>
  private static Drawn[] Draw(PieceShape shape, EnDimension axis)
  {
    NumQuaternion rotation = PanelMap.HalfPanelRotation(axis, true), back = NumQuaternion.Conjugate(rotation);
    var rectangles = new ChunkRectangles();
    Assert.True(ShapeRectangles.TryAdd(rectangles, new LilPiece { Position = Pivot, Rotation = rotation, Scale = NumVector3.One }, shape), "Refused.");
    return rectangles.BySurface.SelectMany(group => group.Value, (group, rectangle) =>
    {
      BoundingBox bounds = rectangle.Bounds;
      NumVector3 one = NumVector3.Transform(ToLibrary(bounds.Minimum) - Pivot, back), other = NumVector3.Transform(ToLibrary(bounds.Maximum) - Pivot, back);
      NumVector3 normal = NumVector3.Transform(ToLibrary(rectangle.Normal), back);
      return new Drawn(group.Key, NumVector3.Min(one, other), NumVector3.Max(one, other), new NumVector3(MathF.Round(normal.X), MathF.Round(normal.Y), MathF.Round(normal.Z)));
    }).ToArray();

    // Stride (x, y, z) = library (x, z, -y).
    static NumVector3 ToLibrary(Vector3 point) => new(point.X, -point.Z, point.Y);
  }

  /// <summary>Whether a point lies in or on a box.</summary>
  private static bool IsWithin(NumVector3 point, NumVector3 min, NumVector3 max) => Enumerable.Range(0, 3).All(axis => point[axis] >= min[axis] - Slack && point[axis] <= max[axis] + Slack);

  /// <summary>Whether two rectangles face the same way on one plane and overlap in more than an edge.</summary>
  private static bool IsOver(Drawn one, Drawn other)
  {
    if (one.Normal != other.Normal || MathF.Abs(NumVector3.Dot(one.Min - other.Min, one.Normal)) > Slack) return false;
    NumVector3 overlap = NumVector3.Min(one.Max, other.Max) - NumVector3.Max(one.Min, other.Min);
    return Enumerable.Range(0, 3).All(axis => one.Normal[axis] != 0 || overlap[axis] > Slack);
  }

  /// <summary>
  /// Every spot of a box's surface that doesn't lie against another box is drawn in the box's material, except for the underside
  /// of a seam, which lies on its surface. Everything drawn lies on the surface of a box, or just below it behind a joint.
  /// </summary>
  [Theory]
  [MemberData(nameof(Pieces))]
  public void TryAdd_DrawsTheSurfaceOfTheBoxes(string piece, bool isWooden, EnDimension axis, float thickness)
  {
    // Arrange
    PieceShape shape = ShapeOf(piece, isWooden, thickness);

    // Act
    Drawn[] drawn = Draw(shape, axis);

    // Assert: No spot is missing.
    const int steps = 11;
    int looked = 0;
    foreach (ShapeBox box in shape.Boxes)
      foreach (NumVector3 normal in Axes.SelectMany(direction => new[] { direction, -direction }))
        for (int step = 0; step < steps * steps; step++)
        {
          float along = (step % steps + 0.5f) / steps, across = (step / steps + 0.5f) / steps;
          NumVector3 share = normal.X != 0 ? new NumVector3(0, along, across) : normal.Y != 0 ? new NumVector3(along, 0, across) : new NumVector3(along, across, 0);
          NumVector3 spot = box.Min + (box.Max - box.Min) * (share + NumVector3.Max(normal, NumVector3.Zero));
          if (shape.Boxes.Any(other => other != box && IsWithin(spot + normal * 2 * Slack, other.Min, other.Max))) continue;
          if (piece == "seam" && normal == -NumVector3.UnitY) continue; // It lies on its surface; checked below.
          looked++;
          Assert.True(drawn.Any(rectangle => rectangle.SurfaceKey == box.Material && rectangle.Normal == normal && IsWithin(spot, rectangle.Min, rectangle.Max)), $"Nothing at {spot} toward {normal}.");
        }
    Assert.True(looked > 300, $"Only {looked} spots.");
    Assert.False(piece == "seam" && drawn.Any(rectangle => rectangle.Normal == -NumVector3.UnitY), "The underside of the seam was drawn.");

    // Assert: Nothing lies elsewhere.
    Assert.All(drawn, rectangle => Assert.True(shape.Boxes.Any(box =>
    {
      NumVector3 surface = NumVector3.Dot(rectangle.Normal, NumVector3.One) > 0 ? box.Max : box.Min;
      float below = NumVector3.Dot(surface - rectangle.Min, rectangle.Normal);
      return IsWithin(rectangle.Min, box.Min, box.Max) && IsWithin(rectangle.Max, box.Min, box.Max) && below > -Slack && below <= ShapeRectangles.JointStep + Slack;
    }), $"{rectangle} belongs to no box."));
  }

  /// <summary>
  /// Where rectangles lie over one another on one plane they look the same, or they would flicker: the same surface, and the
  /// same board.
  /// </summary>
  [Theory]
  [MemberData(nameof(Pieces))]
  public void TryAdd_NothingFlickers(string piece, bool isWooden, EnDimension axis, float thickness)
  {
    // Act
    Drawn[] drawn = Draw(ShapeOf(piece, isWooden, thickness), axis);

    // Assert: No two that overlap look different.
    for (int one = 0; one < drawn.Length; one++)
      for (int other = 0; other < one; other++)
      {
        if (!IsOver(drawn[one], drawn[other])) continue;
        NumVector3 from = drawn[one].Min - drawn[other].Min, to = drawn[one].Max - drawn[other].Max;
        int moved = Enumerable.Range(0, 3).Count(at => MathF.Abs(from[at]) > Slack || MathF.Abs(to[at]) > Slack);
        Assert.True(isWooden && drawn[one].SurfaceKey == drawn[other].SurfaceKey && moved <= 1, $"{drawn[one]} and {drawn[other]} flicker.");
      }
  }

  /// <summary>
  /// The grain runs along every wooden box, however deep the wall is: a rectangle's grain runs along its longer side. The ends
  /// of the boards don't count.
  /// </summary>
  [Theory]
  [MemberData(nameof(Pieces))]
  public void TryAdd_GrainRunsAlongTheBoards(string piece, bool isWooden, EnDimension axis, float thickness)
  {
    // Arrange
    PieceShape shape = ShapeOf(piece, isWooden, thickness);
    int checkedSides = 0;

    foreach (Drawn rectangle in Draw(shape, axis))
    {
      ShapeBox box = shape.Boxes.First(box => IsWithin(rectangle.Min, box.Min, box.Max) && IsWithin(rectangle.Max, box.Min, box.Max));
      NumVector3 whole = box.Max - box.Min, size = rectangle.Max - rectangle.Min, grain = whole.X > whole.Z ? NumVector3.UnitX : NumVector3.UnitZ;
      if (!isWooden || NumVector3.Dot(rectangle.Normal, grain) != 0) continue;

      // Assert: Longer along the board than across.
      float along = NumVector3.Dot(size, grain), across = NumVector3.Dot(size, NumVector3.One) - along;
      Assert.True(along > 1.05f * across, $"The grain of {rectangle} runs across.");
      checkedSides++;
    }
    Assert.True(!isWooden || checkedSides >= 4, $"Only {checkedSides} sides.");
  }

  /// <summary>
  /// A piece that isn't aligned with the axes is refused, and nothing is added.
  /// </summary>
  [Fact]
  public void TryAdd_Turned_AddsNothing()
  {
    // Arrange
    var rectangles = new ChunkRectangles();
    var piece = new LilPiece { Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f), Scale = NumVector3.One };

    // Act
    bool isAdded = ShapeRectangles.TryAdd(rectangles, piece, ShapeOf("frame", true, 0.15f));

    // Assert: Refused, with nothing added.
    Assert.False(isAdded, "A turned piece can't be made of rectangles.");
    Assert.Empty(rectangles.BySurface);
  }
}
