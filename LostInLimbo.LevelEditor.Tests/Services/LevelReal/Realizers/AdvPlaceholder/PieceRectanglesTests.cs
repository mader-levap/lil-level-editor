using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Headless tests for <see cref="PieceRectangles"/> and <see cref="ChunkRectangles"/> on hand-made maps.
/// </summary>
public sealed class PieceRectanglesTests
{
  /// <summary>Slack for rounding, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Cell of the test panels.</summary>
  private static readonly LilPoint Cell = new(2, -3, 4);

  /// <summary>The six sides, each with its outward direction in the piece's frame.</summary>
  private static readonly (EnPieceSides Side, NumVector3 Outward)[] Sides =
  [
    (EnPieceSides.MinX, -NumVector3.UnitX), (EnPieceSides.MaxX, NumVector3.UnitX),
    (EnPieceSides.MinY, -NumVector3.UnitY), (EnPieceSides.MaxY, NumVector3.UnitY),
    (EnPieceSides.MinZ, -NumVector3.UnitZ), (EnPieceSides.MaxZ, NumVector3.UnitZ),
  ];

  /// <summary>One rectangle with its finish.</summary>
  private readonly record struct Finished(string Finish, LevelRectangle Rectangle);

  /// <summary>Every rectangle of some pieces, by finish, in order.</summary>
  private static List<Finished> Collect(LilMap map, IEnumerable<int> pieces)
  {
    var target = new ChunkRectangles();
    foreach (int index in pieces) Add(target, map, map.Pieces[index]);
    return target.BySurface.SelectMany(group => group.Value.Select(rectangle => new Finished(group.Key, rectangle))).ToList();
  }

  /// <summary>Adds a panel or filler as the realizer does.</summary>
  private static void Add(ChunkRectangles target, LilMap map, LilPiece piece)
  {
    if (piece.Source.Kind == EnPieceSource.Faces)
    {
      Assert.True(FacePieceReader.TryRead(map, piece, out FacePieceData? face, out string? problem), problem);
      Assert.True(PieceRectangles.TryAddFace(target, piece, face));
    }
    else
    {
      Assert.True(FillerPieceReader.TryRead(map, piece, out FillerPieceData? filler, out string? problem), problem);
      Assert.True(PieceRectangles.TryAddFiller(target, piece, filler));
    }
  }

  /// <summary>A map with one test panel (facade toward minus, wallpaper toward plus) and its rectangles.</summary>
  private static List<Finished> Panel(EnDimension axis, EnPieceSides hidden, string finishA = PanelMap.Facade, string finishB = PanelMap.Wallpaper)
  {
    var map = new PanelMap();
    return Collect(map.Map, [map.AddPanel(Cell, axis, finishA, finishB, hidden)]);
  }

