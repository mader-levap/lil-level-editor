using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Where the entities of a map are drawn: their pieces are shifted off thick walls and floors. For parts of the debug overlay that
/// belong to entities. Engine-free.
/// </summary>
internal sealed class DrawnEntities
{
  /// <summary>The first piece of each entity that has a sound one, by entity id.</summary>
  private readonly Dictionary<int, LilPiece> _pieces = [];

  /// <summary>Only <see cref="Of"/> makes one.</summary>
  private DrawnEntities()
  {
  }

  /// <summary>
  /// Finds the pieces drawn for entities.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>Where its entities are drawn.</returns>
  public static DrawnEntities Of(LilMap map)
  {
    var drawn = new DrawnEntities();
    foreach (LilPiece piece in map.Pieces)
    {
      if (piece.Source.Kind == EnPieceSource.Entity && PieceTransformCheck.TryCheck(piece, out _)) drawn._pieces.TryAdd(piece.Source.Id, piece);
    }
    return drawn;
  }

  /// <summary>
  /// Gets where an entity is drawn.
  /// </summary>
  /// <param name="entity">The entity.</param>
  /// <returns>Place of its piece, or its own without a sound piece; that one may be not finite.</returns>
  public (NumVector3 Position, NumQuaternion Rotation) PlaceOf(LilEntity entity) =>
    _pieces.TryGetValue(entity.Id, out LilPiece? piece) ? (piece.Position, piece.Rotation) : (entity.Position, entity.Rotation);

  /// <summary>Tells whether every component of a vector is finite.</summary>
  /// <param name="vector">Vector.</param>
  /// <returns>True when it is.</returns>
  public static bool IsFinite(NumVector3 vector) => float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);

  /// <summary>Tells whether every component of a rotation is finite.</summary>
  /// <param name="rotation">Rotation.</param>
  /// <returns>True when it is.</returns>
  public static bool IsFinite(NumQuaternion rotation) =>
    float.IsFinite(rotation.X) && float.IsFinite(rotation.Y) && float.IsFinite(rotation.Z) && float.IsFinite(rotation.W);
}
