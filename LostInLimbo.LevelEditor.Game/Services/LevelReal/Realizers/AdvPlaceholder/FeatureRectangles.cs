using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Collects the outside of stairs and ladders as rectangles. Engine-free.
/// </summary>
/// <remarks>
/// The measures are those of the placeholder realizer, so both draw a feature at the same place. Only sides that another part
/// of the same feature covers completely are left out: what stands around a feature isn't known here.
/// </remarks>
public static class FeatureRectangles
{
  /// <summary>Depth of the strip along the front edge of a step, meters, unless the step is too shallow for it.</summary>
  public const float EdgeDepth = 0.04f;

  /// <summary>Greatest part of a step's depth that the strip takes.</summary>
  public const float MaxEdgeShare = 1.0f / 3.0f;

  /// <summary>
  /// How far the flank of a step reaches into the next step, and a front below the step before it, meters; at most one step.
  /// </summary>
  /// <remarks>
  /// If they only met, single pixels would shine through, since rounding moves the edges of each rectangle a little. The
  /// overlap can't be seen: patterns follow the world position, so both rectangles look the same there.
  /// </remarks>
  public const float Overlap = 0.01f;

  /// <summary>
  /// Adds stairs. The next step is higher, so what reaches into it (see <see cref="Overlap"/>) stays on the outside or inside.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="feature">Its data.</param>
  /// <returns>False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryAddStairs(ChunkRectangles target, LilPiece piece, FeaturePieceData feature)
  {
    // Before the measures: the number of steps follows the height.
    if (!CanConvert(target, piece, feature)) return false;

    NumVector3 foot = feature.FootOf(piece);
    string material = SurfacePatterns.InColorOf(feature.Material, piece.ColorSeed), edge = SurfacePatterns.EdgeOf(material);
    StairsMeasures stairs = StairsMeasures.Of(feature.Size);
    int last = stairs.StepCount - 1;
    float edgeDepth = MathF.Min(EdgeDepth, stairs.Run * MaxEdgeShare);
    float overlapAlong = MathF.Min(Overlap, stairs.Run), overlapDown = MathF.Min(Overlap, stairs.Riser);
    for (int step = 0; step <= last; step++)
    {
      float front = step * stairs.Run, back = (step + 1) * stairs.Run, top = stairs.TopOf(step);
      LevelBox whole = BoxOf(front, back, 0.0f, top);
      LevelBox flank = step == last ? whole : BoxOf(front, back + overlapAlong, 0.0f, top);
      target.Add(material, flank, EnPieceSides.MinX);
      target.Add(material, flank, EnPieceSides.MaxX);
      target.Add(material, whole, EnPieceSides.MinZ);
      target.Add(material, step == 0 ? whole : BoxOf(front, back, step * stairs.Riser - overlapDown, top), EnPieceSides.MinY);
      if (step == last) target.Add(material, whole, EnPieceSides.MaxY);
      target.AddStrip(edge, BoxOf(front, front + edgeDepth, 0.0f, top), EnDimension.X, EnPieceSides.MaxZ);
      target.Add(material, BoxOf(front + edgeDepth, back, 0.0f, top), EnPieceSides.MaxZ);
    }
    return true;

    // A box over the whole width, in the piece's frame.
    LevelBox BoxOf(float fromY, float toY, float fromZ, float toZ) => LocalFrame.ToStrideBox(
      foot, piece.Rotation, new NumVector3(-stairs.HalfWidth, fromY, fromZ), new NumVector3(stairs.HalfWidth, toY, toZ));
  }

  /// <summary>
  /// Adds a ladder. The ends of its rungs lie against the rails.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="feature">Its data.</param>
  /// <returns>False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryAddLadder(ChunkRectangles target, LilPiece piece, FeaturePieceData feature)
  {
    // Before the layout: the number of rungs follows the height.
    if (!CanConvert(target, piece, feature)) return false;

    string rails = SurfacePatterns.InColorOf(feature.Material, piece.ColorSeed), rungs = SurfacePatterns.RungOf(rails);
    LadderParts ladder = LadderLayout.Layout(feature.FootOf(piece), piece.Rotation, feature.Size);
    foreach (LevelBox rail in ladder.Rails)
      foreach (EnPieceSides side in (ReadOnlySpan<EnPieceSides>)[EnPieceSides.MinX, EnPieceSides.MaxX, EnPieceSides.MinY, EnPieceSides.MaxY, EnPieceSides.MinZ, EnPieceSides.MaxZ])
        target.Add(rails, rail, side);
    foreach (LevelBox rung in ladder.Rungs)
      target.AddStrip(rungs, rung, EnDimension.X, EnPieceSides.MinY, EnPieceSides.MaxY, EnPieceSides.MinZ, EnPieceSides.MaxZ);
    return true;
  }

  /// <summary>Whether the box of a feature can be drawn as rectangles.</summary>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  private static bool CanConvert(ChunkRectangles target, LilPiece piece, FeaturePieceData feature)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(feature);
    return BoxSides.CanConvert(LocalFrame.ToStrideBox(piece.Position, piece.Rotation, feature.Box.Min, feature.Box.Max));
  }
}
