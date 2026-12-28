using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;

/// <summary>
/// What a realizer gets to draw one layer of a chunk (<see cref="PieceLayer"/>): the layer's entity, the shared meshes, models and
/// materials, and spawn helpers that keep the layer's bounds for camera framing. Made by <see cref="LevelRealService"/> for each
/// layer it draws.
/// </summary>
/// <remarks>
/// Everything is created on first use: a layer whose pieces are all broken or unknown gets no entity from the
/// realizer, and a realizer that only reports problems never touches the engine.
/// </remarks>
public sealed class RealizerContext
{
  /// <summary>Creates the layer entity (under its chunk entity) on first use.</summary>
  private readonly Func<Entity> _createLayerEntity;

  /// <summary>Gets the shared meshes.</summary>
  private readonly Func<LevelMeshes> _meshes;

  /// <summary>Gets the material cache.</summary>
  private readonly Func<LevelMaterials> _materials;

  /// <summary>Gets the models and materials that are assets.</summary>
  private readonly Func<ILevelModels> _models;

  /// <summary>Index of the doors and windows of the map, shared by all chunks of a draw.</summary>
  private readonly Lazy<OpeningPieceIndex> _openings;

  /// <summary>Logs a warning; null to drop them.</summary>
  private readonly Action<string>? _warn;

  /// <summary>Layer entity; null until first requested.</summary>
  private Entity? _layerEntity;

  /// <summary>Backing field of <see cref="Bounds"/>.</summary>
  private BoundingBox _bounds = BoundingBox.Empty;

  /// <summary>
  /// Creates the context of one layer.
  /// </summary>
  /// <param name="createLayerEntity">Creates the layer entity; called at most once.</param>
  /// <param name="meshes">Gets the shared meshes.</param>
  /// <param name="materials">Gets the material cache.</param>
  /// <param name="models">Gets the models and materials that are assets.</param>
  /// <param name="catalog">Theme catalog of the drawn world; null when it has none.</param>
  /// <param name="openings">Index of the doors and windows of the drawn map; made on first use.</param>
  /// <param name="warn">Logs a warning of the realizer; null to drop them.</param>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="catalog"/> and <paramref name="warn"/> is null.</exception>
  public RealizerContext(Func<Entity> createLayerEntity, Func<LevelMeshes> meshes, Func<LevelMaterials> materials, Func<ILevelModels> models,
                         ThmCatalog? catalog, Lazy<OpeningPieceIndex> openings, Action<string>? warn = null)
  {
    _createLayerEntity = createLayerEntity ?? throw new ArgumentNullException(nameof(createLayerEntity));
    _meshes = meshes ?? throw new ArgumentNullException(nameof(meshes));
    _materials = materials ?? throw new ArgumentNullException(nameof(materials));
    _models = models ?? throw new ArgumentNullException(nameof(models));
    Catalog = catalog;
    _openings = openings ?? throw new ArgumentNullException(nameof(openings));
    _warn = warn;
  }

  /// <summary>
  /// Entity of the layer; everything drawn for its pieces, also their lights, goes under it, as it is hidden with them. Created on
  /// first get.
  /// </summary>
  public Entity LayerEntity => _layerEntity ??= _createLayerEntity();

  /// <summary>Whether <see cref="LayerEntity"/> was created.</summary>
  public bool HasLayerEntity => _layerEntity != null;

  /// <summary>
  /// Theme catalog of the drawn world, which describes the assets its pieces name; null for a world made by hand without one.
  /// Not the catalog of new runs: a loaded world brings its own.
  /// </summary>
  public ThmCatalog? Catalog { get; }

  /// <summary>Tells what the parts of doors and windows belong to, whichever chunk their other pieces lie in.</summary>
  public OpeningPieceIndex Openings => _openings.Value;

  /// <summary>
  /// Looks up the asset of a piece in the drawn world's catalog.
  /// </summary>
  /// <param name="key">Piece key.</param>
  /// <param name="asset">The asset; null when there is none.</param>
  /// <returns>False when the catalog lacks the key or the world has no catalog.</returns>
  public bool TryGetAsset(string key, [NotNullWhen(true)] out ThmAsset? asset)
  {
    asset = null;
    return Catalog != null && Catalog.Assets.Assets.TryGetValue(key, out asset);
  }

