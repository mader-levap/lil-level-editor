using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.LevelReal;

/// <summary>
/// Level realization: turns generated level data into Stride entities under one root entity.
/// </summary>
public interface ILevelRealService
{
  /// <summary>
  /// Removes everything the service spawned. Safe to call at any time, also before anything was spawned.
  /// </summary>
  void Clear();

  /// <summary>
  /// Clears, then builds the whole level from a world's pieces. Frames the camera on the first build
  /// of the app session that draws anything.
  /// </summary>
  /// <param name="world">World to show.</param>
  /// <remarks>Phases E2 and E3: face and opening pieces; other piece keys are counted and skipped.</remarks>
  void Rebuild(LilWorld world);
}

/// <summary>
/// Level realization service. Owns the <c>Level</c> root entity in the scene, the shared meshes and
/// the material cache; everything it spawns is a child of <c>Level</c>, so clearing leaks nothing.
/// </summary>
/// <remarks>
/// Registered in <c>LostInLimboEditor.PrepareContext</c>, before the scene system, the graphics device
/// and the content manager exist; they are resolved on first use. Driven by <see cref="LevelRealScript"/>.
/// Hierarchy: <c>Level</c> → <c>Space {id}</c> → <c>Chunk (x, y, z)</c> → piece entities.
/// </remarks>
public sealed class LevelRealService : GameServiceBase, ILevelRealService, IDisposable
{
  /// <summary>Name of the root entity.</summary>
  private const string RootEntityName = "Level";

  /// <summary>Most broken pieces described one by one in the log per build; the rest are only counted.</summary>
  private const int MaxReportedProblems = 5;

  /// <summary>Game services; the engine systems are resolved from them on first use.</summary>
  private readonly IServiceRegistry _services;

  /// <summary>Root entity of everything spawned; null until first needed.</summary>
  private Entity? _root;

  /// <summary>Shared meshes; null until first needed.</summary>
  private LevelMeshes? _meshes;

  /// <summary>Material cache; null until first needed.</summary>
  private LevelMaterials? _materials;

  /// <summary>Whether the camera was framed on a build already; done once per app session.</summary>
  private bool _cameraFramed;

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="services">Game services (engine systems may not be registered yet).</param>
  public LevelRealService(IServiceRegistry services)
  {
    _services = services ?? throw new ArgumentNullException(nameof(services));
  }

  #region Commands

  /// <inheritdoc />
  public void Clear()
  {
    // Detaching the children from the root removes them (and their subtrees) from the scene.
    _root?.Transform.Children.Clear();
  }

  /// <inheritdoc />
  public void Rebuild(LilWorld world)
  {
    ArgumentNullException.ThrowIfNull(world);
    ObjectDisposedException.ThrowIf(_disposed, this);
    Clear();

    LilMap? map = world.Map;
    if (map == null) return;

    int drawnFaces = 0;
    int drawnOpenings = 0;
    var skippedByKey = new SortedDictionary<string, int>(StringComparer.Ordinal);
    var problems = new List<string>();
    BoundingBox bounds = BoundingBox.Empty;

    foreach (PieceGroup group in PieceGrouping.Group(map.Pieces))
    {
      Entity? chunkEntity = null;
      foreach (int pieceIndex in group.PieceIndices)
      {
        LilPiece piece = map.Pieces[pieceIndex];
        string key = PieceKey(map, piece);
        if (DebugAssetCatalog.IsFacePiece(key))
        {
          if (!FacePieceReader.TryRead(map, piece, out FacePieceData? face, out string? problem))
          {
            problems.Add($"piece {pieceIndex} ({key}): {problem}");
            continue;
          }

          chunkEntity ??= ChunkEntity(group);
          SpawnFacePiece(chunkEntity, key, piece, face, ref bounds);
          drawnFaces++;
        }
        else if (DebugAssetCatalog.IsOpeningPiece(key))
        {
          if (!OpeningPieceReader.TryRead(map, piece, out OpeningPieceData? opening, out string? problem))
          {
            problems.Add($"piece {pieceIndex} ({key}): {problem}");
            continue;
          }

          chunkEntity ??= ChunkEntity(group);
          SpawnOpeningPiece(chunkEntity, key, piece, opening, ref bounds);
          drawnOpenings++;
        }
        else
        {
          skippedByKey[key] = skippedByKey.GetValueOrDefault(key) + 1;
        }
      }
    }

    LogBuild(drawnFaces, drawnOpenings, skippedByKey, problems);

    if (drawnFaces + drawnOpenings > 0 && !_cameraFramed)
    {
      _cameraFramed = FrameCamera(bounds);
    }
  }

