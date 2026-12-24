using System;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Tells which side of a wall is which on a piece of the panel frame. Engine-free.
/// </summary>
/// <remarks>
/// The library's panel rotation points local +Y along +axis on Y faces but along −axis on X and Z
/// faces, so the side is decided from the rotated local Y, never assumed.
/// </remarks>
public static class FaceBoxLayout
{
  /// <summary>
  /// Whether side B (facing plus) is the piece's local +Y side: local +Y then points along +axis.
  /// </summary>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="axis">Face axis (plane normal).</param>
  /// <returns>False when side B is the local −Y side.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The axis is undefined.</exception>
  public static bool IsSideBAtMaxY(NumQuaternion rotation, EnDimension axis)
    => NumVector3.Dot(NumVector3.Transform(NumVector3.UnitY, rotation), AxisUnit(axis)) >= 0.0f;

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