  /// <summary>
  /// Logs something that is wrong with the world but doesn't keep a piece from being drawn. A broken piece is reported by its
  /// <see cref="PieceRealization"/> instead.
  /// </summary>
  /// <param name="problem">What is wrong. The caller avoids repeating it for every layer.</param>
  public void Warn(string problem) => _warn?.Invoke(problem);

  /// <summary>Shared unit meshes.</summary>
  public LevelMeshes Meshes => _meshes();

  /// <summary>Material cache.</summary>
  public LevelMaterials Materials => _materials();

  /// <summary>Models and materials that are assets.</summary>
  public ILevelModels Models => _models();

  /// <summary>Bounds of everything spawned through this context, Stride coordinates.</summary>
  public BoundingBox Bounds => _bounds;

  /// <summary>
  /// Spawns one of the shared unit meshes, placed and scaled like a box, and grows <see cref="Bounds"/>.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared unit model, centered on its origin.</param>
  /// <param name="halfExtent">Half size of the unit model (see <see cref="LevelEntities"/>).</param>
  /// <param name="box">Placement, Stride coordinates.</param>
  /// <param name="material">Material of this entity (slot 0).</param>
  /// <returns>The spawned entity.</returns>
  public Entity SpawnMesh(Entity parent, string name, Model mesh, Vector3 halfExtent, LevelBox box, Material material)
    => LevelEntities.SpawnMesh(parent, name, mesh, halfExtent, box, material, ref _bounds);

  /// <summary>
  /// Spawns one of the shared unit meshes on an entity that has a place of its own in the level, and moves along with it.
  /// <see cref="Bounds"/> stays as it is, so the mesh has to lie within what the parent draws.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared unit model, centered on its origin.</param>
  /// <param name="box">Placement in the parent's own frame, Stride axes.</param>
  /// <param name="material">Material of this entity (slot 0).</param>
  /// <returns>The spawned entity.</returns>
  public Entity SpawnAttachedMesh(Entity parent, string name, Model mesh, LevelBox box, Material material)
  {
    BoundingBox inParent = BoundingBox.Empty;
    return LevelEntities.SpawnMesh(parent, name, mesh, LevelEntities.UnitHalfExtent, box, material, ref inParent);
  }

  /// <summary>
  /// Spawns a box from the shared unit cube and grows <see cref="Bounds"/>.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="box">Placement, Stride coordinates.</param>
  /// <param name="material">Material of this entity.</param>
  /// <returns>The spawned entity.</returns>
  public Entity SpawnBox(Entity parent, string name, LevelBox box, Material material)
    => SpawnMesh(parent, name, Meshes.UnitCube, LevelEntities.UnitHalfExtent, box, material);

  /// <summary>
  /// Spawns a model that is an asset, and grows <see cref="Bounds"/>.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared model.</param>
  /// <param name="position">Where its pivot goes, Stride coordinates.</param>
  /// <param name="rotation">Its rotation, Stride coordinates.</param>
  /// <param name="scale">Its scale along its own axes, Stride coordinates.</param>
  /// <param name="materials">Materials of its slots for this entity; null for a slot that keeps the model's own.</param>
  /// <param name="castsShadow">Whether it casts shadows.</param>
  /// <returns>The spawned entity.</returns>
  public Entity SpawnModel(Entity parent, string name, Model mesh, Vector3 position, Quaternion rotation, Vector3 scale, IReadOnlyList<Material?> materials, bool castsShadow)
    => LevelEntities.SpawnModel(parent, name, mesh, position, rotation, scale, materials, castsShadow, ref _bounds);

  /// <summary>
  /// Spawns one entity drawing many rectangles of one material in one draw call, and grows <see cref="Bounds"/>.
  /// </summary>
  /// <param name="parent">Parent entity. Its transform is ignored: rectangles are placed in the world.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="rectangles">Placements, Stride coordinates; at least one.</param>
  /// <param name="material">Material of this entity.</param>
  /// <returns>The spawned entity.</returns>
  public Entity SpawnRectangles(Entity parent, string name, IReadOnlyList<LevelRectangle> rectangles, Material material)
    => LevelEntities.SpawnRectangles(parent, name, Meshes.UnitRectangle, rectangles, Meshes.CreateInstances(rectangles), material, ref _bounds);
}