  /// <summary>Component of a library vector along an axis.</summary>
  private static float Along(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>
  /// With only one side of a panel visible: a large side is one square in the finish of the way it faces; a rim is two
  /// strips beside each other, each in the finish of its half.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void Panel_OneSideVisible_DrawsThatSide(EnDimension axis)
  {
    const float half = PanelMap.Thickness / 2;
    float plane = Along(new NumVector3(Cell.X, Cell.Y, Cell.Z), axis);
    foreach ((EnPieceSides side, NumVector3 outward) in Sides)
    {
      // Act
      List<Finished> drawn = Panel(axis, EnPieceSides.All & ~side);

      // Assert: All face the side's direction, turned into the world.
      NumVector3 normal = NumVector3.Transform(outward, PanelMap.PanelRotation(axis));
      Assert.All(drawn, one => Assert.True((LevelCoordinates.ToLevelPosition(one.Rectangle.Normal) - normal).Length() < Tolerance, $"{side}"));
      if (side is EnPieceSides.MinY or EnPieceSides.MaxY)
      {
        // Assert: One square, half a thickness off the plane, in the finish of the side it faces.
        Finished large = Assert.Single(drawn);
        float across = Along(normal, axis);
        Assert.Equal(across > 0 ? PanelMap.Wallpaper : PanelMap.Facade, large.Finish);
        Assert.Equal((1.0f, 1.0f), (large.Rectangle.Width, large.Rectangle.Height));
        Assert.Equal(plane + across * half, Along(LevelCoordinates.ToLevelPosition(large.Rectangle.Center), axis), Tolerance);
      }
      else
      {
        // Assert: Side A's strip lies on the minus side of the plane, side B's on the plus side; each half as thick.
        Assert.Equal([PanelMap.Facade, PanelMap.Wallpaper], drawn.Select(one => one.Finish));
        Assert.Equal(plane - half / 2, Along(LevelCoordinates.ToLevelPosition(drawn[0].Rectangle.Center), axis), Tolerance);
        Assert.Equal(plane + half / 2, Along(LevelCoordinates.ToLevelPosition(drawn[1].Rectangle.Center), axis), Tolerance);
        Assert.All(drawn, one => Assert.Equal(half, one.Rectangle.Width * one.Rectangle.Height, Tolerance));
      }
    }
  }

  /// <summary>
  /// Hiding one side of a panel or filler takes away exactly the rectangles drawn when only that side is visible.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  [InlineData(null)]
  public void OneSideHidden_RemovesOnlyThatSide(EnDimension? panelAxis)
  {
    // Arrange: A panel, or a filler for null.
    List<Finished> Draw(EnPieceSides hidden)
    {
      if (panelAxis is { } axis) return Panel(axis, hidden);
      var map = new PanelMap();
      return Collect(map.Map, [map.AddFiller(new NumVector3(0.5f, 0, 0), new NumVector3(2, 0.1f, 0.3f), (PanelMap.Facade, PanelMap.Wallpaper, PanelMap.Wood), hidden)]);
    }
    List<Finished> all = Draw(EnPieceSides.None);

    foreach ((EnPieceSides side, _) in Sides)
    {
      // Act
      List<Finished> without = Draw(side), only = Draw(EnPieceSides.All & ~side);

      // Assert: Together, both draws have every rectangle exactly once.
      Assert.NotEmpty(only);
      Assert.Equal(all.Except(only), without);
      Assert.Equal(all.Count, without.Count + only.Count);
    }
    Assert.Empty(Draw(EnPieceSides.All));
  }

  /// <summary>
  /// A half without a finish takes the other half's on the rims, but not on its large side; without any finish it stays
  /// without.
  /// </summary>
  [Theory]
  [InlineData(PanelMap.Facade, PanelMap.None, PanelMap.Facade)]
  [InlineData(PanelMap.None, PanelMap.Wallpaper, PanelMap.Wallpaper)]
  [InlineData(PanelMap.None, PanelMap.None, PanelMap.None)]
  public void Panel_HalfWithoutFinish_RimTakesTheOther(string finishA, string finishB, string rim)
  {
    // Act: A panel on a Y face; there local +Y is side B.
    List<Finished> rims = Panel(EnDimension.Y, EnPieceSides.MinY | EnPieceSides.MaxY, finishA, finishB);
    Finished sideA = Assert.Single(Panel(EnDimension.Y, EnPieceSides.All & ~EnPieceSides.MinY, finishA, finishB));
    Finished sideB = Assert.Single(Panel(EnDimension.Y, EnPieceSides.All & ~EnPieceSides.MaxY, finishA, finishB));

    // Assert: Four rims of two strips each; the large sides keep their own finish.
    Assert.Equal(8, rims.Count);
    Assert.All(rims, one => Assert.Equal(rim, one.Finish));
    Assert.Equal((finishA, finishB), (sideA.Finish, sideB.Finish));
  }

  /// <summary>
  /// A filler's sides take the finish of the axis they face along.
  /// </summary>
  [Fact]
  public void Filler_SidesTakeTheFinishOfTheirAxis()
  {
    // Arrange
    var map = new PanelMap();
    int filler = map.AddFiller(new NumVector3(0.1f, 0.2f, 0.3f), new NumVector3(0.5f, 0.4f, 0.3f), (PanelMap.Facade, PanelMap.Wallpaper, PanelMap.Wood));

    // Act
    List<Finished> drawn = Collect(map.Map, [filler]);

    // Assert: Two sides per axis, facing both ways; the box is spanned by them.
    Assert.Equal(6, drawn.Count);
    foreach ((string finish, NumVector3 axis) in new[] { (PanelMap.Facade, NumVector3.UnitX), (PanelMap.Wallpaper, NumVector3.UnitY), (PanelMap.Wood, NumVector3.UnitZ) })
    {
      NumVector3[] normals = drawn.Where(one => one.Finish == finish).Select(one => LevelCoordinates.ToLevelPosition(one.Rectangle.Normal)).ToArray();
      Assert.Equal([-axis, axis], normals);
    }
    BoundingBox around = drawn.Aggregate(BoundingBox.Empty, (bounds, one) => BoundingBox.Merge(bounds, one.Rectangle.Bounds));
    Assert.True((around.Minimum - new Vector3(0.1f, 0.3f, -0.6f)).Length() < Tolerance, $"{around}");
    Assert.True((around.Maximum - new Vector3(0.6f, 0.6f, -0.2f)).Length() < Tolerance, $"{around}");
  }

  /// <summary>
  /// The corner of a room: two walls in line on two slabs, with a long filler along them. Counted by hand.
  /// </summary>
  [Fact]
  public void RoomCorner_MatchesHandCount()
  {
    // Arrange: The rims between neighbors are hidden, and the filler's sides at the wall and the slab.
    var map = new PanelMap();
    int[] pieces =
    [
      map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Wallpaper, EnPieceSides.MaxX),
      map.AddPanel(new LilPoint(1, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Wallpaper, EnPieceSides.MinX),
      map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Z, PanelMap.None, PanelMap.Wood, EnPieceSides.MaxX),
      map.AddPanel(new LilPoint(1, 0, 0), EnDimension.Z, PanelMap.None, PanelMap.Wood, EnPieceSides.MinX),
      map.AddFiller(new NumVector3(0, 0.1f, 0.1f), new NumVector3(2, 0.1f, 0.1f), (PanelMap.Facade, PanelMap.Wallpaper, PanelMap.Wood),
                    EnPieceSides.MinY | EnPieceSides.MinZ),
    ];

    // Act
    Dictionary<string, int> counts = Collect(map.Map, pieces).CountBy(one => one.Finish).ToDictionary();

    // Assert: A wall has 1 large side and 3 strips per finish. A slab has its wood side and 6 wood strips, and its bare
    // side. The filler has 2 ends, and 2 halves of its two long sides.
    Assert.Equal(2 * (1 + 3) + 2, counts[PanelMap.Facade]);
    Assert.Equal(2 * (1 + 3) + 2, counts[PanelMap.Wallpaper]);
    Assert.Equal(2 * (1 + 6) + 2, counts[PanelMap.Wood]);
    Assert.Equal(2, counts[PanelMap.None]);
    Assert.Equal(4, counts.Count);
  }

