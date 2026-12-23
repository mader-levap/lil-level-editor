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
/// Tests for <see cref="OpeningRectangles"/> and <see cref="OpeningParts"/>: what is drawn of doors and windows in walls of any
/// thickness. Everything is looked at in the piece's own frame: X = U, Z = V, Y across the wall.
/// </summary>
public sealed class OpeningRectanglesTests
{
  /// <summary>Lengths that rounding may add, meters.</summary>
  private const float Slack = 1e-4f;

  /// <summary>Pivot of the test pieces.</summary>
  private static readonly NumVector3 Pivot = new(2, 3, 4);

  /// <summary>Usual margins of a door: jambs, threshold and lintel.</summary>
  private static readonly LilInset DoorInset = new(0.1f, 0.115f, 0.1f, 0.1f);

  /// <summary>Usual margins of a window.</summary>
  private static readonly LilInset WindowInset = new(0.05f, 0.05f, 0.05f, 0.05f);

  /// <summary>
  /// Thicknesses of the test walls, meters: also thinner than anything sticks out of them, and barely thicker than a window frame.
  /// </summary>
  private static readonly float[] Depths = [0.005f, 0.05f, 0.0703f, 0.15f, 0.5f, 0.95f];

  /// <summary>A drawn rectangle in the piece's frame.</summary>
  /// <param name="SurfaceKey">Its surface.</param>
  /// <param name="Min">Minimum corner.</param>
  /// <param name="Max">Maximum corner.</param>
  /// <param name="Normal">Direction it faces.</param>
  private sealed record Drawn(string SurfaceKey, NumVector3 Min, NumVector3 Max, NumVector3 Normal);

  /// <summary>
  /// Kinds of openings in walls of every thickness: key, axis, thickness, protrusion, margins.
  /// </summary>
  public static TheoryData<string, EnDimension, float, float, LilInset> Openings
  {
    get
    {
      var data = new TheoryData<string, EnDimension, float, float, LilInset>();
      foreach (float depth in Depths)
      {
        foreach (EnDimension axis in (EnDimension[])[EnDimension.X, EnDimension.Y])
          data.Add(DebugAssetCatalog.DoorKey, axis, depth, 0.02f, DoorInset);
        data.Add(DebugAssetCatalog.DoorKey, EnDimension.Y, depth, 0.0f, DoorInset);
        data.Add(DebugAssetCatalog.DoorKey, EnDimension.Y, depth, 0.02f, new LilInset(0.0f, 0.0f, 0.2f, 0.1f));
        data.Add(DebugAssetCatalog.DoorKey, EnDimension.X, depth, 0.02f, new LilInset(0.1f, 0.05f, 0.1f, 0.0f));
        foreach (EnDimension axis in (EnDimension[])[EnDimension.X, EnDimension.Y, EnDimension.Z])
          data.Add(DebugAssetCatalog.WindowKey, axis, depth, 0.02f, WindowInset);
        data.Add(DebugAssetCatalog.WindowKey, EnDimension.Y, depth, 0.0f, WindowInset);
        data.Add(DebugAssetCatalog.WindowKey, EnDimension.Y, depth, 0.02f, new LilInset(0.0f, 0.1f, 0.004f, 0.0f));
        data.Add(DebugAssetCatalog.WindowKey, EnDimension.X, depth, 0.02f, new LilInset(0.05f, 0.0f, 0.05f, 0.2f));
        foreach (string key in (string[])[DebugAssetCatalog.WindowLeftKey, DebugAssetCatalog.WindowMiddleKey, DebugAssetCatalog.WindowRightKey])
          data.Add(key, EnDimension.X, depth, 0.02f, WindowInset);
      }
      return data;
    }
  }

  #region Helpers

  /// <summary>Finishes of a one-cell-wide opening: side A facade, side B wallpaper.</summary>
  private static OpeningFinishes FinishesOf(EnDimension axis, int rows) =>
    new(axis, 1, rows, 0.0f, 0.0f, Enumerable.Repeat(PanelMap.Facade, rows).ToArray(), Enumerable.Repeat(PanelMap.Wallpaper, rows).ToArray());