  /// <summary>
  /// Removes everything, takes the root entity out of the scene and disposes the shared meshes.
  /// </summary>
  public void Dispose()
  {
    if (_disposed) return;
    _disposed = true;

    Clear();
    if (_root != null) _root.Scene = null;
    _root = null;
    _meshes?.Dispose();
    _meshes = null;
    _materials = null;
  }

  #endregion

  #region Building

  /// <summary>
  /// Gets a piece's asset key from the string table.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>The key; a placeholder naming the bad index when it is out of range.</returns>
  private static string PieceKey(LilMap map, LilPiece piece)
  {
    int index = piece.AssetKey;
    return index >= 0 && index < map.Strings.Count ? map.Strings[index] : $"<bad key index {index}>";
  }

  /// <summary>
  /// Creates the entity of one chunk under its space's entity.
  /// </summary>
  /// <param name="group">The chunk's pieces.</param>
  /// <returns>Chunk entity.</returns>
  private Entity ChunkEntity(PieceGroup group)
  {
    string spaceName = $"Space {group.SpaceId}";
    Entity root = Root();
    Entity? space = root.Transform.Children.Select(child => child.Entity).FirstOrDefault(entity => entity.Name == spaceName);
    if (space == null)
    {
      space = new Entity(spaceName);
      root.AddChild(space);
    }

    var chunk = new Entity($"Chunk ({group.ChunkKey.X}, {group.ChunkKey.Y}, {group.ChunkKey.Z})");
    space.AddChild(chunk);
    return chunk;
  }

