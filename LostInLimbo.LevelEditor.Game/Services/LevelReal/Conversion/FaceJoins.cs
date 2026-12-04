using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// How far one half of a face piece reaches past each of its four in-plane edges, in metres.
/// </summary>
/// <param name="UMin">Past the edge at minimum U (local −X).</param>
/// <param name="UMax">Past the edge at maximum U (local +X).</param>
/// <param name="VMin">Past the edge at minimum V (local −Z).</param>
/// <param name="VMax">Past the edge at maximum V (local +Z).</param>
public sealed record EdgeExtensions(float UMin, float UMax, float VMin, float VMax)
{
  /// <summary>No extension on any edge.</summary>
  public static readonly EdgeExtensions None = new(0.0f, 0.0f, 0.0f, 0.0f);
}

/// <summary>
/// Edge extensions of both halves of a face piece.
/// </summary>
/// <param name="SideA">Half on side A (facing minus).</param>
/// <param name="SideB">Half on side B (facing plus).</param>
public sealed record FaceExtensions(EdgeExtensions SideA, EdgeExtensions SideB)
{
  /// <summary>No extension on either half.</summary>
  public static readonly FaceExtensions None = new(EdgeExtensions.None, EdgeExtensions.None);
}

/// <summary>
/// Closes the notches at outside corners. Engine-free.
/// </summary>
/// <remarks>
/// <para>
/// Every face piece covers exactly its 1 × 1 rect with the thickness centred on the plane, so where two
/// boundaries meet at a right angle the outside quadrant around their shared edge stays empty (a
/// half-thickness × half-thickness notch). Here the half facing that quadrant is extended past the
/// edge by the other boundary's half thickness.
/// </para>
/// <para>
/// For face F (axis a), an edge at coordinate e along in-plane axis u, and its half on side s:
/// F′ = coplanar face beyond the edge, G = perpendicular face on plane u = e on side s,
/// G′ = the same on the other side. The half extends by thickness(G′) / 2 when F′ and G are open,
/// G′ is not, and axis(F) &lt; axis(G′); the tie-break lets exactly one of the two faces fill the
/// notch, so they never overlap. Exception: when G′ is cut by an opening it has no face piece, so F
/// fills the notch whatever its axis. A wall extended along both U and V also closes the outer vertex.
/// </para>
/// </remarks>
public static class FaceJoins
{
  /// <summary>Index of "no boundary" (open face).</summary>
  private const ushort NoBoundary = 0;

  /// <summary>
  /// Computes the edge extensions of both halves of a face.
  /// </summary>
  /// <param name="space">Space holding the face.</param>
  /// <param name="boundaryTypes">The map's boundary types.</param>
  /// <param name="face">The face.</param>
  /// <returns>Extensions per half.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The face's axis is undefined.</exception>
  public static FaceExtensions Compute(LilSpace space, IReadOnlyList<LilBoundaryType> boundaryTypes, LilFaceRef face)
  {
    ArgumentNullException.ThrowIfNull(space);
    ArgumentNullException.ThrowIfNull(boundaryTypes);

    (EnDimension u, EnDimension v) = InPlaneAxes(face.Axis);
    return new FaceExtensions(
      SideExtensions(space, boundaryTypes, face, u, v, sideB: false),
      SideExtensions(space, boundaryTypes, face, u, v, sideB: true));
  }

  /// <summary>
  /// In-plane axes of a face: U and V, matching the library's panel frame (local X = U, local Z = V).
  /// </summary>
  /// <param name="axis">Face normal.</param>
  /// <returns>U and V.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The axis is undefined.</exception>
  public static (EnDimension U, EnDimension V) InPlaneAxes(EnDimension axis) => axis switch
  {
    EnDimension.X => (EnDimension.Y, EnDimension.Z),
    EnDimension.Y => (EnDimension.X, EnDimension.Z),
    EnDimension.Z => (EnDimension.X, EnDimension.Y),
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Undefined axis."),
  };