  /// <summary>An opening one cell wide; a door is two high.</summary>
  private static OpeningPieceData DataOf(string key, EnDimension axis, float depth, float protrusion, LilInset inset)
  {
    bool isDoor = key == DebugAssetCatalog.DoorKey;
    return new OpeningPieceData(1, isDoor ? EnOpeningKind.Doorway : EnOpeningKind.Window, 1.0f, isDoor ? 2.0f : 1.0f, depth, inset, protrusion,
                                FinishesOf(axis, isDoor ? 2 : 1));
  }

  /// <summary>Collects an opening's rectangles.</summary>
  private static ChunkRectangles Collect(string key, OpeningPieceData data, NumQuaternion? rotation = null)
  {
    var rectangles = new ChunkRectangles();
    var piece = new LilPiece { Position = Pivot, Rotation = rotation ?? PanelMap.PanelRotation(data.Finishes.Axis), Scale = new NumVector3(data.Width, 1, data.Height) };
    Assert.True(OpeningRectangles.TryAdd(rectangles, piece, key, data));
    return rectangles;
  }

  /// <summary>Collects an opening's rectangles in the piece's frame.</summary>
  private static Drawn[] Draw(string key, OpeningPieceData data)
  {
    NumQuaternion back = NumQuaternion.Conjugate(PanelMap.PanelRotation(data.Finishes.Axis));
    return Collect(key, data).BySurface.SelectMany(group => group.Value, (group, rectangle) =>
    {
      BoundingBox bounds = rectangle.Bounds;
      NumVector3 one = NumVector3.Transform(ToLibrary(bounds.Minimum) - Pivot, back), other = NumVector3.Transform(ToLibrary(bounds.Maximum) - Pivot, back);
      NumVector3 normal = NumVector3.Transform(ToLibrary(rectangle.Normal), back);
      return new Drawn(group.Key, NumVector3.Min(one, other), NumVector3.Max(one, other), new NumVector3(MathF.Round(normal.X), MathF.Round(normal.Y), MathF.Round(normal.Z)));
    }).ToArray();

    // Stride (x, y, z) = library (x, z, -y).
    static NumVector3 ToLibrary(Vector3 point) => new(point.X, -point.Z, point.Y);
  }

  /// <summary>Clear area of an opening: joined sides have no margin.</summary>
  private static (float MinX, float MaxX, float MinZ, float MaxZ) ClearOf(string key, OpeningPieceData data)
  {
    EnJoinedSides joined = DebugAssetCatalog.JoinedSides(key);
    return (joined.HasFlag(EnJoinedSides.MinU) ? 0.0f : data.Inset.MinU, data.Width - (joined.HasFlag(EnJoinedSides.MaxU) ? 0.0f : data.Inset.MaxU),
            data.Inset.MinV, data.Height - data.Inset.MaxV);
  }

  /// <summary>Whether a line from one point to another meets the front of a rectangle on its way.</summary>
  private static bool IsMet(Drawn rectangle, NumVector3 from, NumVector3 to)
  {
    float before = NumVector3.Dot(from - rectangle.Min, rectangle.Normal), after = NumVector3.Dot(to - rectangle.Min, rectangle.Normal);
    if (!(before > 0.0f) || !(after <= Slack)) return false;
    NumVector3 at = NumVector3.Lerp(from, to, Math.Clamp(before / (before - after), 0.0f, 1.0f));
    return at.X >= rectangle.Min.X - Slack && at.X <= rectangle.Max.X + Slack && at.Y >= rectangle.Min.Y - Slack && at.Y <= rectangle.Max.Y + Slack
           && at.Z >= rectangle.Min.Z - Slack && at.Z <= rectangle.Max.Z + Slack;
  }

  /// <summary>Whether two rectangles face the same way on one plane and overlap in more than an edge.</summary>
  private static bool IsOver(Drawn one, Drawn other)
  {
    if (one.Normal != other.Normal || MathF.Abs(NumVector3.Dot(one.Min - other.Min, one.Normal)) > Slack) return false;
    NumVector3 overlap = NumVector3.Min(one.Max, other.Max) - NumVector3.Max(one.Min, other.Min);
    return (one.Normal.X != 0 || overlap.X > Slack) && (one.Normal.Y != 0 || overlap.Y > Slack) && (one.Normal.Z != 0 || overlap.Z > Slack);
  }

  /// <summary>Whether a surface is wood with grain.</summary>
  private static bool IsWood(string surfaceKey) => surfaceKey is SurfacePatterns.DoorKey or SurfacePatterns.ThresholdKey or SurfacePatterns.WindowKey;

  #endregion

