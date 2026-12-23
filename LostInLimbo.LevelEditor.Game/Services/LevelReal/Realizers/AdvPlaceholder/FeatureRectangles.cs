using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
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
  /// <summary>Depth of the strip along the front edge of a step, metres, unless the step is too shallow for it.</summary>
  public const float EdgeDepth = 0.04f;

  /// <summary>Greatest part of a step's depth that the strip takes.</summary>
  public const float MaxEdgeShare = 1.0f / 3.0f;

  /// <summary>
  /// How far the flank of a step reaches into the next step, and a front below the step before it, metres; at most one step.
  /// </summary>
  /// <remarks>
  /// If they only met, single pixels would shine through, since rounding moves the edges of each rectangle a little. The
  /// overlap can't be seen: patterns follow the world position, so both rectangles look the same there.
  /// </remarks>
  public const float Overlap = 0.01f;

  /// <summary>
  /// Adds a feature.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece, read without a problem (see <see cref="PlaceholderRealizer.TryReadFeature"/>).</param>
  /// <param name="key">Its key, accepted by <see cref="DebugAssetCatalog.IsFeaturePiece"/>.</param>
  /// <returns>
  /// False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A component of the piece's scale is not positive and finite.</exception>
  public static bool TryAdd(ChunkRectangles target, LilPiece piece, string key)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(key);
    return DebugAssetCatalog.IsStairs(key) ? TryAddStairs(target, piece) : TryAddLadder(target, piece);
  }

  /// <summary>
  /// Adds stairs. The next step is higher, so what reaches into it (see <see cref="Overlap"/>) stays on the outside or inside.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>Whether the piece can be drawn as rectangles.</returns>
  private static bool TryAddStairs(ChunkRectangles target, LilPiece piece)
  {
    // Before the measures: the number of steps follows the height.
    if (!BoxSides.CanConvert(LocalFrame.ToStrideBox(piece.Position, piece.Rotation, NumVector3.Zero, piece.Scale))) return false;

    StairsMeasures stairs = StairsMeasures.Of(piece.Scale);
    int last = stairs.StepCount - 1;
    float edgeDepth = MathF.Min(EdgeDepth, stairs.Run * MaxEdgeShare);
    // Equal parts instead of cuts at whole metres: a part must be longer than deep, as the lines run along its longer side.
    int stripParts = (int)MathF.Ceiling(2.0f * stairs.HalfWidth / LevelRectangle.MaxSize);
    float overlapAlong = MathF.Min(Overlap, stairs.Run), overlapDown = MathF.Min(Overlap, stairs.Riser);
    for (int step = 0; step <= last; step++)
    {
      float front = step * stairs.Run, back = (step + 1) * stairs.Run, top = stairs.TopOf(step);
      LevelBox whole = BoxOf(front, back, 0.0f, top);
      LevelBox flank = step == last ? whole : BoxOf(front, back + overlapAlong, 0.0f, top);
      target.Add(SurfacePatterns.StairsKey, flank, EnPieceSides.MinX);
      target.Add(SurfacePatterns.StairsKey, flank, EnPieceSides.MaxX);
      target.Add(SurfacePatterns.StairsKey, whole, EnPieceSides.MinZ);
      target.Add(SurfacePatterns.StairsKey, step == 0 ? whole : BoxOf(front, back, step * stairs.Riser - overlapDown, top), EnPieceSides.MinY);
      if (step == last) target.Add(SurfacePatterns.StairsKey, whole, EnPieceSides.MaxY);
      for (int part = 0; part < stripParts; part++)
        target.Add(SurfacePatterns.StairsEdgeKey, PartOf(part, front, front + edgeDepth, 0.0f, top), EnPieceSides.MaxZ);
      target.Add(SurfacePatterns.StairsKey, BoxOf(front + edgeDepth, back, 0.0f, top), EnPieceSides.MaxZ);
    }
    return true;

    // A box over the whole width, in the piece's frame.
    LevelBox BoxOf(float fromY, float toY, float fromZ, float toZ) => Between(-stairs.HalfWidth, stairs.HalfWidth, fromY, toY, fromZ, toZ);

    // A box over one of the strip's parts.
    LevelBox PartOf(int part, float fromY, float toY, float fromZ, float toZ)
    {
      float width = 2.0f * stairs.HalfWidth / stripParts;
      return Between(-stairs.HalfWidth + part * width, -stairs.HalfWidth + (part + 1) * width, fromY, toY, fromZ, toZ);
    }

    LevelBox Between(float fromX, float toX, float fromY, float toY, float fromZ, float toZ) => LocalFrame.ToStrideBox(
      piece.Position, piece.Rotation, new NumVector3(fromX, fromY, fromZ), new NumVector3(toX, toY, toZ));
  }

  /// <summary>
  /// Adds a ladder. The ends of its rungs lie against the rails.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>Whether the piece can be drawn as rectangles.</returns>
  private static bool TryAddLadder(ChunkRectangles target, LilPiece piece)
  {
    // Before the layout: the number of rungs follows the height.
    if (!BoxSides.CanConvert(LocalFrame.ToStrideBox(piece.Position, piece.Rotation, NumVector3.Zero, piece.Scale))) return false;

    LadderParts ladder = LadderLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
    foreach (LevelBox rail in ladder.Rails) Add(rail, EnPieceSides.MinX, EnPieceSides.MaxX, EnPieceSides.MinY, EnPieceSides.MaxY, EnPieceSides.MinZ, EnPieceSides.MaxZ);
    foreach (LevelBox rung in ladder.Rungs) Add(rung, EnPieceSides.MinY, EnPieceSides.MaxY, EnPieceSides.MinZ, EnPieceSides.MaxZ);
    return true;

    void Add(LevelBox box, params ReadOnlySpan<EnPieceSides> sides)
    {
      foreach (EnPieceSides side in sides) target.Add(SurfacePatterns.LadderKey, box, side);
    }
  }
}
