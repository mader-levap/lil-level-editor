using System;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Objects;

/// <summary>
/// Puts what a realizer spawned for a piece into an entity of its own when the piece is more than something to look at: a lamp, a part of a
/// door or window that opens, or a moving part of an entity. Everything keeps its place in the level.
/// </summary>
public static class PieceObjects
{
  /// <summary>
  /// Whether a piece opens, so that it needs entities that can be turned.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <returns>True for a part of a door or window that turns on a hinge.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool Opens(RealizerContext context, LilMap map, int pieceIndex, ThmAsset asset)
  {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(asset);
    return asset.Kind == EnThmAssetKind.OpeningPart && context.Openings.TryFind(map, pieceIndex, out _, out ThmOpeningComponent? component, out _)
      && OpeningLeaves.IsOnHinge(component);
  }

  /// <summary>
  /// Hangs a part of a door or window on its hinge, if it has one: all parts of a leaf get under one entity.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="spawnedBefore">Number of entities in the layer (<see cref="RealizerContext.SpawnedCount"/>) before the piece was spawned.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void Hang(RealizerContext context, LilMap map, int pieceIndex, ThmAsset asset, int spawnedBefore)
  {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(asset);
    if (context.SpawnedCount == spawnedBefore || asset.Kind != EnThmAssetKind.OpeningPart
        || !context.Openings.TryFind(map, pieceIndex, out ThmAsset? model, out ThmOpeningComponent? component, out _)
        || !OpeningLeaves.IsOnHinge(component)) return;

    LilPiece piece = map.Pieces[pieceIndex];
    int number = OpeningLeaves.NumberOf(model, component);
    Entity? leaf = context.LayerEntity.Transform.Children.Take(spawnedBefore).Select(child => child.Entity)
      .FirstOrDefault(entity => entity.Get<LeafComponent>()?.Leaf is { } known && known.OwnerId == piece.Source.Id && known.Owner == EnPieceSource.Opening && known.Number == number);
    if (leaf == null)
    {
      leaf = LeafComponent.Create($"Leaf {number} of opening #{piece.Source.Id}",
                                  new Leaf(EnPieceSource.Opening, piece.Source.Id, number, LeafMotion.Of(component.Hinge!)), // checked by IsOnHinge
                                  LevelCoordinates.ToStridePosition(piece.Position), LevelCoordinates.ToStrideRotation(piece.Rotation));
      Adopt(context, leaf, spawnedBefore);
      context.LayerEntity.AddChild(leaf);
    }
    else
    {
      Adopt(context, leaf, spawnedBefore);
    }
  }

  /// <summary>
  /// Puts everything spawned for a moving part of an entity under an entity of its own that opens. A part that can't move stays where it is.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="piece">The part as if it were a piece of its own: the piece of its entity, moved to the pivot of the closed part.</param>
  /// <param name="number">Its number within the entity, from 1.</param>
  /// <param name="part">What the catalog says about it.</param>
  /// <param name="spawnedBefore">Number of entities in the layer before the part was spawned.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void AddMovingPart(RealizerContext context, LilPiece piece, int number, ThmMovingPart part, int spawnedBefore)
  {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(piece);
    LeafMotion motion = LeafMotion.Of(part);
    if (context.SpawnedCount == spawnedBefore || !motion.Moves) return;
    Entity leaf = LeafComponent.Create($"Part {number} of entity #{piece.Source.Id}", new Leaf(EnPieceSource.Entity, piece.Source.Id, number, motion),
                                       LevelCoordinates.ToStridePosition(piece.Position), LevelCoordinates.ToStrideRotation(piece.Rotation));
    Adopt(context, leaf, spawnedBefore);
    context.LayerEntity.AddChild(leaf);
  }

  /// <summary>
  /// Puts everything spawned for a lamp into one entity.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="lamp">Entity of the lamp, which gets into the layer.</param>
  /// <param name="spawnedBefore">Number of entities in the layer before the piece was spawned.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void AddLamp(RealizerContext context, Entity lamp, int spawnedBefore)
  {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(lamp);
    Adopt(context, lamp, spawnedBefore);
    context.LayerEntity.AddChild(lamp);
  }

  /// <summary>Moves the last entities of a layer under another one.</summary>
  private static void Adopt(RealizerContext context, Entity owner, int spawnedBefore)
  {
    if (context.SpawnedCount == spawnedBefore) return;
    foreach (Entity part in context.LayerEntity.Transform.Children.Skip(spawnedBefore).Select(child => child.Entity).ToArray()) MoveUnder(part, owner);
  }

  /// <summary>
  /// Makes an entity the child of another one without moving it. Neither may lie under anything that is moved, turned or scaled.
  /// </summary>
  /// <param name="child">Entity.</param>
  /// <param name="parent">Its new parent, which isn't scaled.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void MoveUnder(Entity child, Entity parent)
  {
    ArgumentNullException.ThrowIfNull(child);
    ArgumentNullException.ThrowIfNull(parent);
    Quaternion back = Quaternion.Invert(parent.Transform.Rotation);
    child.Transform.Position = Vector3.Transform(child.Transform.Position - parent.Transform.Position, back);
    child.Transform.Rotation *= back;
    child.Transform.Parent = null; // out of the layer first
    parent.AddChild(child);
  }
}