  /// <summary>
  /// The edges of the wall around an opening aren't drawn, so they must never be seen: whoever looks into the opening from any
  /// direction at a spot on such an edge sees a part of the opening first.
  /// </summary>
  [Theory]
  [MemberData(nameof(Openings))]
  public void Layout_ClosesTheBands(string key, EnDimension axis, float depth, float protrusion, LilInset inset)
  {
    // Arrange: Edges with a band, as start, direction along the edge and length.
    OpeningPieceData data = DataOf(key, axis, depth, protrusion, inset);
    (float minX, float maxX, float minZ, float maxZ) = ClearOf(key, data);
    var edges = new List<(NumVector3 From, NumVector3 Along)>();
    if (minX > 0.0f) edges.Add((NumVector3.Zero, new NumVector3(0, 0, data.Height)));
    if (maxX < data.Width) edges.Add((new NumVector3(data.Width, 0, 0), new NumVector3(0, 0, data.Height)));
    if (minZ > 0.0f) edges.Add((NumVector3.Zero, new NumVector3(data.Width, 0, 0)));
    if (maxZ < data.Height) edges.Add((new NumVector3(0, 0, data.Height), new NumVector3(data.Width, 0, 0)));
    // Beyond a joined side stands a neighbor, which isn't part of this.
    EnJoinedSides joined = DebugAssetCatalog.JoinedSides(key);
    float leftmost = joined.HasFlag(EnJoinedSides.MinU) ? 0.0f : float.NegativeInfinity, rightmost = joined.HasFlag(EnJoinedSides.MaxU) ? data.Width : float.PositiveInfinity;
    var random = new Random(1); // seeded, so a failure can be repeated
    int looked = 0;

    // Act
    Drawn[] drawn = Draw(key, data);

    for (int attempt = 0; attempt < 40_000; attempt++)
    {
      // From in front of the wall or from within the clear area to a spot on an edge.
      (NumVector3 start, NumVector3 along) = edges[random.Next(edges.Count)];
      NumVector3 spot = start + along * Between(0.002f, 0.998f) + new NumVector3(0, Between(-0.499f, 0.499f) * depth, 0);
      bool isWithin = random.Next(3) == 0;
      float reach = random.Next(2) == 0 ? 0.2f : 3.0f;
      NumVector3 eye = isWithin
        ? new NumVector3(Between(minX, maxX), Between(-0.5f, 0.5f) * depth, Between(minZ, maxZ))
        : new NumVector3(Math.Clamp(Between(-reach, data.Width + reach), leftmost, rightmost), (depth / 2 + protrusion + Between(0.001f, reach)) * (random.Next(2) * 2 - 1), Between(-reach, data.Height + reach));
      if (!isWithin)
      {
        // Around the opening the wall is in the way.
        float surface = MathF.CopySign(depth / 2, eye.Y);
        NumVector3 entry = NumVector3.Lerp(eye, spot, (eye.Y - surface) / (eye.Y - spot.Y));
        if (entry.X < 0 || entry.X > data.Width || entry.Z < 0 || entry.Z > data.Height) continue;
      }
      looked++;

      // Assert: Something is in the way.
      if (!drawn.Any(rectangle => IsMet(rectangle, eye, spot))) Assert.Fail($"The edge of the wall at {spot} can be seen from {eye}.");
    }
    Assert.True(looked > 2_000, $"Only {looked} looks.");

    float Between(float from, float to) => from + (to - from) * random.NextSingle();
  }

  /// <summary>
  /// Nobody can look through a band from one side of the wall to the other.
  /// </summary>
  [Theory]
  [MemberData(nameof(Openings))]
  public void Layout_BandsAreOpaque(string key, EnDimension axis, float depth, float protrusion, LilInset inset)
  {
    // Arrange
    OpeningPieceData data = DataOf(key, axis, depth, protrusion, inset);
    (float minX, float maxX, float minZ, float maxZ) = ClearOf(key, data);

    // Act
    Drawn[] drawn = Draw(key, data);

    // Assert: Every line through a band meets a rectangle, from both sides.
    const int steps = 60;
    for (int row = 0; row < steps; row++)
      for (int column = 0; column < steps; column++)
      {
        float x = (column + 0.5f) / steps * data.Width, z = (row + 0.5f) / steps * data.Height;
        if (x > minX && x < maxX && z > minZ && z < maxZ) continue;
        foreach (float side in (float[])[-1.0f, 1.0f])
          if (!drawn.Any(rectangle => IsMet(rectangle, new NumVector3(x, side, z), new NumVector3(x, -side, z)))) Assert.Fail($"Open at {x}, {z}.");
      }
  }

