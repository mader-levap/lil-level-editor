using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// What to draw for one entity box: the body and an optional facing tab.
/// </summary>
/// <param name="Body">The type box.</param>
/// <param name="FacingTab">Darker tab on the local +Y face; null for a flat entity.</param>
public sealed record EntityVisual(LevelBox Body, LevelBox? FacingTab);

/// <summary>
/// Lays out an entity piece as its type box and a facing tab. Engine-free.
/// </summary>
/// <remarks>
/// The type box is given relative to the piece's pivot in the entity's local frame (library axes, Z up,
/// local +Y = facing), rotated by the piece rotation.
/// </remarks>
public static class EntityLayout
{
  /// <summary>Size of the facing tab relative to the +Y face's width and height.</summary>
  public const float FacingTabFraction = 0.3f;

  /// <summary>How far the facing tab stands out of the +Y face, meters.</summary>
  public const float FacingTabDepth = 0.03f;

  /// <summary>
  /// Least height of an entity with a facing tab, meters. Things that lie flat, like a carpet, have no room for one.
  /// </summary>
  public const float MinTabHeight = 0.02f;

  /// <summary>
  /// Lays out an entity box.
  /// </summary>
  /// <param name="position">Piece position (the entity's pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="data">Entity data read from the map.</param>
  /// <returns>Body and tab in Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static EntityVisual Layout(NumVector3 position, NumQuaternion rotation, EntityPieceData data)
  {
    ArgumentNullException.ThrowIfNull(data);
    NumVector3 min = data.BoxMin, max = data.BoxMax;
    NumVector3 center = (min + max) / 2.0f;
    NumVector3 size = max - min;

    LevelBox body = LocalFrame.ToStrideBox(position, rotation, min, max);

    // Tab: centered on the +Y face, a fraction of its width (X) and height (Z), standing out along +Y.
    LevelBox? tab = null;
    if (size.Z >= MinTabHeight)
    {
      NumVector3 half = new NumVector3(size.X, 0.0f, size.Z) * (FacingTabFraction / 2.0f);
      tab = LocalFrame.ToStrideBox(position, rotation,
        new NumVector3(center.X - half.X, max.Y, center.Z - half.Z),
        new NumVector3(center.X + half.X, max.Y + FacingTabDepth, center.Z + half.Z));
    }

    return new EntityVisual(body, tab);
  }

  /// <summary>
  /// Converts a local point of the entity frame to Stride coordinates.
  /// </summary>
  /// <param name="position">Pivot, library frame.</param>
  /// <param name="rotation">Rotation, library frame.</param>
  /// <param name="local">Point in the entity's local frame.</param>
  /// <returns>Stride position.</returns>
  public static Vector3 LocalPoint(NumVector3 position, NumQuaternion rotation, NumVector3 local)
    => LevelCoordinates.ToStridePosition(position + NumVector3.Transform(local, rotation));

  /// <summary>
  /// Converts a local direction of the entity frame to a Stride direction.
  /// </summary>
  /// <param name="rotation">Rotation, library frame.</param>
  /// <param name="local">Direction in the entity's local frame.</param>
  /// <returns>Stride direction.</returns>
  public static Vector3 LocalDirection(NumQuaternion rotation, NumVector3 local)
    => LevelCoordinates.ToStridePosition(NumVector3.Transform(local, rotation));
}
