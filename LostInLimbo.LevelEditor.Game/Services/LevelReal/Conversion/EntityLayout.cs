using System;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Kind of light a lamp carries.
/// </summary>
public enum EnLightKind
{
  /// <summary>Point light.</summary>
  Point,

  /// <summary>Spot light (shines along its local −Z in Stride).</summary>
  Spot,
}

/// <summary>
/// Where a lamp's light goes. Stride coordinates.
/// </summary>
/// <param name="Kind">Point or spot light.</param>
/// <param name="Position">Light position.</param>
/// <param name="Rotation">Light rotation; a spot light shines along the rotated local −Z.</param>
public sealed record LightPlacement(EnLightKind Kind, Vector3 Position, Quaternion Rotation);

/// <summary>
/// What to draw for one entity box: the body, an optional facing tab and an optional light.
/// </summary>
/// <param name="Body">The type box.</param>
/// <param name="FacingTab">Darker tab on the local +Y face; null when the key has none.</param>
/// <param name="Light">Lamp light; null when the key is not a lamp.</param>
public sealed record EntityVisual(LevelBox Body, LevelBox? FacingTab, LightPlacement? Light);

/// <summary>
/// Lays out an entity piece as its type box, a facing tab and a lamp light (UNDERTAKING_03, "Pieces by key").
/// Engine-free.
/// </summary>
/// <remarks>
/// The type box is given relative to the piece's pivot in the entity's local frame (library axes, Z up,
/// local +Y = facing), rotated by the piece rotation.
/// </remarks>
public static class EntityLayout
{
  /// <summary>Size of the facing tab relative to the +Y face's width and height.</summary>
  public const float FacingTabFraction = 0.3f;

  /// <summary>How far the facing tab stands out of the +Y face, metres.</summary>
  public const float FacingTabDepth = 0.03f;

  /// <summary>How far below the top of a standing lamp's box its light sits, metres.</summary>
  public const float StandingLightDrop = 0.1f;

  /// <summary>How far below the bottom of a ceiling lamp's box its light sits, metres.</summary>
  public const float CeilingLightDrop = 0.05f;

  /// <summary>
  /// Lays out an entity box.
  /// </summary>
  /// <param name="position">Piece position (the entity's pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="data">Entity data read from the map.</param>
  /// <returns>Body, tab and light in Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
  public static EntityVisual Layout(NumVector3 position, NumQuaternion rotation, EntityPieceData data)
  {
    ArgumentNullException.ThrowIfNull(data);
    NumVector3 min = data.BoxMin, max = data.BoxMax;
    NumVector3 center = (min + max) / 2.0f;
    NumVector3 size = max - min;

    LevelBox body = LocalFrame.ToStrideBox(position, rotation, min, max);

    // Tab: centred on the +Y face, a fraction of its width (X) and height (Z), standing out along +Y.
    LevelBox? tab = null;
    if (DebugAssetCatalog.HasFacingTab(data.TypeKey))
    {
      NumVector3 half = new NumVector3(size.X, 0.0f, size.Z) * (FacingTabFraction / 2.0f);
      tab = LocalFrame.ToStrideBox(position, rotation,
        new NumVector3(center.X - half.X, max.Y, center.Z - half.Z),
        new NumVector3(center.X + half.X, max.Y + FacingTabDepth, center.Z + half.Z));
    }

    LightPlacement? light = DebugAssetCatalog.LampKind(data.TypeKey) switch
    {
      EnLampKind.Standing => Point(position, rotation, new NumVector3(center.X, center.Y, max.Z - StandingLightDrop)),
      EnLampKind.Ceiling => Point(position, rotation, new NumVector3(center.X, center.Y, min.Z - CeilingLightDrop)),
      EnLampKind.Wall => Spot(position, rotation, new NumVector3(center.X, max.Y, center.Z)),
      _ => null,
    };

    return new EntityVisual(body, tab, light);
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

  /// <summary>A point light at a local point.</summary>
  private static LightPlacement Point(NumVector3 position, NumQuaternion rotation, NumVector3 local)
    => new(EnLightKind.Point, LocalPoint(position, rotation, local), Quaternion.Identity);

  /// <summary>A spot light at a local point, shining along the entity's +Y.</summary>
  private static LightPlacement Spot(NumVector3 position, NumQuaternion rotation, NumVector3 local)
  {
    Vector3 facing = LocalDirection(rotation, NumVector3.UnitY);
    // Stride spot lights shine along their local −Z.
    return new LightPlacement(EnLightKind.Spot, LocalPoint(position, rotation, local), Orientation.FromTo(-Vector3.UnitZ, facing));
  }
}