  /// <summary>
  /// Extensions of one half on its four edges.
  /// </summary>
  private static EdgeExtensions SideExtensions(LilSpace space, IReadOnlyList<LilBoundaryType> types, LilFaceRef face,
                                               EnDimension u, EnDimension v, bool sideB)
  {
    return new EdgeExtensions(
      EdgeExtension(space, types, face, u, -1, sideB),
      EdgeExtension(space, types, face, u, +1, sideB),
      EdgeExtension(space, types, face, v, -1, sideB),
      EdgeExtension(space, types, face, v, +1, sideB));
  }

  /// <summary>
  /// Extension of one half past one edge.
  /// </summary>
  /// <param name="space">Space.</param>
  /// <param name="types">Boundary types.</param>
  /// <param name="face">Face F.</param>
  /// <param name="along">In-plane axis across the edge.</param>
  /// <param name="direction">−1 for the minimum edge, +1 for the maximum edge.</param>
  /// <param name="sideB">Which half: side B (plus) or side A (minus).</param>
  /// <returns>Extension in metres; 0 when the edge needs none.</returns>
  private static float EdgeExtension(LilSpace space, IReadOnlyList<LilBoundaryType> types, LilFaceRef face,
                                     EnDimension along, int direction, bool sideB)
  {
    LilPoint cell = face.Cell;
    EnDimension normal = face.Axis;

    // F′: coplanar continuation beyond the edge.
    var continuation = new LilFaceRef(With(cell, along, Get(cell, along) + direction), normal);
    if (HasBoundary(space, continuation)) return 0.0f;

    // Perpendicular faces lie on plane along = edge coordinate; the cell owning a face is on its plus side.
    int edge = Get(cell, along) + (direction > 0 ? 1 : 0);
    LilPoint onEdge = With(cell, along, edge);
    int plane = Get(cell, normal);
    var sameSide = new LilFaceRef(With(onEdge, normal, sideB ? plane : plane - 1), along);
    var otherSide = new LilFaceRef(With(onEdge, normal, sideB ? plane - 1 : plane), along);

    if (HasBoundary(space, sameSide)) return 0.0f;
    if (!HasBoundary(space, otherSide)) return 0.0f;
    // Tie-break: the face with the lower axis fills the notch, unless the other face is cut by an
    // opening: such a face gets no face piece, so it cannot fill anything.
    if (normal >= along && !HasOpening(space, otherSide)) return 0.0f;

    return Thickness(space, types, otherSide) / 2.0f;
  }

  /// <summary>Whether a face has a boundary (opening or not).</summary>
  private static bool HasBoundary(LilSpace space, LilFaceRef face) => space.GetFace(face).BoundaryType != NoBoundary;

  /// <summary>Whether a face is cut by an opening (it then has no face piece).</summary>
  private static bool HasOpening(LilSpace space, LilFaceRef face) => space.GetFace(face).Opening != 0;

  /// <summary>Thickness of a face's boundary; 0 when its index is out of range.</summary>
  private static float Thickness(LilSpace space, IReadOnlyList<LilBoundaryType> types, LilFaceRef face)
  {
    ushort index = space.GetFace(face).BoundaryType;
    return index < types.Count ? types[index].Thickness : 0.0f;
  }

  /// <summary>Coordinate of a cell along an axis.</summary>
  private static int Get(LilPoint cell, EnDimension axis) => axis switch
  {
    EnDimension.X => cell.X,
    EnDimension.Y => cell.Y,
    EnDimension.Z => cell.Z,
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Undefined axis."),
  };

  /// <summary>A cell with one coordinate replaced.</summary>
  private static LilPoint With(LilPoint cell, EnDimension axis, int value) => axis switch
  {
    EnDimension.X => new LilPoint(value, cell.Y, cell.Z),
    EnDimension.Y => new LilPoint(cell.X, value, cell.Z),
    EnDimension.Z => new LilPoint(cell.X, cell.Y, value),
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Undefined axis."),
  };
}