  /// <summary>
  /// Nothing reaches into the clear area or farther out of the wall than the protrusion. Beyond the piece, only something
  /// hidden behind a joint does: boards at a joined window, and a little of the reveal below the surface of the wall.
  /// </summary>
  [Theory]
  [MemberData(nameof(Openings))]
  public void Layout_StaysInItsBounds(string key, EnDimension axis, float depth, float protrusion, LilInset inset)
  {
    // Arrange
    OpeningPieceData data = DataOf(key, axis, depth, protrusion, inset);
    (float minX, float maxX, float minZ, float maxZ) = ClearOf(key, data);
    EnJoinedSides joined = DebugAssetCatalog.JoinedSides(key);
    float fromX = joined.HasFlag(EnJoinedSides.MinU) ? -OpeningParts.JointOverlap : 0.0f;
    float toX = data.Width + (joined.HasFlag(EnJoinedSides.MaxU) ? OpeningParts.JointOverlap : 0.0f);
    // What reaches into a joined neighbor must lie behind the front of its frame, or behind the surface of the wall.
    float neighbourFront = MathF.Max(depth / 2, MathF.Min(OpeningParts.WindowFrameDepth / 2, depth / 2 + protrusion));

    // Act
    Drawn[] drawn = Draw(key, data);

    // Assert: Inside the piece, not too far out of the wall, and outside the clear area.
    Assert.NotEmpty(drawn);
    Assert.All(drawn, rectangle =>
    {
      bool isBelowSurface = MathF.Max(-rectangle.Min.Y, rectangle.Max.Y) <= depth / 2 - OpeningParts.JointStep + Slack;
      float around = Slack + (!IsWood(rectangle.SurfaceKey) && isBelowSurface ? OpeningParts.RevealOverlap : 0.0f);
      Assert.True(rectangle.Min.X >= fromX - around && rectangle.Max.X <= toX + around && rectangle.Min.Z >= -around && rectangle.Max.Z <= data.Height + around,
                  $"{rectangle} leaves the piece.");
      Assert.True(MathF.Max(-rectangle.Min.Y, rectangle.Max.Y) <= depth / 2 + protrusion + Slack, $"{rectangle} sticks out of the wall.");
      bool isClear = rectangle.Max.X <= minX + Slack || rectangle.Min.X >= maxX - Slack || rectangle.Max.Z <= minZ + Slack || rectangle.Min.Z >= maxZ - Slack;
      Assert.True(isClear, $"{rectangle} reaches into the clear area.");
      Assert.True(rectangle.Normal.Y == 0 || !IsInJoinedNeighbour(rectangle) || MathF.Abs(rectangle.Min.Y) < neighbourFront - Slack, $"{rectangle} lies on the neighbour.");
    });

    bool IsInJoinedNeighbour(Drawn rectangle) => rectangle.Min.X < -Slack || rectangle.Max.X > data.Width + Slack;
  }

  /// <summary>
  /// Where rectangles lie over one another on one plane they look the same, or they would flicker: the same surface, and for wood
  /// the same board.
  /// </summary>
  [Theory]
  [MemberData(nameof(Openings))]
  public void Layout_NothingFlickers(string key, EnDimension axis, float depth, float protrusion, LilInset inset)
  {
    // Act
    Drawn[] drawn = Draw(key, DataOf(key, axis, depth, protrusion, inset));

    // Assert: No two that overlap look different.
    for (int one = 0; one < drawn.Length; one++)
      for (int other = 0; other < one; other++)
      {
        if (!IsOver(drawn[one], drawn[other])) continue;
        NumVector3 from = drawn[one].Min - drawn[other].Min, to = drawn[one].Max - drawn[other].Max;
        int moved = Enumerable.Range(0, 3).Count(at => MathF.Abs(from[at]) > Slack || MathF.Abs(to[at]) > Slack);
        Assert.True(drawn[one].SurfaceKey == drawn[other].SurfaceKey && (moved <= 1 || !IsWood(drawn[one].SurfaceKey)), $"{drawn[one]} and {drawn[other]} flicker.");
      }
  }

