using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Checks what the library leaves out against what the editor really draws: hidden sides, and the wall's edges around doors and
/// windows. The library assumes how much a frame covers, and a smaller one would leave a hole. Uses generated rooms, but checks a rule instead of a stored result.
/// </summary>
public sealed class HiddenSidesCoverageTests
{
  /// <summary>Lengths the library counts as nothing, with slack for rounding, meters.</summary>
  private const float Slack = 0.0012f;

  /// <summary>How far in front of a side is looked for something covering it, meters; above <see cref="Slack"/>.</summary>
  private const float Step = 0.002f;

  /// <summary>Spots looked at along each edge of a rectangle.</summary>
  private const int SpotsPerEdge = 9;

  /// <summary>
  /// Everything drawn that can cover a side (solid boxes with the key of their piece and whether they belong to a door or
  /// window, and visible rectangles), and the rectangles left out as hidden.
  /// </summary>
  private sealed record DrawnGeometry(List<(BoundingBox Box, string Key, bool IsOpening)> Boxes, List<LevelRectangle> Visible, List<LevelRectangle> Hidden);

  /// <summary>
  /// Every spot of every hidden side lies against a drawn wall, filler or frame, or on another rectangle that is drawn there.
  /// </summary>
  [Fact]
  public void HiddenSides_AreCoveredByWhatIsDrawn()
  {
    int hidden = 0;

    for (int seed = 0; seed < 6; seed++)
    {
      foreach (LilWorld world in GeneratedRooms.Steps($"coverage-{seed}"))
      {
        DrawnGeometry drawn = Draw(world.Map!, world.Meta.Catalog!);
        hidden += drawn.Hidden.Count;
        foreach (LevelRectangle side in drawn.Hidden)
        {
          (BoundingBox Box, string Key, bool IsOpening)[] near = drawn.Boxes.Where(entry => Touches(entry.Box, side)).ToArray();
          LevelRectangle[] onPlane = drawn.Visible.Where(other => IsOnPlaneOf(other, side)).ToArray();
          foreach (Vector3 spot in Spots(side))
          {
            // Act
            bool isCovered = near.Any(entry => Contains(entry.Box, spot + side.Normal * Step)) || onPlane.Any(other => Contains(other.Bounds, spot));

            // Assert: Something covers the spot. Not Assert.True: it would put the message together for every spot.
            if (!isCovered) Assert.Fail($"Seed {seed}: nothing covers {spot} on the hidden side {side}.");
          }
        }
      }
    }

    // Assert: The rooms had what is to be checked.
    Assert.True(hidden > 1000, $"Only {hidden} hidden rectangles.");
  }

  /// <summary>
  /// The wall is cut off at the outline of a door or window. Every spot of these edges, through the whole wall, lies against
  /// a drawn part of the opening or has a surface of its own.
  /// </summary>
  [Fact]
  public void WallEdges_AroundOpenings_AreClosed()
  {
    // Arrange: Keys that some edge can't do without.
    var needed = new HashSet<string>();

    for (int seed = 0; seed < 6; seed++)
    {
      foreach (LilWorld world in GeneratedRooms.Steps($"coverage-{seed}"))
      {
        LilMap map = world.Map!;
        DrawnGeometry drawn = Draw(map, world.Meta.Catalog!);
        (int OpeningId, string Key, LevelBox Outline)[] openings = map.Pieces.Select(piece => OutlineOf(map, piece, world.Meta.Catalog!)).OfType<(int, string, LevelBox)>().ToArray();
        foreach ((int id, string key, LevelBox outline) in openings)
        {
          BoundingBox[] others = openings.Where(other => other.OpeningId != id).Select(other => BoundsOf(other.Outline)).ToArray();
          foreach ((Vector3 along, Vector3 normal) in (ReadOnlySpan<(Vector3, Vector3)>)
                   [(Vector3.UnitY, Vector3.UnitX), (Vector3.UnitY, -Vector3.UnitX), (Vector3.UnitX, Vector3.UnitY), (Vector3.UnitX, -Vector3.UnitY)])
          {
            // The outline's box: X along the wall, Y up, Z through the wall.
            Vector3 inward = Vector3.Transform(normal, outline.Rotation);
            for (int step = 0; step < SpotsPerEdge * SpotsPerEdge; step++)
            {
              float share = (step % SpotsPerEdge + 0.5f) / SpotsPerEdge - 0.5f, across = step / SpotsPerEdge / (SpotsPerEdge - 1.0f) - 0.5f;
              Vector3 local = along * outline.Scale * share - normal * outline.Scale / 2.0f + new Vector3(0, 0, across * (outline.Scale.Z - 2 * Slack));
              Vector3 spot = outline.Center + Vector3.Transform(local, outline.Rotation);
              if (others.Any(other => Contains(other, spot - inward * Step))) continue; // joined to another window, so there is no wall

              // Act
              string[] covering = drawn.Boxes.Where(entry => entry.IsOpening && (Contains(entry.Box, spot + inward * Step) || Contains(entry.Box, spot - inward * Step)))
                .Select(entry => entry.Key).ToArray();
              bool hasSurface = drawn.Visible.Any(side => Vector3.Dot(side.Normal, inward) > 0.5f && MathF.Abs(Vector3.Dot(side.Center - spot, inward)) <= Slack && Contains(side.Bounds, spot));

              // Assert
              if (covering.Length == 0 && !hasSurface) Assert.Fail($"Seed {seed}: the wall's edge is open at {spot}, beside {key}.");
              if (!hasSurface) needed.UnionWith(covering);
            }
          }
        }
      }
    }

    // Assert: The rooms had what is to be checked. Around windows, the wall has surfaces of its own.
    Assert.Superset(new HashSet<string> { "debug.geo.door.lining", "debug.geo.seam.threshold" }, needed);
  }

