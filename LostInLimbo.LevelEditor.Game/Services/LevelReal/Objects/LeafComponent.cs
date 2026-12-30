using System;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Objects;

/// <summary>
/// Makes an entity a leaf of a door or a casement of a window: it stands at the hinge, its parts are its children, and it turns with them.
/// Its <see cref="Leaf"/> takes the orders.
/// </summary>
/// <remarks>Made from code only (<see cref="PieceObjects"/>), so nothing of it is saved in a scene.</remarks>
public sealed class LeafComponent : SyncScript
{
  /// <summary>What turns; null only on a component that wasn't made by <see cref="Create"/>.</summary>
  [DataMemberIgnore]
  public Leaf? Leaf { get; private init; }

  /// <summary>Rotation of the closed leaf.</summary>
  private Quaternion _closed = Quaternion.Identity;

  /// <summary>
  /// Creates the entity of a closed leaf, without parts.
  /// </summary>
  /// <param name="name">Name of the entity.</param>
  /// <param name="leaf">What turns.</param>
  /// <param name="hinge">Where its parts have their pivot, Stride coordinates.</param>
  /// <param name="closed">Rotation of its parts while closed, Stride coordinates.</param>
  /// <returns>The entity.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="leaf"/> is null.</exception>
  public static Entity Create(string name, Leaf leaf, Vector3 hinge, Quaternion closed)
  {
    ArgumentNullException.ThrowIfNull(leaf);
    var entity = new Entity(name) { new LeafComponent { Leaf = leaf, _closed = closed } };
    entity.Transform.Position = hinge;
    entity.Transform.Rotation = closed;
    return entity;
  }

  /// <inheritdoc />
  public override void Update() => Advance((float)Game.UpdateTime.Elapsed.TotalSeconds);

  /// <summary>
  /// Lets time pass, and turns the entity if the leaf moved.
  /// </summary>
  /// <param name="seconds">Time since the last call.</param>
  public void Advance(float seconds)
  {
    if (Leaf == null || !Leaf.Advance(seconds)) return;
    Entity.Transform.Rotation = Leaf.Turn * _closed;
  }
}
