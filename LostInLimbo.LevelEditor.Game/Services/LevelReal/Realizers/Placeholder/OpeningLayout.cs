using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Lays out the pieces of doors and windows (the opening's own model and its further parts) as boxes. Engine-free.
/// </summary>
/// <remarks>
/// An asset's own box is its shape. Without one, a part at an anchor fills the clear area, a part that closes edges is a strip
/// along each of them, and everything else is the frame: jambs over the full height, and down to the floor in front of a wall with
/// a threshold, sill and lintel between them. A part with glass, such as a casement, is never solid: it is a frame around a pane.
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

  /// <summary>Width of the frame around the pane of a part, meters. The catalog doesn't say it; a model may have another one.</summary>
  public const float SashWidth = 0.05f;

  /// <summary>Greatest width of that frame, as a share of the part's smaller side, so that some of the pane is left.</summary>
  public const float MaxSashShare = 0.25f;

  /// <summary>
  /// How far the pane of a part ends before the part's edge, meters: enough not to stick out, and little enough that the frame
  /// of any model hides its edges.
  /// </summary>
  public const float PaneInset = 0.01f;

  /// <summary>
  /// Lays out the model or a part of an opening.
  /// </summary>
  /// <param name="data">Its data.</param>
  /// <param name="scale">The piece's scale.</param>
  /// <returns>What to draw.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static PieceShape Layout(OpeningPieceData data, NumVector3 scale)
  {
    ArgumentNullException.ThrowIfNull(data);
    LilInset frame = data.Frame;
    // Edges of the clear area and of the outline around it, seen from the pivot.
    float left = frame.MinU, right = left + data.Clear.Width, width = right + frame.MaxU;
    float bottom = frame.MinV, top = bottom + data.Clear.Height, height = top + frame.MaxV;

    var boxes = new List<ShapeBox>(4);
    ShapeBox? glass = null;
    if (data.Box is { } box)
    {
      AddWhole(box.Min, box.Max);
    }
    else if (data.Anchor is { } anchor)
    {
      var corner = new NumVector3(-anchor.X * data.Clear.Width, 0.0f, -anchor.Y * data.Clear.Height);
      AddWhole(corner with { Y = data.MinY }, new NumVector3(corner.X + data.Clear.Width, data.MaxY, corner.Z + data.Clear.Height));
    }
    else if (data.Closes != EnOpeningEdges.None)
    {
      AddRing(Closed(EnOpeningEdges.MinU, frame.MinU), Closed(EnOpeningEdges.MinV, frame.MinV), Closed(EnOpeningEdges.MaxU, frame.MaxU), Closed(EnOpeningEdges.MaxV, frame.MaxV), data.Drop);
    }
    else
    {
      AddRing(frame.MinU, frame.MinV, frame.MaxU, frame.MaxV, data.Drop);
    }

    if (glass == null && data.Glass != null) glass = Pane(data.Glass, left, right, bottom, top, (data.MinY + data.MaxY) / 2.0f);
    return new PieceShape(boxes, glass);

    // Width of the strip along an edge; 0 for an edge that isn't closed.
    float Closed(EnOpeningEdges edge, float frameWidth) => (data.Closes & edge) != 0 ? MathF.Max(frameWidth, MinClosedWidth) : 0.0f;

    // Strips along the edges of the outline, those at the sides over the full height and further down by a drop, the others between them.
    void AddRing(float minU, float minV, float maxU, float maxV, float drop)
    {
      if (minU > 0.0f) Add(new NumVector3(0.0f, data.MinY, -drop), new NumVector3(minU, data.MaxY, height));
      if (maxU > 0.0f) Add(new NumVector3(width - maxU, data.MinY, -drop), new NumVector3(width, data.MaxY, height));
      EnPieceSides ends = (minU > 0.0f ? EnPieceSides.MinX : EnPieceSides.None) | (maxU > 0.0f ? EnPieceSides.MaxX : EnPieceSides.None);
      if (!(minU < width - maxU)) return;
      if (minV > 0.0f) Add(new NumVector3(minU, data.MinY, 0.0f), new NumVector3(width - maxU, data.MaxY, minV), ends);
      if (maxV > 0.0f) Add(new NumVector3(minU, data.MinY, height - maxV), new NumVector3(width - maxU, data.MaxY, height), ends);
    }

    // One solid box, or for a part with glass a frame around a pane.
    void AddWhole(NumVector3 min, NumVector3 max)
    {
      if (!data.IsPart || data.Glass == null)
      {
        Add(min, max);
        return;
      }
      float sash = MathF.Min(SashWidth, MathF.Min(max.X - min.X, max.Z - min.Z) * MaxSashShare), inset = MathF.Min(PaneInset, sash / 2.0f);
      Add(min, max with { X = min.X + sash });
      Add(min with { X = max.X - sash }, max);
      Add(min with { X = min.X + sash }, new NumVector3(max.X - sash, max.Y, min.Z + sash), EnPieceSides.MinX | EnPieceSides.MaxX);
      Add(new NumVector3(min.X + sash, min.Y, max.Z - sash), max with { X = max.X - sash }, EnPieceSides.MinX | EnPieceSides.MaxX);
      glass = Pane(data.Glass, min.X + inset, max.X - inset, min.Z + inset, max.Z - inset, (min.Y + max.Y) / 2.0f);
    }

    // A pane between two places along X and two along Z, with its middle at a place along Y.
    ShapeBox Pane(string material, float fromX, float toX, float fromZ, float toZ, float middle) =>
      new(material, new NumVector3(fromX, middle - GlassThickness / 2.0f, fromZ) * scale, new NumVector3(toX, middle + GlassThickness / 2.0f, toZ) * scale);

    void Add(NumVector3 min, NumVector3 max, EnPieceSides covered = EnPieceSides.None) => boxes.Add(new ShapeBox(data.Material, min * scale, max * scale, covered));
  }
}
