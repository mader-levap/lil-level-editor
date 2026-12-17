using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// The boxes of one opening piece: frame members, the sill and an optional glass pane. Stride coordinates.
/// </summary>
/// <param name="Frame">Frame members except the bottom one (jambs, lintel); only the edges with a margin.</param>
/// <param name="Sill">Bottom member (window sill, door threshold); null when the bottom margin is 0.</param>
/// <param name="Glass">Glass pane over the clear area, centred on the wall plane; null when the opening has none.
/// Drawn as a flat two-sided pane, so only its centre, rotation and in-plane size matter.</param>
public sealed record OpeningBoxes(IReadOnlyList<LevelBox> Frame, LevelBox? Sill, LevelBox? Glass);

/// <summary>
/// Lays out an opening piece (door or window) as frame boxes, a sill and an optional glass pane. Engine-free.
/// </summary>
/// <remarks>
/// The frame is exactly the opening's inset bands in the panel frame: jambs at min and max U over the
/// full height, sill and lintel at min and max V between the jambs (so no member overlaps another). A
/// zero margin gives no member. The bottom member (window sill, door threshold) is returned on its own,
/// so it can be coloured differently. The frame stands <see cref="OpeningPieceData.FrameProtrusion"/> proud of both
/// wall surfaces; it stays inside the opening's rect, so it never overlaps the walls around it.
/// <para>
/// A part of a wide window (joined openings) has no jamb on a joined side; its sill, lintel and glass
/// reach that edge instead, so they meet the neighbouring part flush and the parts read as one window.
/// </para>
/// </remarks>
public static class OpeningLayout
{
  /// <summary>
  /// Thickness of the glass pane's placement box, metres; centred on the wall plane. The pane itself is drawn
  /// flat, so this only sizes the box (bounds).
  /// </summary>
  public const float GlassThickness = 0.02f;

  /// <summary>
  /// Lays out the boxes of an opening piece.
  /// </summary>
  /// <param name="position">Piece position (pivot: the piece's minimum corner, inside the rect when trimmed), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="data">Opening data read from the map.</param>
  /// <param name="withGlass">Whether to add a glass pane over the clear area.</param>
  /// <param name="joined">Sides joined to a neighbouring part of the same wide opening; no jamb there.</param>
  /// <returns>Frame members, sill and glass, Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The size or depth is not positive, or the frame protrusion is negative or not finite.</exception>
  public static OpeningBoxes Layout(NumVector3 position, NumQuaternion rotation, OpeningPieceData data, bool withGlass,
                                  EnJoinedSides joined = EnJoinedSides.None)
  {
    ArgumentNullException.ThrowIfNull(data);
    if (!(data.Width > 0.0f) || !(data.Height > 0.0f) || !(data.Depth > 0.0f))
    {
      throw new ArgumentOutOfRangeException(nameof(data), data, "Width, height and depth must be positive.");
    }
    if (!(data.FrameProtrusion >= 0.0f) || !float.IsFinite(data.FrameProtrusion))
    {
      throw new ArgumentOutOfRangeException(nameof(data), data, "Frame protrusion must be finite and not negative.");
    }

    // A joined side has no margin: the clear area (and with it sill, lintel and glass) reaches that edge.
    float marginMinU = joined.HasFlag(EnJoinedSides.MinU) ? 0.0f : data.Inset.MinU;
    float marginMaxU = joined.HasFlag(EnJoinedSides.MaxU) ? 0.0f : data.Inset.MaxU;

    float width = data.Width, height = data.Height;
    float clearMinX = marginMinU, clearMaxX = width - marginMaxU;
    float clearMinZ = data.Inset.MinV, clearMaxZ = height - data.Inset.MaxV;
    float frameHalfDepth = data.Depth / 2.0f + data.FrameProtrusion;

    var frame = new List<LevelBox>();

    // One member spanning [minX, maxX] × [minZ, maxZ] in the panel plane, at frame depth.
    LevelBox Member(float minX, float maxX, float minZ, float maxZ) => LocalFrame.ToStrideBox(position, rotation,
      new NumVector3(minX, -frameHalfDepth, minZ), new NumVector3(maxX, frameHalfDepth, maxZ));

    if (marginMinU > 0.0f) frame.Add(Member(0.0f, clearMinX, 0.0f, height));           // Jamb at min U.
    if (marginMaxU > 0.0f) frame.Add(Member(clearMaxX, width, 0.0f, height));          // Jamb at max U.
    if (data.Inset.MaxV > 0.0f) frame.Add(Member(clearMinX, clearMaxX, clearMaxZ, height)); // Lintel.
    LevelBox? sill = data.Inset.MinV > 0.0f ? Member(clearMinX, clearMaxX, 0.0f, clearMinZ) : null;

    LevelBox? glass = null;
    if (withGlass)
    {
      float glassHalf = GlassThickness / 2.0f;
      glass = LocalFrame.ToStrideBox(position, rotation,
        new NumVector3(clearMinX, -glassHalf, clearMinZ), new NumVector3(clearMaxX, glassHalf, clearMaxZ));
    }

    return new OpeningBoxes(frame, sill, glass);
  }
}
