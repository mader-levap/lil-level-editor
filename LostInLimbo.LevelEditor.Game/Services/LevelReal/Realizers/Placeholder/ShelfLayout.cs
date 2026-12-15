using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// The panels of an open shelf, all in the entity's colour. Stride coordinates.
/// </summary>
/// <param name="Panels">Back, −X side, +X side, then one board per surface (in surface order; none for a surface at the box bottom).</param>
public sealed record ShelfParts(IReadOnlyList<LevelBox> Panels);

/// <summary>
/// Lays out a type with surfaces below its top (a bookcase) as an open shelf instead of a solid box, so what stands
/// in its compartments stays visible (UNDERTAKING_03, "Pieces by key"). Engine-free; everything comes from the type.
/// </summary>
/// <remarks>
/// Only surfaces for the <see cref="EnRestFaces.Bottom"/> rest face count: the shelf is drawn upright in its type's
/// frame, and a surface offered while the type rests on another face lies in that pose's frame, not this one.
/// <para>
/// Local frame, library axes (Z up, local +Y = facing = the open front). The back fills the gap between the box's −Y
/// face and the surfaces below the top, each side the gap between its X face and those surfaces, at full height; each surface gets a
/// <see cref="BoardThickness"/> board under it, spanning the box in X and Y. A gap thinner than
/// <see cref="MinPanelThickness"/> gets a <see cref="BoardThickness"/> panel growing inwards. No facing tab: the open
/// front shows the facing.
/// </para>
/// </remarks>
public static class ShelfLayout
{
  /// <summary>Thickness of a board under a surface, and of a panel whose gap is too thin, metres.</summary>
  public const float BoardThickness = 0.02f;

  /// <summary>Thinnest gap drawn as it is (back or side), metres.</summary>
  public const float MinPanelThickness = 0.005f;

  /// <summary>How far below the top of the box a surface must be to make the type a shelf, metres.</summary>
  public const float ShelfEpsilon = 0.001f;

  /// <summary>
  /// Whether an entity is drawn as an open shelf: it has a <see cref="EnRestFaces.Bottom"/> surface below the top of
  /// its box. A table, whose only surface is its top, stays a plain box.
  /// </summary>
  /// <param name="data">Entity data read from the map.</param>
  /// <returns>True for a shelf.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static bool IsShelf(EntityPieceData data)
  {
    ArgumentNullException.ThrowIfNull(data);
    return Upright(data).Any(surface => surface.Min.Z < data.BoxMax.Z - ShelfEpsilon);
  }

  /// <summary>The surfaces offered while the type rests on its bottom, in type order.</summary>
  private static IEnumerable<LilEntitySurface> Upright(EntityPieceData data) =>
    data.Surfaces.Where(surface => surface.Face == EnRestFaces.Bottom);

  /// <summary>
  /// Lays out an open shelf.
  /// </summary>
  /// <param name="position">Piece position (the entity's pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="data">Entity data read from the map; must be a shelf (<see cref="IsShelf"/>).</param>
  /// <returns>The panels, Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="data"/> is no shelf.</exception>
  public static ShelfParts Layout(NumVector3 position, NumQuaternion rotation, EntityPieceData data)
  {
    if (!IsShelf(data)) throw new ArgumentException($"Entity {data.EntityId} ({data.TypeKey}) has no surface below its top.", nameof(data));
    NumVector3 min = data.BoxMin, max = data.BoxMax;
    var surfaces = Upright(data).ToList();

    // Back and sides enclose the compartments; a surface on the top face (the open top) has no walls.
    var inner = surfaces.Where(surface => surface.Min.Z < max.Z - ShelfEpsilon).ToList();
    float backFront = Inner(min.Y, inner.Min(surface => surface.Min.Y), max.Y, 1.0f);
    float sideMinX = Inner(min.X, inner.Min(surface => surface.Min.X), max.X, 1.0f);
    float sideMaxX = Inner(max.X, inner.Max(surface => surface.Max.X), min.X, -1.0f);

    var panels = new List<LevelBox>
    {
      LocalFrame.ToStrideBox(position, rotation, min, new NumVector3(max.X, backFront, max.Z)),
      LocalFrame.ToStrideBox(position, rotation, min, new NumVector3(sideMinX, max.Y, max.Z)),
      LocalFrame.ToStrideBox(position, rotation, new NumVector3(sideMaxX, min.Y, min.Z), max),
    };
    foreach (LilEntitySurface surface in surfaces)
    {
      float bottom = MathF.Max(min.Z, surface.Min.Z - BoardThickness);
      if (surface.Min.Z - bottom < MinPanelThickness) continue; // On the box bottom: nothing under it to draw.
      panels.Add(LocalFrame.ToStrideBox(position, rotation, new NumVector3(min.X, min.Y, bottom), new NumVector3(max.X, max.Y, surface.Min.Z)));
    }
    return new ShelfParts(panels);
  }

  /// <summary>
  /// The inner end of a panel along one axis: at the surfaces when the gap is thick enough, otherwise
  /// <see cref="BoardThickness"/> in from the outer face; never past the opposite face.
  /// </summary>
  /// <param name="outer">The box face the panel stands on.</param>
  /// <param name="inner">Where the surfaces begin.</param>
  /// <param name="opposite">The opposite box face.</param>
  /// <param name="direction">+1 when inwards is towards +axis, −1 otherwise.</param>
  /// <returns>The inner end, metres.</returns>
  private static float Inner(float outer, float inner, float opposite, float direction)
  {
    float thickness = (inner - outer) * direction;
    if (thickness < MinPanelThickness) thickness = BoardThickness;
    thickness = MathF.Min(thickness, (opposite - outer) * direction);
    return outer + direction * thickness;
  }
}