  /// <summary>
  /// The grain runs along every board, however deep the wall is: upright beside the opening, level above and below it. A
  /// rectangle's grain runs along its longer side. The ends of boards don't count.
  /// </summary>
  [Theory]
  [MemberData(nameof(Openings))]
  public void Layout_GrainRunsAlongTheBoards(string key, EnDimension axis, float depth, float protrusion, LilInset inset)
  {
    // Arrange
    OpeningPieceData data = DataOf(key, axis, depth, protrusion, inset);
    (float minX, float maxX, _, _) = ClearOf(key, data);

    // Act + Assert: Longer along the board than across.
    foreach (Drawn rectangle in Draw(key, data).Where(rectangle => IsWood(rectangle.SurfaceKey)))
    {
      NumVector3 size = rectangle.Max - rectangle.Min;
      bool isUpright = minX > 0 && rectangle.Max.X <= minX + Slack || maxX < data.Width && rectangle.Min.X >= maxX - Slack;
      if (rectangle.Normal.X != 0 && !isUpright || rectangle.Normal.Z != 0 && isUpright) continue;           // an end
      if (rectangle.Normal.X != 0 && rectangle.Max.Z <= OpeningParts.SillThickness + Slack && key != DebugAssetCatalog.DoorKey) continue; // an end of the sill
      if (rectangle.Normal.X != 0 && rectangle.SurfaceKey == SurfacePatterns.ThresholdKey) continue;          // an end of the threshold
      float along = isUpright ? size.Z : size.X, across = isUpright ? size.X + size.Y : size.Y + size.Z;
      Assert.True(along > 1.05f * across, $"The grain of {rectangle} runs across.");
    }
  }

  /// <summary>
  /// Casing and window frame have the same depth in every wall. In a thin wall the window frame sticks out, but not farther than
  /// the opening allows.
  /// </summary>
  /// <param name="depth">Thickness of the wall, meters.</param>
  /// <param name="frameDepth">Depth of the window frame, meters.</param>
  [Theory]
  [InlineData(0.01f, 0.05f)]
  [InlineData(0.05f, 0.07f)]
  [InlineData(0.15f, 0.07f)]
  [InlineData(0.5f, 0.07f)]
  [InlineData(0.95f, 0.07f)]
  public void Layout_FixedParts_IgnoreTheThickness(float depth, float frameDepth)
  {
    // Act
    IReadOnlyList<OpeningPart> window = OpeningParts.Layout(DebugAssetCatalog.WindowKey, DataOf(DebugAssetCatalog.WindowKey, EnDimension.Y, depth, 0.02f, WindowInset), true);
    IReadOnlyList<OpeningPart> door = OpeningParts.Layout(DebugAssetCatalog.DoorKey, DataOf(DebugAssetCatalog.DoorKey, EnDimension.Y, depth, 0.02f, DoorInset), true);

    // Assert: The window's jambs are as deep as its frame; the sill goes through the wall.
    OpeningPart[] jambs = window.Where(part => part.SurfaceKey == SurfacePatterns.WindowKey && part.Grain == EnDimension.Z).ToArray();
    Assert.Equal(2, jambs.Length);
    Assert.All(jambs, jamb =>
    {
      Assert.Equal(-frameDepth / 2, jamb.Min.Y, Slack);
      Assert.Equal(frameDepth / 2, jamb.Max.Y, Slack);
    });
    OpeningPart sill = Assert.Single(window, part => part.SurfaceKey == SurfacePatterns.WindowKey && part.Min.Z == 0.0f);
    Assert.Equal(OpeningParts.SillThickness, sill.Max.Z, Slack);
    Assert.Equal(depth + 0.04f, sill.Max.Y - sill.Min.Y, Slack);

    // Assert: The door has three boards of casing per side, 2 cm deep and set back 1 cm; the lining goes through the wall.
    OpeningPart[] casing = door.Where(part => part.SurfaceKey == SurfacePatterns.DoorKey && MathF.Abs(part.Min.Y + part.Max.Y) > Slack).ToArray();
    Assert.Equal(6, casing.Length);
    Assert.All(casing, board => Assert.Equal(0.02f, board.Max.Y - board.Min.Y, Slack));
    Assert.Equal([0.09f, 0.09f], casing.Where(board => board.Min.X == 0.0f).Select(board => MathF.Round(board.Max.X, 4)));
    Assert.Equal(2, door.Count(part => part.Grain == EnDimension.Z && MathF.Abs(part.Max.Y - part.Min.Y - depth) < Slack));
  }

