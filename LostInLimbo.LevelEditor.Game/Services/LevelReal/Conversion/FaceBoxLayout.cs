using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One box to draw: a unit cube centred on <see cref="Center"/>, rotated and scaled. Stride coordinates.
/// </summary>
/// <param name="Center">Centre, Stride coordinates.</param>
/// <param name="Rotation">Rotation, Stride frame.</param>
/// <param name="Scale">Size along the box's local axes, Stride frame.</param>
public sealed record LevelBox(Vector3 Center, Quaternion Rotation, Vector3 Scale);

/// <summary>
/// The two half-thickness boxes of one face piece: side A (facing minus) and side B (facing plus).
/// </summary>
/// <param name="SideA">Half on the minus side of the face plane.</param>
/// <param name="SideB">Half on the plus side of the face plane.</param>
public sealed record FaceBoxes(LevelBox SideA, LevelBox SideB);

/// <summary>
/// Lays out a face piece as two half-thickness boxes, so each side can show its own finish.
/// Engine-free.
/// </summary>
/// <remarks>
/// <para>
/// Panel frame (UNDERTAKING_03, "Reading pieces"): the piece pivot is the face's minimum corner;
/// local X = U, local Z = V, local Y = across the face; the thickness is centred on local Y = 0.
/// A 1 × 1 face therefore spans local X and Z from 0 to 1, widened per half by its <see cref="EdgeExtensions"/>.
/// </para>
/// <para>
/// The library's panel rotation points local +Y along +axis on Y faces but along −axis on X and Z
/// faces, so the side of each half is decided from the rotated local Y, never assumed.
/// </para>
/// </remarks>
public static class FaceBoxLayout
{
  /// <summary>Face edge length along local X and Z, in metres.</summary>
  private const float FaceSize = 1.0f;

  /// <summary>
  /// Lays out the two halves of a face piece.
  /// </summary>
  /// <param name="position">Piece position (pivot), library space frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="axis">Face axis (plane normal).</param>
  /// <param name="thickness">Boundary thickness in metres, &gt; 0.</param>
  /// <param name="extensions">Edge extensions per half; null for none.</param>
  /// <returns>The two halves in Stride coordinates.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The thickness is not positive and finite, or the axis is undefined.</exception>
  public static FaceBoxes Layout(NumVector3 position, NumQuaternion rotation, EnDimension axis, float thickness,
                                 FaceExtensions? extensions = null)
  {
    extensions ??= FaceExtensions.None;
    if (!float.IsFinite(thickness) || thickness <= 0.0f)
    {
      throw new ArgumentOutOfRangeException(nameof(thickness), thickness, "Thickness must be positive and finite.");
    }

    // Which way local +Y points: along +axis means local +Y is side B.
    NumVector3 localYInSpace = NumVector3.Transform(NumVector3.UnitY, rotation);
    float sideBSign = NumVector3.Dot(localYInSpace, AxisUnit(axis)) >= 0.0f ? 1.0f : -1.0f;

    float quarter = thickness / 4.0f;
    LevelBox sideB = Half(position, rotation, sideBSign * quarter, thickness / 2.0f, extensions.SideB);
    LevelBox sideA = Half(position, rotation, -sideBSign * quarter, thickness / 2.0f, extensions.SideA);
    return new FaceBoxes(sideA, sideB);
  }

  /// <summary>
  /// Lays out one half in the panel frame and converts it to a Stride box.
  /// </summary>
  /// <param name="position">Piece pivot, library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="centerY">Centre of the half across the face (local Y).</param>
  /// <param name="depth">Size of the half across the face.</param>
  /// <param name="edges">Edge extensions of the half.</param>
  /// <returns>Stride box.</returns>
  private static LevelBox Half(NumVector3 position, NumQuaternion rotation, float centerY, float depth, EdgeExtensions edges)
  {
    // Local X spans [−UMin, 1 + UMax], local Z spans [−VMin, 1 + VMax].
    float minX = -edges.UMin, maxX = FaceSize + edges.UMax;
    float minZ = -edges.VMin, maxZ = FaceSize + edges.VMax;
    var localCenter = new NumVector3((minX + maxX) / 2.0f, centerY, (minZ + maxZ) / 2.0f);
    var localScale = new NumVector3(maxX - minX, depth, maxZ - minZ);
    return Half(position, rotation, localCenter, localScale);
  }

  /// <summary>
  /// Converts one half from the library panel frame to a Stride box.
  /// </summary>
  /// <param name="position">Piece pivot, library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="localCenter">Centre of the half in the panel frame.</param>
  /// <param name="localScale">Size of the half in the panel frame.</param>
  /// <returns>Stride box.</returns>
  private static LevelBox Half(NumVector3 position, NumQuaternion rotation, NumVector3 localCenter, NumVector3 localScale)
  {
    NumVector3 center = position + NumVector3.Transform(localCenter, rotation);
    return new LevelBox(
      LevelCoordinates.ToStridePosition(center),
      LevelCoordinates.ToStrideRotation(rotation),
      LevelCoordinates.ToStrideScale(localScale));
  }

  /// <summary>
  /// Unit vector of a library axis.
  /// </summary>
  /// <param name="axis">Axis.</param>
  /// <returns>+X, +Y or +Z.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The axis is undefined.</exception>
  private static NumVector3 AxisUnit(EnDimension axis) => axis switch
  {
    EnDimension.X => NumVector3.UnitX,
    EnDimension.Y => NumVector3.UnitY,
    EnDimension.Z => NumVector3.UnitZ,
    _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Undefined axis."),
  };
}
