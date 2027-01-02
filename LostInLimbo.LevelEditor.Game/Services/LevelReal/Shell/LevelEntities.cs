using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Spawns entities from the shared unit meshes of <see cref="LevelMeshes"/> and from models, for the level and the debug overlay.
/// </summary>
public static class LevelEntities
{
  /// <summary>Half size of the unit cube, pane, sphere, cylinder and cone.</summary>
  public static readonly Vector3 UnitHalfExtent = new(0.5f);

  /// <summary>Half size of the unit capsule (1 × 2 × 1 m).</summary>
  public static readonly Vector3 UnitCapsuleHalfExtent = new(0.5f, 1.0f, 0.5f);

  /// <summary>
  /// Spawns one of the shared unit meshes, placed and scaled like a box, under a parent.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared unit model, centered on its origin.</param>
  /// <param name="halfExtent">Half size of the unit model, for the bounds.</param>
  /// <param name="box">Placement, Stride coordinates.</param>
  /// <param name="material">Material of this entity (slot 0).</param>
  /// <param name="bounds">Bounds of everything spawned so far; grown by this mesh.</param>
  /// <returns>The spawned entity.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static Entity SpawnMesh(Entity parent, string name, Model mesh, Vector3 halfExtent, LevelBox box, Material material,
                                 ref BoundingBox bounds)
  {
    ArgumentNullException.ThrowIfNull(parent);
    ArgumentNullException.ThrowIfNull(name);
    ArgumentNullException.ThrowIfNull(mesh);
    ArgumentNullException.ThrowIfNull(box);
    ArgumentNullException.ThrowIfNull(material);

    var model = new ModelComponent(mesh);
    // Material slot 0 overridden for this component only; the shared model stays untouched.
    model.Materials[0] = material;

    var entity = new Entity(name) { model, new RestPlaceComponent { Place = box.Center } };
    entity.Transform.Position = box.Center;
    entity.Transform.Rotation = box.Rotation;
    entity.Transform.Scale = box.Scale;
    parent.AddChild(entity);

    // Unit model centered on the origin, transformed like the entity: its world-space box.
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(-halfExtent, halfExtent);
    BoundingBox.Transform(ref unit, ref world, out BoundingBox boxBounds);
    bounds = BoundingBox.Merge(bounds, boxBounds);
    return entity;
  }

  /// <summary>
  /// Spawns a model that is an asset, under a parent.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared model.</param>
  /// <param name="position">Where its pivot goes, Stride coordinates.</param>
  /// <param name="rotation">Its rotation, Stride coordinates.</param>
  /// <param name="scale">Its scale along its own axes, Stride coordinates.</param>
  /// <param name="materials">Materials of its slots for this entity; null for a slot that keeps the model's own.</param>
  /// <param name="castsShadow">Whether it casts shadows.</param>
  /// <param name="bounds">Bounds of everything spawned so far; grown by this model.</param>
  /// <returns>The spawned entity.</returns>
  /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
  public static Entity SpawnModel(Entity parent, string name, Model mesh, Vector3 position, Quaternion rotation, Vector3 scale,
                                  IReadOnlyList<Material?> materials, bool castsShadow, ref BoundingBox bounds)
  {
    ArgumentNullException.ThrowIfNull(parent);
    ArgumentNullException.ThrowIfNull(name);
    ArgumentNullException.ThrowIfNull(mesh);
    ArgumentNullException.ThrowIfNull(materials);

    var model = new ModelComponent(mesh) { IsShadowCaster = castsShadow };
    for (int slot = 0; slot < materials.Count; slot++)
    {
      // Overridden for this component only; the shared model stays untouched.
      if (materials[slot] is { } material) model.Materials[slot] = material;
    }

    var entity = new Entity(name) { model, new RestPlaceComponent { Place = position } };
    entity.Transform.Position = position;
    entity.Transform.Rotation = rotation;
    entity.Transform.Scale = scale;
    parent.AddChild(entity);

    Matrix world = Matrix.Scaling(scale) * Matrix.RotationQuaternion(rotation) * Matrix.Translation(position);
    BoundingBox local = mesh.BoundingBox;
    BoundingBox.Transform(ref local, ref world, out BoundingBox modelBounds);
    bounds = BoundingBox.Merge(bounds, modelBounds);
    return entity;
  }

  /// <summary>
  /// Spawns one entity that draws many rectangles of one material in one instanced draw call. Stride culls them together.
  /// </summary>
  /// <param name="parent">Parent entity. Its transform is ignored: rectangles are placed in the world.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Model of the <see cref="UnitRectangle"/> (<see cref="LevelMeshes.UnitRectangle"/>).</param>
  /// <param name="rectangles">Placements, Stride coordinates; at least one.</param>
  /// <param name="instances">The same rectangles as instances (<see cref="LevelMeshes.CreateInstances"/>).</param>
  /// <param name="material">Material of this entity (slot 0).</param>
  /// <param name="bounds">Bounds of everything spawned so far; grown by the rectangles.</param>
  /// <returns>The spawned entity.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">There are no rectangles.</exception>
  public static Entity SpawnRectangles(Entity parent, string name, Model mesh, IReadOnlyList<LevelRectangle> rectangles, IInstancing instances,
                                       Material material, ref BoundingBox bounds)
  {
    ArgumentNullException.ThrowIfNull(parent);
    ArgumentNullException.ThrowIfNull(name);
    ArgumentNullException.ThrowIfNull(mesh);
    ArgumentNullException.ThrowIfNull(rectangles);
    ArgumentNullException.ThrowIfNull(instances);
    ArgumentNullException.ThrowIfNull(material);
    if (rectangles.Count == 0) throw new ArgumentException("A group needs at least one rectangle.", nameof(rectangles));

    foreach (LevelRectangle rectangle in rectangles) bounds = BoundingBox.Merge(bounds, rectangle.Bounds);

    var model = new ModelComponent(mesh);
    // Material slot 0 overridden for this component only; the shared model stays untouched.
    model.Materials[0] = material;

    var entity = new Entity(name) { model, new InstancingComponent { Type = instances } };
    parent.AddChild(entity);
    return entity;
  }

  /// <summary>
  /// Finds all components of a kind at or below an entity.
  /// </summary>
  /// <typeparam name="T">Kind of component.</typeparam>
  /// <param name="root">Entity; it needn't be in a scene.</param>
  /// <returns>The components, those of a parent before those of its children.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="root"/> is null.</exception>
  public static IEnumerable<T> Find<T>(Entity root) where T : EntityComponent
  {
    ArgumentNullException.ThrowIfNull(root);
    return Below(root);

    static IEnumerable<T> Below(Entity entity)
    {
      foreach (EntityComponent component in entity.Components)
        if (component is T found) yield return found;
      foreach (TransformComponent child in entity.Transform.Children)
        foreach (T found in Below(child.Entity)) yield return found;
    }
  }

  /// <summary>
  /// Frees the instances of every group at or below an entity that own something (<see cref="RectangleInstances"/>). Call it
  /// after the entity was taken out of the scene.
  /// </summary>
  /// <param name="root">Entity that is no longer used.</param>
  /// <exception cref="ArgumentNullException"><paramref name="root"/> is null.</exception>
  public static void ReleaseInstances(Entity root)
  {
    ArgumentNullException.ThrowIfNull(root);
    if (root.Get<InstancingComponent>()?.Type is IDisposable instances) instances.Dispose();
    foreach (TransformComponent child in root.Transform.Children) ReleaseInstances(child.Entity);
  }
}
