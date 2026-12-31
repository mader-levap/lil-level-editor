using System;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Objects;

/// <summary>
/// Makes an entity something that opens (<see cref="Objects.Leaf"/>): it stands at the pivot, such as the hinge, its parts are its children, and
/// it turns and slides with them. Its <see cref="Leaf"/> takes the orders.
/// </summary>
/// <remarks>Made from code only (<see cref="PieceObjects"/>), so nothing of it is saved in a scene.</remarks>
public sealed class LeafComponent : SyncScript
{
  /// <summary>What opens; null only on a component that wasn't made by <see cref="Create"/>.</summary>
  [DataMemberIgnore]
  public Leaf? Leaf { get; private init; }

  /// <summary>Rotation of the closed leaf.</summary>
  private Quaternion _closed = Quaternion.Identity;

  /// <summary>Place of the closed leaf.</summary>
  private Vector3 _pivot;

  /// <summary>
  /// Creates the entity of a closed leaf, without parts.
  /// </summary>
  /// <param name="name">Name of the entity.</param>
  /// <param name="leaf">What opens.</param>
  /// <param name="pivot">Where its parts have their pivot while closed, Stride coordinates.</param>
  /// <param name="closed">Rotation of its parts while closed, Stride coordinates.</param>
  /// <returns>The entity.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="leaf"/> is null.</exception>
  public static Entity Create(string name, Leaf leaf, Vector3 pivot, Quaternion closed)
  {
    ArgumentNullException.ThrowIfNull(leaf);
    var entity = new Entity(name) { new LeafComponent { Leaf = leaf, _closed = closed, _pivot = pivot } };
    entity.Transform.Position = pivot;
    entity.Transform.Rotation = closed;
    return entity;
  }

  /// <summary>
  /// Tells where a part is while the leaf is closed, whether it is or not.
  /// </summary>
  /// <param name="part">Child of the leaf's entity.</param>
  /// <returns>Place in the level, Stride coordinates.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="part"/> is null.</exception>
  public Vector3 ClosedPlaceOf(Entity part)
  {
    ArgumentNullException.ThrowIfNull(part);
    return _pivot + Vector3.Transform(part.Transform.Position, _closed);
  }

  /// <inheritdoc />
  public override void Update() => Advance((float)Game.UpdateTime.Elapsed.TotalSeconds);

  /// <summary>
  /// Lets time pass, and moves the entity if the leaf moved.
  /// </summary>
  /// <param name="seconds">Time since the last call.</param>
  public void Advance(float seconds)
  {
    if (Leaf == null || !Leaf.Advance(seconds)) return;
    Entity.Transform.Rotation = Leaf.Turn * _closed;
    Entity.Transform.Position = _pivot + Vector3.Transform(Leaf.Offset, _closed);
  }
}
