using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// One box of a piece of a door or window, in the piece's own frame.
/// </summary>
/// <param name="Material">Key of its material; empty for none.</param>
/// <param name="Min">Minimum corner, meters.</param>
/// <param name="Max">Maximum corner, meters.</param>
/// <param name="Covered">Sides that lie completely against another box of the piece.</param>
public sealed record OpeningBox(string Material, NumVector3 Min, NumVector3 Max, EnPieceSides Covered = EnPieceSides.None)
{
  /// <summary>
  /// Places the box in the level.
  /// </summary>
  /// <param name="piece">Its piece.</param>
  /// <returns>The box in Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="piece"/> is null.</exception>
  public LevelBox ToStride(LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(piece);
    return LocalFrame.ToStrideBox(piece.Position, piece.Rotation, Min, Max);
  }
}

/// <summary>
/// What is drawn of one piece of a door or window.
/// </summary>
/// <param name="OpeningId">Id of the opening.</param>
/// <param name="Boxes">Its boxes; none overlaps another.</param>
/// <param name="Glass">
/// Its glass; null when it has none. Drawn as a flat two-sided pane, so only its center, rotation and size in the plane of the
/// wall matter.
/// </param>
public sealed record OpeningShape(int OpeningId, IReadOnlyList<OpeningBox> Boxes, OpeningBox? Glass);

/// <summary>
/// Lays out the pieces of doors and windows (the opening's own model, its further parts, the threshold) as boxes. Engine-free.
/// </summary>
/// <remarks>
/// An asset's own box is its shape. Without one, a part at an anchor fills the clear area, a part that closes edges is a strip
/// along each of them, and everything else is the frame: jambs over the full height, sill and lintel between them.
/// </remarks>
public static class OpeningLayout
{
  /// <summary>Thickness of the glass's box, meters. The pane itself is drawn flat, so this only counts for bounds.</summary>
  public const float GlassThickness = 0.02f;

  /// <summary>
  /// Least width of the strip along a closed edge, meters, before the piece's scale. The map leaves out the wall behind such an
  /// edge also where the frame has no width.
  /// </summary>
  public const float MinClosedWidth = 0.01f;

  /// <summary>
  /// Whether a piece belongs to a door or window and is laid out here.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <returns>True for the models and parts of openings and for seams made for one (thresholds).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool IsOpeningPiece(LilPiece piece, ThmAsset asset)
  {
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    return asset.Kind is EnThmAssetKind.Opening or EnThmAssetKind.OpeningPart || (asset.Kind == EnThmAssetKind.Seam && piece.Source.Kind == EnPieceSource.Opening);
  }

  /// <summary>
  /// Reads a piece and lays it out.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="openings">Index of the map's openings.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="asset">Its asset, accepted by <see cref="IsOpeningPiece"/>.</param>
  /// <param name="shape">What to draw; null for a broken piece.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when the piece can be drawn.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryLayout(LilMap map, OpeningPieceIndex openings, int pieceIndex, ThmAsset asset, [NotNullWhen(true)] out OpeningShape? shape,
                               [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(asset);
    shape = null;
    LilPiece piece = map.Pieces[pieceIndex];
    if (asset.Kind == EnThmAssetKind.Seam)
    {
      if (!ThresholdPieceReader.TryRead(map, piece, asset, out ThresholdPieceData? threshold, out problem)) return false;
      shape = Layout(threshold, piece.Scale);
      return true;
    }
    if (!OpeningPieceReader.TryRead(map, openings, pieceIndex, asset, out OpeningPieceData? data, out problem)) return false;
    shape = Layout(data, piece.Scale);
    return true;
  }

