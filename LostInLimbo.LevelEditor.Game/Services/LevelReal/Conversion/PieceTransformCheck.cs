using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Checks that a piece's transform can be turned into Stride transforms. Engine-free.
/// </summary>
/// <remarks>
/// Generated maps are sound; this guards against corrupt or hand-edited ones. A NaN position would poison the chunk
/// bounds (and through them camera framing), a zero rotation makes layouts throw, and a non-unit one scales and skews
/// boxes (<see cref="NumVector3.Transform(NumVector3, NumQuaternion)"/> assumes unit length).
/// </remarks>
public static class PieceTransformCheck
{
  /// <summary>
  /// Largest accepted difference of a rotation's length from 1: generous for float drift, small enough that the
  /// resulting scale error (twice the difference) stays invisible.
  /// </summary>
  public const float RotationLengthTolerance = 1e-3f;

  /// <summary>
  /// Checks a piece's position and rotation.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="problem">Why the transform is unusable; null when it is usable.</param>
  /// <returns>True when the position is finite and the rotation is a finite, (nearly) unit quaternion.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="piece"/> is null.</exception>
  public static bool TryCheck(LilPiece piece, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(piece);

    NumVector3 position = piece.Position;
    if (!(float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z)))
    {
      problem = $"position {position} is not finite";
      return false;
    }

    NumQuaternion rotation = piece.Rotation;
    float length = rotation.Length();
    if (!float.IsFinite(length) || MathF.Abs(length - 1.0f) > RotationLengthTolerance)
    {
      problem = $"rotation {rotation} is not a unit quaternion (length {length})";
      return false;
    }

    problem = null;
    return true;
  }
}