  /// <summary>
  /// What an opening's own model cuts out of its wall: its clear area with the frame, through the whole wall.
  /// </summary>
  /// <returns>Id and key of the opening with that box; null for any other piece.</returns>
  private static (int OpeningId, string Key, LevelBox Outline)? OutlineOf(LilMap map, LilPiece piece, ThmCatalog catalog)
  {
    string key = PieceKeys.Resolve(map, piece);
    if (catalog.Assets.Assets[key] is not { Kind: EnThmAssetKind.Opening, Clear: { } clear, Frame: { } frame } asset) return null;
    LilFaceRect rect = map.Openings[piece.Source.Id - 1].Rect;
    float thickness = map.BoundaryTypes[map.Spaces[piece.SpaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType].Thickness;
    // The pivot of a door is on the wall's surface.
    float front = asset.Place == EnOpeningPlace.Middle ? thickness / 2 : 0;
    var size = new NumVector3(clear.Width + frame.MinU + frame.MaxU, front, clear.Height + frame.MinV + frame.MaxV);
    return (piece.Source.Id, key, LocalFrame.ToStrideBox(piece.Position, piece.Rotation, new NumVector3(0, front - thickness, 0), size));
  }

  /// <summary>
  /// Lays out a map's walls, slabs, fillers and frames with the editor's own code.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="catalog">Catalog of its world.</param>
  /// <returns>What is drawn, and the rectangles left out.</returns>
  private static DrawnGeometry Draw(LilMap map, ThmCatalog catalog)
  {
    var boxes = new List<(BoundingBox, string, bool)>();
    ChunkRectangles visible = new(), all = new();
    var openings = new OpeningPieceIndex(map, catalog);
    for (int index = 0; index < map.Pieces.Count; index++)
    {
      LilPiece piece = map.Pieces[index];
      string key = PieceKeys.Resolve(map, piece);
      LilPiece whole = new()
      {
        AssetKey = piece.AssetKey, SpaceId = piece.SpaceId, Position = piece.Position, Rotation = piece.Rotation, Scale = piece.Scale,
        Source = piece.Source, Materials = piece.Materials, HiddenSides = EnPieceSides.None,
      };
      if (!catalog.Assets.Assets.TryGetValue(key, out ThmAsset? asset)) continue;
      if (SurfacePieceReader.IsSurface(asset.Kind))
      {
        Assert.True(SurfacePieceReader.TryRead(map, piece, asset, out SurfacePieceData? surface, out string? problem), problem);
        Assert.True(PieceRectangles.TryAdd(visible, piece, surface) && PieceRectangles.TryAdd(all, whole, surface));
        PanelBoxes halves = PanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
        LevelBox[] solid = surface.Kind switch
        {
          EnThmAssetKind.Panel => [halves.Back, halves.Front],
          EnThmAssetKind.HalfPanel => [LocalFrame.ToStrideBox(piece.Position, piece.Rotation, new NumVector3(0, -DepthBehind(map, piece), 0), new NumVector3(piece.Scale.X, 0, piece.Scale.Z))],
          _ => [FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale)],
        };
        boxes.AddRange(solid.Select(box => (BoundsOf(box), key, false)));
      }
      else if (asset.Kind != EnThmAssetKind.Feature && BoxLayout.IsMadeOfBoxes(asset.Kind))
      {
        Assert.True(BoxLayout.TryLayout(map, openings, index, asset, out PieceShape? shape, out string? problem), problem);
        // A leaf may be moved away, so nothing may count on it.
        if (asset.Kind == EnThmAssetKind.OpeningPart && openings.TryFind(map, index, out _, out ThmOpeningComponent? component, out _) && component.Moves) continue;
        // That no side of these boxes is missing is tested in ShapeRectanglesTests.
        boxes.AddRange(shape.Boxes.Select(box => (BoundsOf(box.ToStride(piece)), key, true)));
      }
    }
    List<LevelRectangle> drawn = visible.BySurface.Values.SelectMany(group => group).ToList();
    var left = drawn.ToHashSet();
    return new DrawnGeometry(boxes, drawn, all.BySurface.Values.SelectMany(group => group).Where(rectangle => !left.Contains(rectangle)).ToList());
  }

  /// <summary>
  /// How deep the wall behind a half panel is closed: to its middle, where the half panel of the other side takes over. Behind
  /// strips across the wall, and before solid cells, only the surface itself is there.
  /// </summary>
  private static float DepthBehind(LilMap map, LilPiece piece)
  {
    LilFaceRect rect = piece.Source.Rect ?? map.Openings[piece.Source.Id - 1].Rect;
    ushort type = map.Spaces[piece.SpaceId - 1].GetFace(rect.GetFace(rect.MinU, rect.MinV)).BoundaryType;
    NumVector3 normal = NumVector3.Transform(NumVector3.UnitY, piece.Rotation);
    float along = rect.Axis switch { EnDimension.X => normal.X, EnDimension.Y => normal.Y, _ => normal.Z };
    return type != 0 && MathF.Abs(along) > 0.5f ? map.BoundaryTypes[type].Thickness / 2 : HalfPanelLayout.Depth;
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