  /// <summary>
  /// Lays out the model or a part of an opening.
  /// </summary>
  /// <param name="data">Its data.</param>
  /// <param name="scale">The piece's scale.</param>
  /// <returns>What to draw.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static OpeningShape Layout(OpeningPieceData data, NumVector3 scale)
  {
    ArgumentNullException.ThrowIfNull(data);
    LilInset frame = data.Frame;
    // Edges of the clear area and of the outline around it, seen from the pivot.
    float left = frame.MinU, right = left + data.Clear.Width, width = right + frame.MaxU;
    float bottom = frame.MinV, top = bottom + data.Clear.Height, height = top + frame.MaxV;

    var boxes = new List<OpeningBox>(4);
    if (data.Box is { } box)
    {
      Add(box.Min, box.Max);
    }
    else if (data.Anchor is { } anchor)
    {
      var corner = new NumVector3(-anchor.X * data.Clear.Width, 0.0f, -anchor.Y * data.Clear.Height);
      Add(corner with { Y = data.MinY }, new NumVector3(corner.X + data.Clear.Width, data.MaxY, corner.Z + data.Clear.Height));
    }
    else if (data.Closes != EnOpeningEdges.None)
    {
      AddRing(Closed(EnOpeningEdges.MinU, frame.MinU), Closed(EnOpeningEdges.MinV, frame.MinV), Closed(EnOpeningEdges.MaxU, frame.MaxU), Closed(EnOpeningEdges.MaxV, frame.MaxV));
    }
    else
    {
      AddRing(frame.MinU, frame.MinV, frame.MaxU, frame.MaxV);
    }

    OpeningBox? glass = null;
    if (data.Glass != null)
    {
      float middle = (data.MinY + data.MaxY) / 2.0f;
      glass = new OpeningBox(data.Glass, new NumVector3(left, middle - GlassThickness / 2.0f, bottom) * scale, new NumVector3(right, middle + GlassThickness / 2.0f, top) * scale);
    }
    return new OpeningShape(data.OpeningId, boxes, glass);

    // Width of the strip along an edge; 0 for an edge that isn't closed.
    float Closed(EnOpeningEdges edge, float frameWidth) => (data.Closes & edge) != 0 ? MathF.Max(frameWidth, MinClosedWidth) : 0.0f;

    // Strips along the edges of the outline, those at the sides over the full height and the others between them.
    void AddRing(float minU, float minV, float maxU, float maxV)
    {
      if (minU > 0.0f) Add(new NumVector3(0.0f, data.MinY, 0.0f), new NumVector3(minU, data.MaxY, height));
      if (maxU > 0.0f) Add(new NumVector3(width - maxU, data.MinY, 0.0f), new NumVector3(width, data.MaxY, height));
      EnPieceSides ends = (minU > 0.0f ? EnPieceSides.MinX : EnPieceSides.None) | (maxU > 0.0f ? EnPieceSides.MaxX : EnPieceSides.None);
      if (!(minU < width - maxU)) return;
      if (minV > 0.0f) Add(new NumVector3(minU, data.MinY, 0.0f), new NumVector3(width - maxU, data.MaxY, minV), ends);
      if (maxV > 0.0f) Add(new NumVector3(minU, data.MinY, height - maxV), new NumVector3(width - maxU, data.MaxY, height), ends);
    }

    void Add(NumVector3 min, NumVector3 max, EnPieceSides covered = EnPieceSides.None) => boxes.Add(new OpeningBox(data.Material, min * scale, max * scale, covered));
  }

  /// <summary>
  /// Lays out a threshold: one box, or one for each half of the wall when they show different materials.
  /// </summary>
  /// <param name="data">Its data.</param>
  /// <param name="scale">The piece's scale.</param>
  /// <returns>What to draw.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static OpeningShape Layout(ThresholdPieceData data, NumVector3 scale)
  {
    ArgumentNullException.ThrowIfNull(data);
    NumVector3 min = data.Box.Min * scale, max = data.Box.Max * scale;
    OpeningBox[] boxes;
    if (data.BackMaterial == data.FrontMaterial || max.Y <= 0.0f) boxes = [new OpeningBox(data.BackMaterial, min, max)];
    else if (min.Y >= 0.0f) boxes = [new OpeningBox(data.FrontMaterial, min, max)];
    else boxes = [new OpeningBox(data.BackMaterial, min, max with { Y = 0.0f }, EnPieceSides.MaxY), new OpeningBox(data.FrontMaterial, min with { Y = 0.0f }, max, EnPieceSides.MinY)];
    return new OpeningShape(data.OpeningId, boxes, Glass: null);
  }
}
