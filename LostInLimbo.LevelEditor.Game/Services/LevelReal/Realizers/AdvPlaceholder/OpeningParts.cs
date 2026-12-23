using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// One part of a door or window: a box in the piece's own frame (X = U, Z = V, Y across the wall, which is centered on Y = 0).
/// </summary>
/// <param name="SurfaceKey">Surface of its sides (see <see cref="SurfacePatterns"/>), or a finish.</param>
/// <param name="Min">Minimum corner, meters.</param>
/// <param name="Max">Maximum corner, meters.</param>
/// <param name="Sides">Its sides to draw; the others are always covered by other parts.</param>
/// <param name="Grain">Axis along which the grain of a board runs, X or Z; null when the surface follows the world position.</param>
public sealed record OpeningPart(string SurfaceKey, NumVector3 Min, NumVector3 Max, EnPieceSides Sides, EnDimension? Grain = null);

/// <summary>
/// Builds doors and windows from parts of fixed size and parts that adapt to the wall, so they look right in a wall of any
/// thickness. Engine-free.
/// </summary>
/// <remarks>
/// <para>
/// A band is the strip between an edge of the piece and the clear area. The wall's edges behind the bands aren't drawn, so the
/// parts must close the bands off through the whole thickness of the wall:
/// </para>
/// <para>
/// - a door by its lining, boards that fill the bands. In front of them, on both surfaces of the wall, lies a casing when the
///   opening's frame protrudes;
/// - a window by its reveal, a thin layer in the finish of the wall at the outer edge of the bands, and by the sill below. The
///   frame stands in the middle of the wall. Out of a thinner wall it sticks out on both sides, as far as the opening allows;
///   then it closes the bands itself.
/// </para>
/// </remarks>
public static class OpeningParts
{
  /// <summary>How far the casing of a door is set back from the clear area, meters.</summary>
  public const float CasingSetback = 0.01f;

  /// <summary>Greatest part of a band the setback takes.</summary>
  public const float MaxSetbackShare = 1.0f / 3.0f;

  /// <summary>Depth of a window frame, meters, unless it would stick out of the wall farther than the opening allows.</summary>
  public const float WindowFrameDepth = 0.07f;

  /// <summary>Thickness of a window's reveal, meters.</summary>
  public const float RevealThickness = 0.015f;

  /// <summary>
  /// How far a reveal reaches behind the surface of the wall beside it, meters. On the surface they only meet, and single
  /// pixels could shine through.
  /// </summary>
  public const float RevealOverlap = 0.005f;

  /// <summary>Thickness of a window's sill, meters.</summary>
  public const float SillThickness = 0.025f;

  /// <summary>Greatest part of a band that the reveal or the sill takes, so some of the frame stays visible.</summary>
  public const float MaxLayerShare = 0.5f;

  /// <summary>How far a board behind a joint lies below the surface, meters (see <see cref="AddRail"/>).</summary>
  public const float JointStep = 0.001f;

  /// <summary>How far a board behind a joint reaches past it, meters.</summary>
  public const float JointOverlap = 0.01f;

  /// <summary>Smaller bands and parts are left out, meters: only rounding makes them.</summary>
  private const float MinSize = 1e-4f;

  /// <summary>Both sides facing out of the wall.</summary>
  private const EnPieceSides Faces = EnPieceSides.MinY | EnPieceSides.MaxY;

  /// <summary>
  /// The bands and what follows from them, in the piece's frame.
  /// </summary>
  /// <param name="Data">The opening.</param>
  /// <param name="ClearMin">Minimum corner of the clear area (Y unused).</param>
  /// <param name="ClearMax">Maximum corner of the clear area (Y unused).</param>
  /// <param name="Joined">Sides joined to a neighboring window.</param>
  private readonly record struct Measures(OpeningPieceData Data, NumVector3 ClearMin, NumVector3 ClearMax, EnJoinedSides Joined)
  {
    /// <summary>Half the thickness of the wall, meters.</summary>
    public float HalfDepth => Data.Depth / 2.0f;

    /// <summary>Distance from the middle of the wall to the outermost surface of the frame, meters.</summary>
    public float OuterDepth => HalfDepth + Data.FrameProtrusion;

    /// <summary>Size of the piece along U, meters.</summary>
    public float Width => Data.Width;

    /// <summary>Size of the piece along V, meters.</summary>
    public float Height => Data.Height;

    /// <summary>Width of the band at minimum U, meters.</summary>
    public float BandMinU => ClearMin.X;

    /// <summary>Width of the band at maximum U, meters.</summary>
    public float BandMaxU => Width - ClearMax.X;

    /// <summary>Height of the band at minimum V, meters.</summary>
    public float BandMinV => ClearMin.Z;

    /// <summary>Height of the band at maximum V, meters.</summary>
    public float BandMaxV => Height - ClearMax.Z;
  }