  /// <summary>
  /// The finishes come in the order of their keys, whatever the order of the pieces, and adding nothing makes no group.
  /// </summary>
  [Fact]
  public void BySurface_IsOrderedByKey()
  {
    // Arrange
    var map = new PanelMap();
    int first = map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Y, PanelMap.Wallpaper, PanelMap.Wood);
    int second = map.AddPanel(new LilPoint(1, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Facade);
    int third = map.AddPanel(new LilPoint(3, 0, 0), EnDimension.Y, PanelMap.None, PanelMap.None, EnPieceSides.All);
    var target = new ChunkRectangles();

    // Act
    foreach (int index in new[] { first, second, third }) Add(target, map.Map, map.Map.Pieces[index]);

    // Assert: In order of the keys; the hidden panel without a finish has no group.
    Assert.Equal([PanelMap.Facade, PanelMap.Wood, PanelMap.Wallpaper], target.BySurface.Keys);
  }

  /// <summary>
  /// A tilted panel and a filler far too long are refused, and leave nothing behind.
  /// </summary>
  [Fact]
  public void NotConvertible_AddsNothing()
  {
    // Arrange
    var map = new PanelMap();
    LilPiece panel = map.Map.Pieces[map.AddPanel(Cell, EnDimension.Y, PanelMap.Facade, PanelMap.Facade, rotation: NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f))];
    LilPiece filler = map.Map.Pieces[map.AddFiller(NumVector3.Zero, new NumVector3(1000, 1, 1), (PanelMap.Facade, PanelMap.Facade, PanelMap.Facade))];
    Assert.True(FacePieceReader.TryRead(map.Map, panel, out FacePieceData? face, out _));
    Assert.True(FillerPieceReader.TryRead(map.Map, filler, out FillerPieceData? data, out _));
    var target = new ChunkRectangles();

