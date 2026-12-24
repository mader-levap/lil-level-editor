using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Checks the library's hidden sides against what the editor really draws: the library assumes how much a door or window
/// frame covers, and a smaller frame would leave a hole. Uses generated rooms, but checks a rule instead of a stored result.
/// </summary>
public sealed class HiddenSidesCoverageTests
{
  /// <summary>Longest wait for one generation step.</summary>
  private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);

  /// <summary>Lengths the library counts as nothing, with slack for rounding, meters.</summary>
  private const float Slack = 0.0012f;

  /// <summary>How far in front of a side is looked for something covering it, meters; above <see cref="Slack"/>.</summary>
  private const float Step = 0.002f;

  /// <summary>Spots looked at along each edge of a rectangle.</summary>
  private const int SpotsPerEdge = 9;

  /// <summary>
  /// Everything drawn that can cover a side (solid boxes with the key of their piece, and visible rectangles), and the
  /// rectangles left out as hidden.
  /// </summary>
  private sealed record DrawnGeometry(List<(BoundingBox Box, string Key)> Boxes, List<LevelRectangle> Visible, List<LevelRectangle> Hidden);

  /// <summary>
  /// Every spot of every hidden side lies against a drawn wall, filler or frame, or on another rectangle that is drawn there.
  /// </summary>
  [Fact(Skip = "Wall fill, rim strips and the pieces of doors and windows aren't drawn yet, and they cover sides too.")]
  public void HiddenSides_AreCoveredByWhatIsDrawn()
  {
    // Arrange: Keys of the openings that some hidden side can't do without.
    var neededOpenings = new HashSet<string>();
    int hidden = 0;

    for (int seed = 0; seed < 6; seed++)
    {
      foreach (LilMap map in Steps($"coverage-{seed}"))
      {
        DrawnGeometry drawn = Draw(map);
        hidden += drawn.Hidden.Count;
        foreach (LevelRectangle side in drawn.Hidden)
        {
          (BoundingBox Box, string Key)[] near = drawn.Boxes.Where(entry => Touches(entry.Box, side)).ToArray();
          LevelRectangle[] onPlane = drawn.Visible.Where(other => IsOnPlaneOf(other, side)).ToArray();
          foreach (Vector3 spot in Spots(side))
          {
            // Act
            string[] covering = near.Where(entry => Contains(entry.Box, spot + side.Normal * Step)).Select(entry => entry.Key).ToArray();
            bool isOwned = onPlane.Any(other => Contains(other.Bounds, spot));

            // Assert: Something covers the spot. Not Assert.True: it would put the message together for every spot.
            if (covering.Length == 0 && !isOwned) Assert.Fail($"Seed {seed}: nothing covers {spot} on the hidden side {side}.");
            if (!isOwned && covering.All(DebugAssetCatalog.IsOpeningPiece)) neededOpenings.UnionWith(covering);
          }
        }
      }
    }

    // Assert: The rooms had what is to be checked.
    Assert.True(hidden > 1000, $"Only {hidden} hidden rectangles.");
    Assert.Superset(new HashSet<string> { DebugAssetCatalog.DoorKey, DebugAssetCatalog.WindowKey, DebugAssetCatalog.WindowLeftKey, DebugAssetCatalog.WindowRightKey },
                    neededOpenings);
  }

  /// <summary>
  /// Generates a room step by step.
  /// </summary>
  /// <param name="seed">Seed.</param>
  /// <returns>The map after every step that has pieces.</returns>
  private static IEnumerable<LilMap> Steps(string seed)
  {
    var service = new LevelGenService();
    do
    {
      Assert.True(service.Step(PropMain.Default with { TextSeed = seed }));
      var clock = Stopwatch.StartNew();
      while (service.Status().Result == EnGenResult.Running)
      {
        Assert.True(clock.Elapsed < StepTimeout, "The step did not end in time.");
        Thread.Sleep(1);
      }
      if (service.World()?.Map is { Pieces.Count: > 0 } map) yield return map;
    }
    while (service.Status().Result == EnGenResult.Paused);
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
  }

  /// <summary>
  /// Lays out a map's walls, slabs, fillers and frames with the editor's own code.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>What is drawn, and the rectangles left out.</returns>
  private static DrawnGeometry Draw(LilMap map)
  {
    var boxes = new List<(BoundingBox, string)>();
    ChunkRectangles visible = new(), all = new();
    foreach (LilPiece piece in map.Pieces)
    {
      string key = PieceKeys.Resolve(map, piece);
      LilPiece whole = new()
      {
        AssetKey = piece.AssetKey, SpaceId = piece.SpaceId, Position = piece.Position, Rotation = piece.Rotation, Scale = piece.Scale,
        Source = piece.Source, Materials = piece.Materials, HiddenSides = EnPieceSides.None,
      };
      if (DebugAssetCatalog.IsFacePiece(key))
      {
        Assert.True(FacePieceReader.TryRead(map, piece, out FacePieceData? face, out string? problem), problem);
        Assert.True(PieceRectangles.TryAddFace(visible, piece, face) && PieceRectangles.TryAddFace(all, whole, face));
        FaceBoxes halves = FaceBoxLayout.Layout(piece.Position, piece.Rotation, face.Face.Axis, face.Thickness);
        boxes.Add((BoundsOf(halves.SideA), key));
        boxes.Add((BoundsOf(halves.SideB), key));
      }
      else if (DebugAssetCatalog.IsFillerPiece(key))
      {
        Assert.True(FillerPieceReader.TryRead(map, piece, out FillerPieceData? filler, out string? problem), problem);
        Assert.True(PieceRectangles.TryAddFiller(visible, piece, filler) && PieceRectangles.TryAddFiller(all, whole, filler));
        boxes.Add((BoundsOf(FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale)), key));
      }
      else if (DebugAssetCatalog.IsOpeningPiece(key))
      {
        Assert.True(OpeningPieceReader.TryRead(map, piece, out OpeningPieceData? opening, out string? problem), problem);
        // That these parts can't be looked behind is tested in OpeningRectanglesTests.
        IReadOnlyList<OpeningPart> parts = OpeningParts.Layout(key, opening, FaceBoxLayout.IsSideBAtMaxY(piece.Rotation, opening.Finishes.Axis));
        boxes.AddRange(parts.Select(part => (BoundsOf(LocalFrame.ToStrideBox(piece.Position, piece.Rotation, part.Min, part.Max)), key)));
      }
    }
    List<LevelRectangle> drawn = visible.BySurface.Values.SelectMany(group => group).ToList();
    var left = drawn.ToHashSet();
    return new DrawnGeometry(boxes, drawn, all.BySurface.Values.SelectMany(group => group).Where(rectangle => !left.Contains(rectangle)).ToList());
  }

  /// <summary>World bounds of a box turned by quarter turns.</summary>
  private static BoundingBox BoundsOf(LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    return bounds;
  }

  /// <summary>Spots spread evenly over a rectangle, the outermost just inside its edges.</summary>
  private static IEnumerable<Vector3> Spots(LevelRectangle side)
  {
    for (int row = 0; row < SpotsPerEdge; row++)
      for (int column = 0; column < SpotsPerEdge; column++)
        yield return side.Center + side.Right * Offset(column, side.Width) + side.Up * Offset(row, side.Height);

    static float Offset(int index, float size) => (index / (SpotsPerEdge - 1.0f) - 0.5f) * (size - 2 * Math.Min(Slack, size / 4));
  }

  /// <summary>Whether a box contains a point, up to the slack.</summary>
  private static bool Contains(BoundingBox box, Vector3 point) =>
    point.X >= box.Minimum.X - Slack && point.X <= box.Maximum.X + Slack && point.Y >= box.Minimum.Y - Slack && point.Y <= box.Maximum.Y + Slack
    && point.Z >= box.Minimum.Z - Slack && point.Z <= box.Maximum.Z + Slack;

  /// <summary>Whether a box can contain spots just in front of a rectangle.</summary>
  private static bool Touches(BoundingBox box, LevelRectangle side)
  {
    BoundingBox around = side.Bounds;
    return box.Minimum.X <= around.Maximum.X + 2 * Step && box.Maximum.X >= around.Minimum.X - 2 * Step
           && box.Minimum.Y <= around.Maximum.Y + 2 * Step && box.Maximum.Y >= around.Minimum.Y - 2 * Step
           && box.Minimum.Z <= around.Maximum.Z + 2 * Step && box.Maximum.Z >= around.Minimum.Z - 2 * Step;
  }

  /// <summary>Whether two rectangles face the same way on one plane.</summary>
  private static bool IsOnPlaneOf(LevelRectangle other, LevelRectangle side) =>
    other.Normal == side.Normal && MathF.Abs(Vector3.Dot(other.Center - side.Center, side.Normal)) <= Slack;
}