  /// <summary>
  /// Lays out the parts of an opening. The glass isn't one of them.
  /// </summary>
  /// <param name="key">Key of the piece, accepted by <see cref="DebugAssetCatalog.IsOpeningPiece"/>.</param>
  /// <param name="data">The opening.</param>
  /// <param name="isSideBAtMaxY">Whether side B of the wall is at maximum Y (see <see cref="FaceBoxLayout.IsSideBAtMaxY"/>).</param>
  /// <returns>The parts; they stay outside the clear area.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The size or depth is not positive, or the frame protrusion is negative or not finite.</exception>
  public static IReadOnlyList<OpeningPart> Layout(string key, OpeningPieceData data, bool isSideBAtMaxY)
  {
    ArgumentNullException.ThrowIfNull(key);
    ArgumentNullException.ThrowIfNull(data);
    if (!(data.Width > 0.0f) || !(data.Height > 0.0f) || !(data.Depth > 0.0f))
      throw new ArgumentOutOfRangeException(nameof(data), data, "Width, height and depth must be positive.");
    if (!(data.FrameProtrusion >= 0.0f) || !float.IsFinite(data.FrameProtrusion))
      throw new ArgumentOutOfRangeException(nameof(data), data, "Frame protrusion must be finite and not negative.");

    EnJoinedSides joined = DebugAssetCatalog.JoinedSides(key);
    var measures = new Measures(data,
      new NumVector3(joined.HasFlag(EnJoinedSides.MinU) ? 0.0f : BandOf(data.Inset.MinU), 0.0f, BandOf(data.Inset.MinV)),
      new NumVector3(data.Width - (joined.HasFlag(EnJoinedSides.MaxU) ? 0.0f : BandOf(data.Inset.MaxU)), 0.0f, data.Height - BandOf(data.Inset.MaxV)),
      joined);
    var parts = new List<OpeningPart>();
    if (DebugAssetCatalog.HasGlass(key)) AddWindow(parts, measures, isSideBAtMaxY);
    else AddDoor(parts, measures);
    return parts;

    static float BandOf(float margin) => margin > MinSize ? margin : 0.0f;
  }

  #region Door

  /// <summary>Adds a door's lining, casings and threshold.</summary>
  private static void AddDoor(List<OpeningPart> parts, Measures door)
  {
    AddFrame(parts, SurfacePatterns.DoorKey, door, NumVector3.Zero, new NumVector3(door.Width, 0.0f, door.Height), door.HalfDepth, withBottom: false);
    if (door.Data.FrameProtrusion <= MinSize)
    {
      AddPart(parts, SurfacePatterns.ThresholdKey, new NumVector3(door.ClearMin.X, -door.HalfDepth, 0.0f),
              new NumVector3(door.ClearMax.X, door.HalfDepth, door.ClearMin.Z), EnPieceSides.All, EnDimension.X);
      return;
    }

    float fromU = door.ClearMin.X - SetbackOf(door.BandMinU), toU = door.ClearMax.X + SetbackOf(door.BandMaxU);
    float fromV = door.ClearMax.Z + SetbackOf(door.BandMaxV);
    AddCasing(-door.OuterDepth, -door.HalfDepth, EnPieceSides.MinY);
    AddCasing(door.HalfDepth, door.OuterDepth, EnPieceSides.MaxY);
    AddThreshold();

    static float SetbackOf(float band) => MathF.Min(CasingSetback, band * MaxSetbackShare);

    // Its boards may simply meet: behind the joints lies the lining, whose own joints are elsewhere.
    void AddCasing(float fromY, float toY, EnPieceSides front)
    {
      EnPieceSides around = EnPieceSides.All & ~Faces | front;
      if (door.BandMinU > 0.0f)
        AddPart(parts, SurfacePatterns.DoorKey, new NumVector3(0.0f, fromY, 0.0f), new NumVector3(fromU, toY, door.Height), around, EnDimension.Z);
      if (door.BandMaxU > 0.0f)
        AddPart(parts, SurfacePatterns.DoorKey, new NumVector3(toU, fromY, 0.0f), new NumVector3(door.Width, toY, door.Height), around, EnDimension.Z);
      if (door.BandMaxV > 0.0f)
        AddPart(parts, SurfacePatterns.DoorKey, new NumVector3(fromU, fromY, fromV), new NumVector3(toU, toY, door.Height), around, EnDimension.X);
    }

    // Its ends lie inside lining and casing, so the setback leaves no gap beside it. To not flicker there, its front and its
    // lower side lie a little behind theirs.
    void AddThreshold()
    {
      float outerDepth = door.OuterDepth - MathF.Min(JointStep, door.Data.FrameProtrusion / 2.0f);
      var min = new NumVector3(fromU - ReachInto(door.BandMinU, fromU), -outerDepth, 0.0f);
      var max = new NumVector3(toU + ReachInto(door.BandMaxU, door.Width - toU), outerDepth, door.ClearMin.Z);
      EnPieceSides sides = Faces | EnPieceSides.MaxZ;
      if (door.BandMinU <= 0.0f) sides |= EnPieceSides.MinX;
      if (door.BandMaxU <= 0.0f) sides |= EnPieceSides.MaxX;
      AddPart(parts, SurfacePatterns.ThresholdKey, min, max, sides, EnDimension.X);
      AddPart(parts, SurfacePatterns.ThresholdKey, min with { Z = MathF.Min(JointStep, max.Z / 2.0f) }, max, EnPieceSides.MinZ, EnDimension.X);
    }

    static float ReachInto(float band, float casing) => band > 0.0f ? MathF.Min(JointOverlap, casing * MaxLayerShare) : 0.0f;
  }

