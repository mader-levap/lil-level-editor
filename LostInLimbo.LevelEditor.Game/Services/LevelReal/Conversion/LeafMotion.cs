using System;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// How something opens: it turns about an axis, slides, or does both at once. The same for leaves of doors, casements, sliding doors, drawers
/// and lids. Engine-free.
/// </summary>
/// <param name="Axis">Axis through its pivot that it turns about, in its own (library) axes while closed.</param>
/// <param name="OpenAngle">Angle from closed to fully open, degrees, right-handed about the axis; 0 when it only slides.</param>
/// <param name="Slide">Way from closed to fully open, meters, in the same axes; 0 when it only turns.</param>
public sealed record LeafMotion(EnDimension Axis, float OpenAngle, NumVector3 Slide)
{
  /// <summary>Largest angle that something opens to, degrees either way.</summary>
  private const float LargestAngle = 180.0f;

  /// <summary>
  /// Whether anything moves this way. The catalog of a loaded world may never have been checked.
  /// </summary>
  public bool Moves => MathF.Abs(OpenAngle) <= LargestAngle && NumVector3.Abs(Slide) is var way && float.IsFinite(way.X + way.Y + way.Z)
    && (OpenAngle != 0.0f || way != NumVector3.Zero);

  /// <summary>
  /// Reads how a part of a door or window opens.
  /// </summary>
  /// <param name="hinge">Its hinge.</param>
  /// <returns>The motion; <see cref="Moves"/> tells whether it makes sense.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="hinge"/> is null.</exception>
  public static LeafMotion Of(ThmHinge hinge)
  {
    ArgumentNullException.ThrowIfNull(hinge);
    return new LeafMotion(hinge.Axis, hinge.OpenAngle, NumVector3.Zero);
  }

  /// <summary>
  /// Reads how a moving part of an entity opens.
  /// </summary>
  /// <param name="part">The part.</param>
  /// <returns>The motion; <see cref="Moves"/> tells whether it makes sense.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="part"/> is null.</exception>
  public static LeafMotion Of(ThmMovingPart part)
  {
    ArgumentNullException.ThrowIfNull(part);
    return new LeafMotion(part.Axis, part.OpenAngle, part.Slide);
  }

  /// <summary>
  /// How it is turned away from closed.
  /// </summary>
  /// <param name="openness">How far open it is, 0 to 1.</param>
  /// <returns>Rotation in the Stride axes of its parts.</returns>
  public Quaternion TurnAt(float openness)
  {
    NumVector3 axis = Axis switch
    {
      EnDimension.X => NumVector3.UnitX,
      EnDimension.Y => NumVector3.UnitY,
      _ => NumVector3.UnitZ,
    };
    return LevelCoordinates.ToStrideRotation(NumQuaternion.CreateFromAxisAngle(axis, MathUtil.DegreesToRadians(OpenAngle * openness)));
  }

  /// <summary>
  /// How far it has slid away from closed.
  /// </summary>
  /// <param name="openness">How far open it is, 0 to 1.</param>
  /// <returns>Way in the Stride axes that its parts have while closed, meters.</returns>
  public Vector3 SlideAt(float openness) => LevelCoordinates.ToStridePosition(Slide * openness);
}