    // Act + Assert: Refused, with nothing added.
    Assert.False(PieceRectangles.TryAddFace(target, panel, face));
    Assert.False(PieceRectangles.TryAddFiller(target, filler, data));
    Assert.Empty(target.BySurface);
  }

  /// <summary>
  /// After each of many random edits, redrawing only the chunks the library stamped gives the same rectangles as drawing
  /// everything: a chunk's rectangles depend on nothing but its own pieces.
  /// </summary>
  [Fact]
  public void PartialRedraw_AfterRandomEdits_EqualsFullRedraw()
  {
    // Arrange: Pieces around the origin, in 3 × 2 × 2 chunks (16 × 16 × 4 m each).
    const long runId = 7;
    const int edits = 200;
    string[] finishes = [PanelMap.None, PanelMap.Facade, PanelMap.Wallpaper, PanelMap.Wood];
    var random = new Random(1);
    var map = new PanelMap();
    string AnyFinish() => finishes[random.Next(finishes.Length)];
    EnPieceSides AnySides() => (EnPieceSides)random.Next((int)EnPieceSides.All + 1);
    LilPoint AnyCell() => new(random.Next(-16, 32), random.Next(-16, 16), random.Next(-4, 4));

    var drawn = new Dictionary<SpaceChunk, List<Finished>>();
    DrawnLevel? level = null;
    int partial = 0;
    for (int edit = 0; edit < edits; edit++)
    {
      // Act: One to three changes, then a redraw of the planned chunks.
      map.Editor.BeginRevision();
      for (int change = random.Next(1, 4); change > 0; change--)
      {
        LilPoint cell = AnyCell();
        switch (random.Next(map.Map.Pieces.Count > 0 ? 4 : 2))
        {
          case 0:
            map.AddPanel(cell, (EnDimension)random.Next(3), AnyFinish(), AnyFinish(), AnySides());
            break;
          case 1:
            map.AddFiller(new NumVector3(cell.X + 0.1f, cell.Y, cell.Z), new NumVector3(2.5f, 0.1f, 0.1f), (AnyFinish(), AnyFinish(), AnyFinish()), AnySides());
            break;
          case 2:
            LilPiece gone = map.Map.Pieces[random.Next(map.Map.Pieces.Count)];
            map.Editor.RemovePieces(piece => ReferenceEquals(piece, gone));
            break;
          default:
            map.Editor.SetPieceHiddenSides(random.Next(map.Map.Pieces.Count), AnySides());
            break;
        }
      }
      map.Editor.MarkRealized();

      Dictionary<SpaceChunk, List<Finished>> full = PieceGrouping.Group(map.Map.Pieces)
        .ToDictionary(group => new SpaceChunk(group.SpaceId, group.ChunkKey), group => Collect(map.Map, group.PieceIndices));
      RedrawPlan plan = RedrawPlanner.Plan(level, runId, map.Map);
      if (plan.Kind == EnRedrawKind.Full) drawn = new Dictionary<SpaceChunk, List<Finished>>(full);
      foreach (SpaceChunk chunk in plan.Chunks)
      {
        partial++;
        drawn.Remove(chunk);
        if (full.TryGetValue(chunk, out List<Finished>? rectangles)) drawn[chunk] = rectangles;
      }
      level = new DrawnLevel(runId, map.Map.RealizedRevision, [1]);

      // Assert: The same chunks with the same rectangles.
      Assert.Equal(full.Keys.ToHashSet(), drawn.Keys.ToHashSet());
      foreach ((SpaceChunk chunk, List<Finished> expected) in full)
        Assert.True(expected.SequenceEqual(drawn[chunk]), $"Edit {edit}: {chunk} differs.");
    }
    // Assert: The plans were partial, and smaller than the whole level.
    Assert.InRange(partial, edits / 2, edits * 6);
  }
}