  /// <summary>
  /// A window frame sticks out of a thin wall on both sides, with all its outer edges, so it covers the joint to the wall. When
  /// the opening allows nothing to stick out, it is as deep as the wall.
  /// </summary>
  /// <param name="protrusion">How far something may stick out of the wall, meters.</param>
  /// <param name="outer">Expected distance of the frame's front from the middle of the wall, meters.</param>
  [Theory]
  [InlineData(0.02f, 0.035f)]
  [InlineData(0.004f, 0.029f)]
  [InlineData(0.0f, 0.025f)]
  public void WindowFrame_ThinWall_SticksOut(float protrusion, float outer)
  {
    // Act
    Drawn[] frame = Draw(DebugAssetCatalog.WindowKey, DataOf(DebugAssetCatalog.WindowKey, EnDimension.Y, 0.05f, protrusion, WindowInset))
      .Where(rectangle => rectangle.Max.Z > OpeningParts.SillThickness + Slack).ToArray();

    // Assert: No reveal, and the edges beside and above the window reach from front to front.
    Assert.All(frame, rectangle => Assert.Equal(SurfacePatterns.WindowKey, rectangle.SurfaceKey));
    foreach (NumVector3 normal in (NumVector3[])[-NumVector3.UnitX, NumVector3.UnitX, NumVector3.UnitZ])
    {
      Drawn[] edge = frame.Where(rectangle => rectangle.Normal == normal && (normal.Z != 0 ? rectangle.Max.Z >= 1.0f - Slack
        : normal.X > 0 ? rectangle.Max.X >= 1.0f - Slack : rectangle.Min.X <= Slack)).ToArray();
      Assert.NotEmpty(edge);
      Assert.All(edge, rectangle => Assert.True(MathF.Abs(rectangle.Min.Y + outer) < Slack && MathF.Abs(rectangle.Max.Y - outer) < Slack, $"{rectangle} isn't {outer} deep."));
    }
  }

  /// <summary>
  /// Where threshold and casing stick out of the wall, no gap is left between them, although the casing is set back from the
  /// opening: the lining behind can't be seen there from anywhere.
  /// </summary>
  /// <param name="depth">Thickness of the wall, meters.</param>
  /// <param name="protrusion">How far they stick out, meters.</param>
  /// <param name="band">Width of the jambs, meters.</param>
  [Theory]
  [InlineData(0.05f, 0.02f, 0.1f)]
  [InlineData(0.15f, 0.02f, 0.1f)]
  [InlineData(0.5f, 0.02f, 0.1f)]
  [InlineData(0.15f, 0.005f, 0.1f)]
  [InlineData(0.15f, 0.02f, 0.012f)]
  public void Threshold_LeavesNoGapToTheCasing(float depth, float protrusion, float band)
  {
    // Arrange
    OpeningPieceData data = DataOf(DebugAssetCatalog.DoorKey, EnDimension.Y, depth, protrusion, DoorInset with { MinU = band, MaxU = band });
    float setback = MathF.Min(OpeningParts.CasingSetback, band * OpeningParts.MaxSetbackShare), outer = depth / 2 + protrusion;
    var random = new Random(1); // seeded, so a failure can be repeated

    // Act
    Drawn[] drawn = Draw(DebugAssetCatalog.DoorKey, data);

    // Assert: Something is always in the way.
    for (int attempt = 0; attempt < 20_000; attempt++)
    {
      // From in front of the door, also from below, to a spot just in front of the lining beside the threshold.
      float side = random.Next(2) * 2 - 1, reach = random.Next(2) == 0 ? 0.2f : 3.0f, offset = Between(0.02f, 0.98f) * setback;
      var spot = new NumVector3(random.Next(2) == 0 ? band - offset : 1.0f - band + offset, side * (depth / 2 + protrusion * 0.1f), Between(0.02f, 0.98f) * DoorInset.MinV);
      var eye = new NumVector3(Between(-reach, 1.0f + reach), side * (outer + Between(0.001f, reach)), Between(-reach, 2.0f + reach));
      if (!drawn.Any(rectangle => IsMet(rectangle, eye, spot))) Assert.Fail($"The gap at {spot} can be seen from {eye}.");
    }

    float Between(float from, float to) => from + (to - from) * random.NextSingle();
  }

