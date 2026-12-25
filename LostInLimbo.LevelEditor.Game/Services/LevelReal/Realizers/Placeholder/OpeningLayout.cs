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
/// a threshold, sill and lintel between them.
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
      AddRing(Closed(EnOpeningEdges.MinU, frame.MinU), Closed(EnOpeningEdges.MinV, frame.MinV), Closed(EnOpeningEdges.MaxU, frame.MaxU), Closed(EnOpeningEdges.MaxV, frame.MaxV), 0.0f);
    }
    else
    {
      AddRing(frame.MinU, frame.MinV, frame.MaxU, frame.MaxV, data.Drop);
    }

    ShapeBox? glass = null;
    if (data.Glass != null)
    {
      float middle = (data.MinY + data.MaxY) / 2.0f;
      glass = new ShapeBox(data.Glass, new NumVector3(left, middle - GlassThickness / 2.0f, bottom) * scale, new NumVector3(right, middle + GlassThickness / 2.0f, top) * scale);
    }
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

    void Add(NumVector3 min, NumVector3 max, EnPieceSides covered = EnPieceSides.None) => boxes.Add(new ShapeBox(data.Material, min * scale, max * scale, covered));
  }
}