  #endregion

  #region Window

  /// <summary>Adds a window's sill, reveal and frame.</summary>
  private static void AddWindow(List<OpeningPart> parts, Measures window, bool isSideBAtMaxY)
  {
    // A window in a slab has no lower edge.
    bool hasSill = window.BandMinV > 0.0f && window.Data.Finishes.Axis != EnDimension.Z;
    float sillTop = hasSill ? MathF.Min(SillThickness, window.BandMinV * MaxLayerShare) : 0.0f;
    if (hasSill)
    {
      EnPieceSides sides = EnPieceSides.All;
      if (window.Joined.HasFlag(EnJoinedSides.MinU)) sides &= ~EnPieceSides.MinX;
      if (window.Joined.HasFlag(EnJoinedSides.MaxU)) sides &= ~EnPieceSides.MaxX;
      AddPart(parts, SurfacePatterns.WindowKey, new NumVector3(0.0f, -window.OuterDepth, 0.0f), new NumVector3(window.Width, window.OuterDepth, sillTop),
              sides, EnDimension.X);
    }

    float frameHalfDepth = MathF.Min(WindowFrameDepth / 2.0f, window.OuterDepth);
    NumVector3 frameMin = new(0.0f, 0.0f, sillTop), frameMax = new(window.Width, 0.0f, window.Height);
    // As deep as the wall or deeper, the frame closes the bands by itself. A tiny difference must not leave them open.
    if (window.HalfDepth <= frameHalfDepth + MinSize) frameHalfDepth = MathF.Max(frameHalfDepth, window.HalfDepth);
    else
    {
      frameMin = new NumVector3(LayerOf(window.BandMinU), 0.0f, hasSill ? sillTop : LayerOf(window.BandMinV));
      frameMax -= new NumVector3(LayerOf(window.BandMaxU), 0.0f, LayerOf(window.BandMaxV));
      AddReveal(parts, window, isSideBAtMaxY ? EnFaceSide.A : EnFaceSide.B, isAtMaxY: false, frameMin, frameMax, hasSill);
      AddReveal(parts, window, isSideBAtMaxY ? EnFaceSide.B : EnFaceSide.A, isAtMaxY: true, frameMin, frameMax, hasSill);
    }
    AddFrame(parts, SurfacePatterns.WindowKey, window, frameMin, frameMax, frameHalfDepth, withBottom: true);

    static float LayerOf(float band) => MathF.Min(RevealThickness, band * MaxLayerShare);
  }