  /// <summary>
  /// Around a window frame each half of the wall shows its own finish, on every axis: side A faces the smaller coordinate.
  /// </summary>
  [Theory]
  [InlineData(EnDimension.X)]
  [InlineData(EnDimension.Y)]
  [InlineData(EnDimension.Z)]
  public void Reveal_HasTheFinishOfItsSide(EnDimension axis)
  {
    // Act
    ChunkRectangles rectangles = Collect(DebugAssetCatalog.WindowKey, DataOf(DebugAssetCatalog.WindowKey, axis, 0.5f, 0.02f, WindowInset));

    // Assert: Facade only on side A, wallpaper only on side B.
    float plane = axis switch { EnDimension.X => Pivot.X, EnDimension.Y => Pivot.Y, _ => Pivot.Z };
    float NormalOf(Vector3 point) => axis switch { EnDimension.X => point.X, EnDimension.Y => -point.Z, _ => point.Y } - plane;
    Assert.All(rectangles.BySurface[PanelMap.Facade], rectangle => Assert.True(NormalOf(rectangle.Center) < 0, $"{rectangle} is on side B."));
    Assert.All(rectangles.BySurface[PanelMap.Wallpaper], rectangle => Assert.True(NormalOf(rectangle.Center) > 0, $"{rectangle} is on side A."));
    // The sill is wood, but a window in a slab has none.
    Assert.Equal(axis != EnDimension.Z, rectangles.BySurface[SurfacePatterns.WindowKey].Any(rectangle => MathF.Abs(NormalOf(rectangle.Center)) > 0.2f));
  }

  /// <summary>
  /// The sides of the reveal don't end where they meet the sill and the layer above, but inside them. If they only met there,
  /// rounding would let single pixels shine through.
  /// </summary>
  [Fact]
  public void Reveal_SidesEndInsideSillAndTop()
  {
    // Act
    Drawn[] sides = Draw(DebugAssetCatalog.WindowKey, DataOf(DebugAssetCatalog.WindowKey, EnDimension.Y, 0.5f, 0.02f, WindowInset))
      .Where(rectangle => !IsWood(rectangle.SurfaceKey) && rectangle.Normal.X != 0 && rectangle.Min.X is > Slack and < 1.0f - Slack).ToArray();

    // Assert: Per half of the wall and side of the window, from the bottom of the piece to its top.
    var columns = sides.GroupBy(side => (side.Normal.X, side.SurfaceKey)).ToArray();
    Assert.Equal(4, columns.Length);
    Assert.All(columns, column =>
    {
      Assert.Equal(0.0f, column.Min(side => side.Min.Z), Slack);
      Assert.Equal(1.0f, column.Max(side => side.Max.Z), Slack);
    });
  }

  /// <summary>
  /// Behind the joints between the reveal and the wall around it lies a strip, just below the surface, on both sides of the wall.
  /// Otherwise single pixels would shine through.
  /// </summary>
  [Fact]
  public void Reveal_ReachesBehindTheWallAround()
  {
    // Act
    Drawn[] drawn = Draw(DebugAssetCatalog.WindowKey, DataOf(DebugAssetCatalog.WindowKey, EnDimension.Y, 0.5f, 0.02f, WindowInset));

    // Assert: On both sides, a strip behind each joint, reaching beyond it both ways.
    foreach ((float side, string key) in new[] { (-1.0f, PanelMap.Facade), (1.0f, PanelMap.Wallpaper) })
      foreach ((float x, float z) in new[] { (-0.003f, 0.5f), (1.003f, 0.5f), (0.5f, 1.003f), (0.003f, 0.5f), (0.997f, 0.5f), (0.5f, 0.997f) })
      {
        const float behind = 0.25f - OpeningParts.JointStep;
        Assert.True(drawn.Any(strip => strip.SurfaceKey == key && strip.Normal.Y == side && MathF.Abs(strip.Min.Y - side * behind) < Slack
          && strip.Min.X <= x && strip.Max.X >= x && strip.Min.Z <= z && strip.Max.Z >= z), $"Nothing behind {x}, {z} on side {side}.");
      }
  }

