using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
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

  /// <summary>Catalog of the test pieces.</summary>
  private static readonly ThmCatalog Catalog = TestCatalogs.Surfaces();

  /// <summary>The six sides, each with its outward direction in the piece's frame.</summary>
  private static readonly (EnPieceSides Side, NumVector3 Outward)[] Sides =
  [
    (EnPieceSides.MinX, -NumVector3.UnitX), (EnPieceSides.MaxX, NumVector3.UnitX),
    (EnPieceSides.MinY, -NumVector3.UnitY), (EnPieceSides.MaxY, NumVector3.UnitY),
    (EnPieceSides.MinZ, -NumVector3.UnitZ), (EnPieceSides.MaxZ, NumVector3.UnitZ),
  ];

  /// <summary>One rectangle with its material.</summary>
  private readonly record struct Finished(string Finish, LevelRectangle Rectangle);

  /// <summary>Every rectangle of some pieces, by material, in order.</summary>
  private static List<Finished> Collect(LilMap map, IEnumerable<int> pieces)
  {
    var target = new ChunkRectangles();
    foreach (int index in pieces) Add(target, map, map.Pieces[index]);
    return target.BySurface.SelectMany(group => group.Value.Select(rectangle => new Finished(group.Key, rectangle))).ToList();
  }

  /// <summary>Adds a piece as the realizer does.</summary>
  private static void Add(ChunkRectangles target, LilMap map, LilPiece piece) => Assert.True(PieceRectangles.TryAdd(target, piece, Read(map, piece)));

  /// <summary>Reads a piece with the catalog of its asset.</summary>
  private static SurfacePieceData Read(LilMap map, LilPiece piece)
  {
    Assert.True(SurfacePieceReader.TryRead(map, piece, Catalog.Assets.Assets[map.Strings[piece.AssetKey]], out SurfacePieceData? data, out string? problem), problem);
    return data;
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

  /// <summary>World bounds of rectangles, library frame.</summary>
  private static (NumVector3 Min, NumVector3 Max) BoundsOf(IEnumerable<Finished> drawn)
  {
    BoundingBox around = drawn.Aggregate(BoundingBox.Empty, (bounds, one) => BoundingBox.Merge(bounds, one.Rectangle.Bounds));
    NumVector3 a = LevelCoordinates.ToLevelPosition(around.Minimum), b = LevelCoordinates.ToLevelPosition(around.Maximum);
    return (NumVector3.Min(a, b), NumVector3.Max(a, b));
  }

  /// <summary>Area of rectangles, square meters.</summary>
  private static float AreaOf(IEnumerable<Finished> drawn) => drawn.Sum(one => one.Rectangle.Width * one.Rectangle.Height);

  /// <summary>
  /// With only one side of a panel visible: a large side is one square in the material of the way it faces, half a thickness off
  /// the plane. A narrow side is never drawn, also when it isn't marked as hidden.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void Panel_OneSideVisible_DrawsOnlyLargeSides(EnDimension axis)
  {
    float plane = Along(new NumVector3(Cell.X, Cell.Y, Cell.Z), axis);
    foreach ((EnPieceSides side, NumVector3 outward) in Sides)
    {
      // Act
      List<Finished> drawn = Panel(axis, EnPieceSides.All & ~side);

      // Assert: Nothing for a narrow side.
      if (side is not (EnPieceSides.MinY or EnPieceSides.MaxY))
      {
        Assert.Empty(drawn);
        continue;
      }

      // Assert: One square that faces the side's direction, turned into the world, in the material of that way.
      NumVector3 normal = NumVector3.Transform(outward, PanelMap.PanelRotation(axis));
      Finished large = Assert.Single(drawn);
      Assert.True((LevelCoordinates.ToLevelPosition(large.Rectangle.Normal) - normal).Length() < Tolerance, $"{side}");
      float across = Along(normal, axis);
      Assert.Equal(across > 0 ? PanelMap.Wallpaper : PanelMap.Facade, large.Finish);
      Assert.Equal((1.0f, 1.0f), (large.Rectangle.Width, large.Rectangle.Height));
      Assert.Equal(plane + across * PanelMap.Thickness / 2, Along(LevelCoordinates.ToLevelPosition(large.Rectangle.Center), axis), Tolerance);
    }
  }

  /// <summary>
  /// A half panel is its surface alone, in its material: it goes through the pivot, faces the side it shows itself to, and is as
  /// large as its scale, from the pivot along the panel's own axes.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X, false)]
  [InlineData(EnDimension.X, true)]
  [InlineData(EnDimension.Y, false)]
  [InlineData(EnDimension.Y, true)]
  [InlineData(EnDimension.Z, false)]
  [InlineData(EnDimension.Z, true)]
  public void HalfPanel_DrawsItsSurface(EnDimension axis, bool isTowardPlus)
  {
    // Arrange: A stretched one, whose plane lies between two cells' planes.
    const float width = 2.5f, height = 0.3f;
    var pivot = new NumVector3(1.1f, -2.4f, 3.7f);
    var map = new PanelMap();
    int piece = map.AddHalfPanel(pivot, axis, isTowardPlus, width, height, PanelMap.Wood);

    // Act
    List<Finished> drawn = Collect(map.Map, [piece]);

    // Assert: All face the same way, in the panel's material.
    NumVector3 normal = isTowardPlus ? Unit(axis) : -Unit(axis);
    Assert.All(drawn, one => Assert.True((LevelCoordinates.ToLevelPosition(one.Rectangle.Normal) - normal).Length() < Tolerance, $"Faces {one.Rectangle.Normal}."));
    Assert.All(drawn, one => Assert.Equal(PanelMap.Wood, one.Finish));

    // Assert: They fill the rectangle between the pivot and the opposite corner, without overlapping.
    NumVector3 opposite = pivot + NumVector3.Transform(new NumVector3(width, 0, height), PanelMap.HalfPanelRotation(axis, isTowardPlus));
    (NumVector3 min, NumVector3 max) = BoundsOf(drawn);
    Assert.True((min - NumVector3.Min(pivot, opposite)).Length() < Tolerance, $"From {min}.");
    Assert.True((max - NumVector3.Max(pivot, opposite)).Length() < Tolerance, $"To {max}.");
    Assert.Equal(width * height, AreaOf(drawn), 1e-4f);
  }

  /// <summary>Unit vector of a library axis.</summary>
  private static NumVector3 Unit(EnDimension axis) => axis switch
  {
    EnDimension.X => NumVector3.UnitX,
    EnDimension.Y => NumVector3.UnitY,
    _ => NumVector3.UnitZ,
  };

  /// <summary>
  /// A half panel only disappears when its surface is hidden.
  /// </summary>
  [Fact]
  public void HalfPanel_FollowsOnlyItsSurfacesMark()
  {
    foreach ((EnPieceSides side, _) in Sides)
    {
      // Arrange
      var map = new PanelMap();
      int hidden = map.AddHalfPanel(NumVector3.Zero, EnDimension.Y, true, 1, 1, PanelMap.Wood, side);

      // Act + Assert
      Assert.True((Collect(map.Map, [hidden]).Count == 0) == (side == EnPieceSides.MaxY), $"{side}");
    }
  }

  /// <summary>
  /// The free end of a wall: its panel leaves the end open, and two strips, one per side of the wall, close it. Together they
  /// are the outline of the wall there.
  /// </summary>
  [Fact]
  public void WallEnd_IsClosedByItsStrips()
  {
    // Arrange: A wall across Y with its end at X = 1; the strips face plus X, so their local X runs toward minus Y.
    const float half = PanelMap.Thickness / 2;
    var map = new PanelMap();
    int wall = map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Wallpaper);
    int stripA = map.AddHalfPanel(new NumVector3(1, 0, 0), EnDimension.X, true, half, 1, PanelMap.Facade);
    int stripB = map.AddHalfPanel(new NumVector3(1, half, 0), EnDimension.X, true, half, 1, PanelMap.Wallpaper);

    // Act
    List<Finished> panel = Collect(map.Map, [wall]), all = Collect(map.Map, [wall, stripA, stripB]);
    Finished[] end = all.Where(one => one.Rectangle.Normal == Vector3.UnitX).ToArray();

    // Assert: The end is as large as the wall is thick, with the materials of its two sides.
    Assert.DoesNotContain(panel, one => one.Rectangle.Normal == Vector3.UnitX);
    Assert.Equal(PanelMap.Thickness, AreaOf(end), Tolerance);
    foreach ((string material, float from) in new[] { (PanelMap.Facade, -half), (PanelMap.Wallpaper, 0.0f) })
    {
      (NumVector3 min, NumVector3 max) = BoundsOf(end.Where(one => one.Finish == material));
      Assert.True((min - new NumVector3(1, from, 0)).Length() < Tolerance, $"{material} from {min}.");
      Assert.True((max - new NumVector3(1, from + half, 1)).Length() < Tolerance, $"{material} to {max}.");
    }
  }

  /// <summary>
  /// Hiding one large side of a panel or any side of a filler takes away exactly the rectangles drawn when only that side is
  /// visible.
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
      if (panelAxis != null && side is not (EnPieceSides.MinY or EnPieceSides.MaxY)) continue;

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
  /// A filler's sides take the material of the axis they face along.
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
    // Arrange: Hidden are the filler's sides at the wall and the slab.
    var map = new PanelMap();
    int[] pieces =
    [
      map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Wallpaper),
      map.AddPanel(new LilPoint(1, 0, 0), EnDimension.Y, PanelMap.Facade, PanelMap.Wallpaper),
      map.AddPanel(new LilPoint(0, 0, 0), EnDimension.Z, PanelMap.None, PanelMap.Wood),
      map.AddPanel(new LilPoint(1, 0, 0), EnDimension.Z, PanelMap.None, PanelMap.Wood),
      map.AddFiller(new NumVector3(0, 0.1f, 0.1f), new NumVector3(2, 0.1f, 0.1f), (PanelMap.Facade, PanelMap.Wallpaper, PanelMap.Wood),
                    EnPieceSides.MinY | EnPieceSides.MinZ),
    ];

    // Act
    Dictionary<string, int> counts = Collect(map.Map, pieces).CountBy(one => one.Finish).ToDictionary();

    // Assert: A wall has 1 large side per material. A slab has its wood side and its bare side. The filler has 2 ends, and
    // 2 halves of its two long sides.
    Assert.Equal(2 + 2, counts[PanelMap.Facade]);
    Assert.Equal(2 + 2, counts[PanelMap.Wallpaper]);
    Assert.Equal(2 + 2, counts[PanelMap.Wood]);
    Assert.Equal(2, counts[PanelMap.None]);
    Assert.Equal(4, counts.Count);
  }

  /// <summary>
  /// The materials come in the order of their keys, whatever the order of the pieces, and adding nothing makes no group.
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

    // Assert: In order of the keys; the hidden panel without a material has no group.
    Assert.Equal([PanelMap.Facade, PanelMap.Wood, PanelMap.Wallpaper], target.BySurface.Keys);
  }

  /// <summary>
  /// A tilted panel, a tilted half panel and a filler far too long are refused, and leave nothing behind.
  /// </summary>
  [Fact]
  public void NotConvertible_AddsNothing()
  {
    // Arrange
    var map = new PanelMap();
    LilPiece panel = map.Map.Pieces[map.AddPanel(Cell, EnDimension.Y, PanelMap.Facade, PanelMap.Facade, rotation: NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f))];
    LilPiece filler = map.Map.Pieces[map.AddFiller(NumVector3.Zero, new NumVector3(1000, 1, 1), (PanelMap.Facade, PanelMap.Facade, PanelMap.Facade))];
    LilPiece half = map.Map.Pieces[map.AddHalfPanel(NumVector3.Zero, EnDimension.Y, true, 1, 1, PanelMap.Facade)];
    half.Rotation = panel.Rotation;
    var target = new ChunkRectangles();

    // Act + Assert: Refused, with nothing added.
    Assert.All([panel, half, filler], piece => Assert.False(PieceRectangles.TryAdd(target, piece, Read(map.Map, piece))));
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
            if (random.Next(2) == 0) map.AddPanel(cell, (EnDimension)random.Next(3), AnyFinish(), AnyFinish(), AnySides());
            else map.AddHalfPanel(new NumVector3(cell.X, cell.Y, cell.Z), (EnDimension)random.Next(3), random.Next(2) == 0, 1.5f, 0.1f, AnyFinish(), AnySides());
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