  /// <summary>
  /// Adds the reveal of one half of the wall: a layer on the edges of the hole, from the middle of the wall to its surface, each
  /// cell of it in the finish of the face it belongs to.
  /// </summary>
  /// <param name="parts">Receives the parts.</param>
  /// <param name="window">The window.</param>
  /// <param name="side">Side of the wall.</param>
  /// <param name="isAtMaxY">Whether that side is at maximum Y.</param>
  /// <param name="innerMin">Minimum corner of what the reveal and the sill leave free (Y unused).</param>
  /// <param name="innerMax">Maximum corner of what they leave free (Y unused).</param>
  /// <param name="hasSill">Whether there is a sill at the bottom.</param>
  private static void AddReveal(List<OpeningPart> parts, Measures window, EnFaceSide side, bool isAtMaxY, NumVector3 innerMin, NumVector3 innerMax, bool hasSill)
  {
    OpeningFinishes finishes = window.Data.Finishes;
    EnPieceSides front = isAtMaxY ? EnPieceSides.MaxY : EnPieceSides.MinY;
    float fromY = isAtMaxY ? 0.0f : -window.HalfDepth, toY = isAtMaxY ? window.HalfDepth : 0.0f;
    float bottom = hasSill ? innerMin.Z : 0.0f;

    // Upright layers over the whole height. Their inner sides end behind the layers at the top and bottom, so no gap opens there.
    AddUpright(0.0f, innerMin.X, 0, EnPieceSides.MinX | EnPieceSides.MaxX);
    AddUpright(innerMax.X, window.Width, finishes.SizeU - 1, EnPieceSides.MinX | EnPieceSides.MaxX);
    AddLevel(innerMax.Z, window.Height, finishes.SizeV - 1);
    if (!hasSill) AddLevel(0.0f, innerMin.Z, 0);

    void AddUpright(float fromX, float toX, int u, EnPieceSides around)
    {
      foreach ((float from, float to, string key) in RunsOf(finishes.SizeV, finishes.OffsetV, window.Height, v => finishes.KeyAt(side, u, v)))
      {
        EnPieceSides ends = (from <= 0.0f ? EnPieceSides.MinZ : EnPieceSides.None) | (to >= window.Height ? EnPieceSides.MaxZ : EnPieceSides.None);
        AddPart(parts, key, new NumVector3(fromX, fromY, MathF.Max(from, bottom)), new NumVector3(toX, toY, to), around | front | ends);
        AddBehind(key, new NumVector3(fromX <= 0.0f ? -RevealOverlap : fromX, fromY, from), new NumVector3(fromX <= 0.0f ? toX : toX + RevealOverlap, toY, to));
        // Its lower end lies inside the sill.
        if (from < bottom) AddPart(parts, key, new NumVector3(fromX, fromY, from), new NumVector3(toX, toY, MathF.Min(to, bottom)), around & ~OuterOf(fromX));
      }
    }

    void AddLevel(float fromZ, float toZ, int v)
    {
      foreach ((float from, float to, string key) in RunsOf(finishes.SizeU, finishes.OffsetU, window.Width, u => finishes.KeyAt(side, u, v)))
      {
        AddPart(parts, key, new NumVector3(MathF.Max(from, innerMin.X), fromY, fromZ), new NumVector3(MathF.Min(to, innerMax.X), toY, toZ),
                EnPieceSides.MinZ | EnPieceSides.MaxZ | front);
        AddBehind(key, new NumVector3(from, fromY, fromZ <= 0.0f ? -RevealOverlap : fromZ), new NumVector3(to, toY, fromZ <= 0.0f ? toZ : toZ + RevealOverlap));
      }
    }

    // The front once more, a little below the surface: it is what may be seen through the joint to the wall and at the corner.
    void AddBehind(string key, NumVector3 min, NumVector3 max)
    {
      if (max.X - min.X <= RevealOverlap + MinSize || max.Z - min.Z <= RevealOverlap + MinSize) return; // no band here
      if (isAtMaxY) max.Y -= JointStep;
      else min.Y += JointStep;
      AddPart(parts, key, min, max, front);
    }

    static EnPieceSides OuterOf(float fromX) => fromX <= 0.0f ? EnPieceSides.MinX : EnPieceSides.MaxX;
  }

  /// <summary>
  /// Divides an edge of the piece into runs of cells with the same finish.
  /// </summary>
  /// <param name="count">Number of cells along the edge of the opening's rect.</param>
  /// <param name="offset">Where the piece starts in the rect, cells.</param>
  /// <param name="length">Length of the piece's edge, meters.</param>
  /// <param name="keyAt">Finish of a cell.</param>
  /// <returns>Start and end of each run in the piece, meters, and its finish.</returns>
  private static IEnumerable<(float From, float To, string Key)> RunsOf(int count, float offset, float length, Func<int, string> keyAt)
  {
    float from = 0.0f;
    for (int cell = 0; cell < count; cell++)
    {
      bool isLast = cell == count - 1;
      if (!isLast && keyAt(cell + 1) == keyAt(cell)) continue;
      float to = isLast ? length : Math.Clamp((cell + 1 - offset) * LevelCoordinates.CellSize, from, length);
      if (to > from) yield return (from, to, keyAt(cell));
      from = to;
    }
  }