  /// <summary>
  /// Spawns a face piece as two half-thickness boxes, each with its side's finish colour.
  /// </summary>
  /// <param name="parent">Chunk entity.</param>
  /// <param name="key">Piece key (for the entity name).</param>
  /// <param name="piece">The piece.</param>
  /// <param name="face">Face data read from the map.</param>
  /// <param name="bounds">Bounds of everything drawn; grown by this piece.</param>
  private void SpawnFacePiece(Entity parent, string key, LilPiece piece, FacePieceData face, ref BoundingBox bounds)
  {
    FaceBoxes boxes = FaceBoxLayout.Layout(piece.Position, piece.Rotation, face.Face.Axis, face.Thickness, face.Extensions);
    LevelMaterials materials = Materials();

    var entity = new Entity($"{key} {face.Face.Cell}/{face.Face.Axis}");
    SpawnBox(entity, "A", boxes.SideA, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FinishColor(face.FinishKeyA)), ref bounds);
    SpawnBox(entity, "B", boxes.SideB, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FinishColor(face.FinishKeyB)), ref bounds);
    parent.AddChild(entity);
  }

  /// <summary>
  /// Spawns an opening piece: frame members and sill (a door's threshold), plus a glass pane for windows.
  /// </summary>
  /// <param name="parent">Chunk entity.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="opening">Opening data read from the map.</param>
  /// <param name="bounds">Bounds of everything drawn; grown by this piece.</param>
  private void SpawnOpeningPiece(Entity parent, string key, LilPiece piece, OpeningPieceData opening, ref BoundingBox bounds)
  {
    OpeningBoxes boxes = OpeningLayout.Layout(piece.Position, piece.Rotation, opening, DebugAssetCatalog.HasGlass(key));
    LevelMaterials materials = Materials();
    Material frameMaterial = materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FrameColor(key));

    var entity = new Entity($"{key} #{opening.OpeningId}");
    for (int index = 0; index < boxes.Frame.Count; index++)
    {
      SpawnBox(entity, $"Frame {index}", boxes.Frame[index], frameMaterial, ref bounds);
    }
    if (boxes.Glass != null)
    {
      Entity glass = SpawnBox(entity, "Glass", boxes.Glass, materials.Get(EnMaterialKind.Glass, DebugAssetCatalog.GlassColor), ref bounds);
      glass.Get<ModelComponent>().IsShadowCaster = false;
    }
    if (boxes.Sill != null)
    {
      SpawnBox(entity, "Sill", boxes.Sill, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.SillColor(key)), ref bounds);
    }
    parent.AddChild(entity);
  }

  /// <summary>
  /// Spawns a box from the shared unit cube.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="box">Box placement, Stride coordinates.</param>
  /// <param name="material">Material of this entity.</param>
  /// <param name="bounds">Bounds of everything drawn; grown by this box.</param>
  /// <returns>The spawned entity.</returns>
  private Entity SpawnBox(Entity parent, string name, LevelBox box, Material material, ref BoundingBox bounds)
  {
    var model = new ModelComponent(Meshes().UnitCube);
    // Material slot 0 overridden for this component only; the shared model stays untouched.
    model.Materials[0] = material;

    var entity = new Entity(name) { model };
    entity.Transform.Position = box.Center;
    entity.Transform.Rotation = box.Rotation;
    entity.Transform.Scale = box.Scale;
    parent.AddChild(entity);

    // Unit cube centred on the origin, transformed like the entity: its world-space box.
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox boxBounds);
    bounds = BoundingBox.Merge(bounds, boxBounds);
    return entity;
  }

  /// <summary>
  /// Logs one summary line per build, plus the first few broken pieces.
  /// </summary>
  /// <param name="drawnFaces">Face pieces drawn.</param>
  /// <param name="drawnOpenings">Opening pieces drawn.</param>
  /// <param name="skippedByKey">Pieces not drawn yet, by key.</param>
  /// <param name="problems">Broken pieces.</param>
  private void LogBuild(int drawnFaces, int drawnOpenings, SortedDictionary<string, int> skippedByKey, List<string> problems)
  {
    string skipped = skippedByKey.Count == 0
      ? "none"
      : string.Join(", ", skippedByKey.Select(entry => $"{entry.Key} × {entry.Value}"));
    Log.Info($"LevelReal: built {drawnFaces} face pieces, {drawnOpenings} opening pieces; skipped: {skipped}; broken: {problems.Count}.");

    foreach (string problem in problems.Take(MaxReportedProblems))
    {
      Log.Warning($"LevelReal: broken {problem}");
    }
  }

  /// <summary>
  /// Moves the scene's main camera to a 3/4 view of the given bounds.
  /// </summary>
  /// <param name="bounds">Bounds to show, Stride coordinates.</param>
  /// <returns>True when a camera was found and moved.</returns>
  private bool FrameCamera(BoundingBox bounds)
  {
    SceneSystem sceneSystem = Require<SceneSystem>();
    CameraComponent? camera = sceneSystem.GraphicsCompositor?.Cameras.Count > 0
      ? sceneSystem.GraphicsCompositor.Cameras[0].Camera
      : null;
    if (camera?.Entity == null)
    {
      Log.Warning("LevelReal: no camera in the compositor's first slot; the view was not framed.");
      return false;
    }

    // Stride gives the field of view in degrees.
    CameraPlacement placement = CameraFraming.Frame(
      bounds, MathUtil.DegreesToRadians(camera.VerticalFieldOfView), camera.ActuallyUsedAspectRatio);
    camera.Entity.Transform.Position = placement.Position;
    camera.Entity.Transform.Rotation = placement.Rotation;
    return true;
  }

  #endregion

  #region Lazy engine access

  /// <summary>
  /// Gets the root entity, creating it in the root scene on first use.
  /// </summary>
  /// <returns>Root entity.</returns>
  /// <exception cref="InvalidOperationException">The scene system has no running scene.</exception>
  private Entity Root()
  {
    if (_root != null) return _root;

    SceneSystem sceneSystem = Require<SceneSystem>();
    Scene rootScene = sceneSystem.SceneInstance?.RootScene
      ?? throw new InvalidOperationException("LevelReal: the scene system has no root scene yet.");
    _root = new Entity(RootEntityName);
    rootScene.Entities.Add(_root);
    return _root;
  }

  /// <summary>
  /// Gets the shared meshes, creating them on first use.
  /// </summary>
  /// <returns>Shared meshes.</returns>
  private LevelMeshes Meshes()
  {
    _meshes ??= new LevelMeshes(_services);
    return _meshes;
  }

  /// <summary>
  /// Gets the material cache, creating it on first use.
  /// </summary>
  /// <returns>Material cache.</returns>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  private LevelMaterials Materials()
  {
    if (_materials != null) return _materials;

    var graphicsDevice = Require<IGraphicsDeviceService>().GraphicsDevice
      ?? throw new InvalidOperationException("LevelReal: the graphics device does not exist yet.");
    _materials = new LevelMaterials(graphicsDevice, Require<ContentManager>());
    return _materials;
  }

  /// <summary>
  /// Resolves a required engine service.
  /// </summary>
  /// <typeparam name="T">Service type.</typeparam>
  /// <returns>The service.</returns>
  /// <exception cref="InvalidOperationException">The service is not registered.</exception>
  private T Require<T>() where T : class
  {
    return _services.GetService<T>()
      ?? throw new InvalidOperationException($"LevelReal: {typeof(T).Name} is not registered.");
  }

  #endregion
}