  /// <summary>
  /// The reveal of a larger window takes the finish of the face beside it, also when the piece starts inside its rect; a side
  /// without a finish takes the other's.
  /// </summary>
  [Fact]
  public void Reveal_SeveralFinishes_FollowTheFaces()
  {
    // Arrange: 2 × 2 faces, cut 0.25 m at minimum U. Side A: facade, but wood at the upper right. Side B: bare, but wallpaper
    // at the lower left.
    var finishes = new OpeningFinishes(EnDimension.Y, 2, 2, 0.25f, 0.0f, [PanelMap.Facade, PanelMap.Facade, PanelMap.Facade, PanelMap.Wood],
                                       [PanelMap.Wallpaper, PanelMap.None, PanelMap.None, PanelMap.None]);
    var data = new OpeningPieceData(1, EnOpeningKind.Window, 1.75f, 2.0f, 0.5f, WindowInset, 0.02f, finishes);

    // Act
    Drawn[] drawn = Draw(DebugAssetCatalog.WindowKey, data);

    // Assert: Each spot has the finish of the face beside it, or of that face's other side.
    float right = 1.75f - OpeningParts.RevealThickness, top = 2.0f - OpeningParts.RevealThickness;
    Assert.Equal(PanelMap.Facade, FacingAt(right, -0.2f, 0.9f, -NumVector3.UnitX));
    Assert.Equal(PanelMap.Wood, FacingAt(right, -0.2f, 1.1f, -NumVector3.UnitX));
    Assert.Equal(PanelMap.Wood, FacingAt(right, 0.2f, 1.1f, -NumVector3.UnitX));
    Assert.Equal(PanelMap.Facade, FacingAt(0.7f, -0.2f, top, -NumVector3.UnitZ));
    Assert.Equal(PanelMap.Wood, FacingAt(0.8f, -0.2f, top, -NumVector3.UnitZ));
    Assert.Equal(PanelMap.Wallpaper, FacingAt(OpeningParts.RevealThickness, 0.2f, 0.9f, NumVector3.UnitX));
    Assert.Equal(PanelMap.Facade, FacingAt(OpeningParts.RevealThickness, 0.2f, 1.1f, NumVector3.UnitX));

    // Finish seen at a spot of the reveal that faces some way.
    string FacingAt(float x, float y, float z, NumVector3 normal) => Assert.Single(drawn.Where(rectangle => rectangle.Normal == normal
        && !IsWood(rectangle.SurfaceKey) && rectangle.Min.X <= x + Slack && rectangle.Max.X >= x - Slack && rectangle.Min.Y <= y && rectangle.Max.Y >= y
        && rectangle.Min.Z <= z + Slack && rectangle.Max.Z >= z - Slack)
      .Select(rectangle => rectangle.SurfaceKey).Distinct());
  }

  /// <summary>
  /// A piece that isn't aligned with the axes is refused, and nothing is added.
  /// </summary>
  [Fact]
  public void TryAdd_Turned_AddsNothing()
  {
    // Arrange
    var rectangles = new ChunkRectangles();
    var piece = new LilPiece { Rotation = NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, 0.5f), Scale = new NumVector3(1, 1, 2) };

    // Act
    bool isAdded = OpeningRectangles.TryAdd(rectangles, piece, DebugAssetCatalog.DoorKey, DataOf(DebugAssetCatalog.DoorKey, EnDimension.Y, 0.15f, 0.02f, DoorInset));

    // Assert: Refused, with nothing added.
    Assert.False(isAdded, "A turned piece can't be made of rectangles.");
    Assert.Empty(rectangles.BySurface);
  }

  /// <summary>
  /// Without margins a door has no parts at all.
  /// </summary>
  [Fact]
  public void Layout_NoMargins_NoParts() =>
    Assert.Empty(OpeningParts.Layout(DebugAssetCatalog.DoorKey, DataOf(DebugAssetCatalog.DoorKey, EnDimension.Y, 0.15f, 0.02f, default), true));

  /// <summary>
  /// A depth or protrusion that makes no sense is refused.
  /// </summary>
  [Theory]
  [InlineData(0.0f, 0.02f)]
  [InlineData(0.15f, -0.01f)]
  [InlineData(0.15f, float.NaN)]
  public void Layout_BadMeasures_Throws(float depth, float protrusion) =>
    Assert.Throws<ArgumentOutOfRangeException>(() => OpeningParts.Layout(DebugAssetCatalog.DoorKey, DataOf(DebugAssetCatalog.DoorKey, EnDimension.Y, depth, protrusion, DoorInset), true));
}