  #endregion

  #region Boards

  /// <summary>
  /// Adds the boards around the clear area: upright ones over the whole height, the others between them.
  /// </summary>
  /// <param name="parts">Receives the parts.</param>
  /// <param name="surfaceKey">Surface of the boards.</param>
  /// <param name="opening">The opening.</param>
  /// <param name="outerMin">Minimum corner of the outside (Y unused).</param>
  /// <param name="outerMax">Maximum corner of the outside (Y unused).</param>
  /// <param name="halfDepth">Half the depth of the boards, meters.</param>
  /// <param name="withBottom">Whether to add the board below.</param>
  private static void AddFrame(List<OpeningPart> parts, string surfaceKey, Measures opening, NumVector3 outerMin, NumVector3 outerMax, float halfDepth, bool withBottom)
  {
    if (opening.BandMinU > 0.0f)
      AddPart(parts, surfaceKey, outerMin with { Y = -halfDepth }, new NumVector3(opening.ClearMin.X, halfDepth, outerMax.Z), EnPieceSides.All, EnDimension.Z);
    if (opening.BandMaxU > 0.0f)
      AddPart(parts, surfaceKey, new NumVector3(opening.ClearMax.X, -halfDepth, outerMin.Z), outerMax with { Y = halfDepth }, EnPieceSides.All, EnDimension.Z);
    if (opening.BandMaxV > 0.0f) AddRail(parts, surfaceKey, opening, halfDepth, opening.ClearMax.Z, outerMax.Z);
    if (withBottom && opening.BandMinV > 0.0f) AddRail(parts, surfaceKey, opening, halfDepth, outerMin.Z, opening.ClearMin.Z);
  }

  /// <summary>
  /// Adds a board between the upright ones. Its grain has another direction than theirs, so it can't overlap them: they only
  /// meet, and single pixels could shine through. So the same board lies there once more, a little below the surface and longer.
  /// </summary>
  /// <param name="parts">Receives the parts.</param>
  /// <param name="surfaceKey">Surface of the board.</param>
  /// <param name="opening">The opening.</param>
  /// <param name="halfDepth">Half the depth of the board, meters.</param>
  /// <param name="fromZ">Lower edge, meters.</param>
  /// <param name="toZ">Upper edge, meters.</param>
  private static void AddRail(List<OpeningPart> parts, string surfaceKey, Measures opening, float halfDepth, float fromZ, float toZ)
  {
    EnPieceSides sides = Faces | EnPieceSides.MinZ | EnPieceSides.MaxZ;
    bool isEndMinU = opening.BandMinU <= 0.0f && !opening.Joined.HasFlag(EnJoinedSides.MinU);
    bool isEndMaxU = opening.BandMaxU <= 0.0f && !opening.Joined.HasFlag(EnJoinedSides.MaxU);
    if (isEndMinU) sides |= EnPieceSides.MinX;
    if (isEndMaxU) sides |= EnPieceSides.MaxX;
    AddPart(parts, surfaceKey, new NumVector3(opening.ClearMin.X, -halfDepth, fromZ), new NumVector3(opening.ClearMax.X, halfDepth, toZ), sides, EnDimension.X);

    float behind = halfDepth - MathF.Min(JointStep, halfDepth / 2.0f);
    float fromX = isEndMinU ? 0.0f : opening.ClearMin.X - ReachInto(opening.BandMinU);
    float toX = isEndMaxU ? opening.Width : opening.ClearMax.X + ReachInto(opening.BandMaxU);
    AddPart(parts, surfaceKey, new NumVector3(fromX, -behind, fromZ), new NumVector3(toX, behind, toZ), Faces, EnDimension.X);

    // Half a band is behind the upright board, whatever layer lies at its outer edge. A joined window has a board there too.
    static float ReachInto(float band) => band > 0.0f ? MathF.Min(JointOverlap, band * MaxLayerShare) : JointOverlap;
  }

  /// <summary>Adds a part, unless it is flat.</summary>
  private static void AddPart(List<OpeningPart> parts, string surfaceKey, NumVector3 min, NumVector3 max, EnPieceSides sides, EnDimension? grain = null)
  {
    NumVector3 size = max - min;
    if (size.X <= MinSize / 2.0f || size.Y <= MinSize / 2.0f || size.Z <= MinSize / 2.0f) return;
    parts.Add(new OpeningPart(surfaceKey, min, max, sides, grain));
  }

  #endregion
}
