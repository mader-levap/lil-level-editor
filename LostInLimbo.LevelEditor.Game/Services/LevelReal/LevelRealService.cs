using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using NumVector3 = System.Numerics.Vector3;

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
  /// TEMPORARY (phase E1 only): clears, then spawns a cube at library cell (1, 2, 3), library axis
  /// markers at the origin (X red, Y green, Z blue) and 5 × 5 reference grids on the library planes
  /// XY, XZ and YZ, to check the coordinate conversion visually.
  /// </summary>
  void SpawnCoordinateTest();
}

/// <summary>
/// Level realization service. Owns the <c>Level</c> root entity in the scene, the shared meshes and
/// the material cache; everything it spawns is a child of <c>Level</c>, so clearing leaks nothing.
/// </summary>
/// <remarks>
/// Registered in <c>LostInLimboEditor.PrepareContext</c>, before the scene system, the graphics device
/// and the content manager exist; they are resolved on first use. Driven by <see cref="LevelRealScript"/>.
/// </remarks>
public sealed class LevelRealService : GameServiceBase, ILevelRealService, IDisposable
{
  /// <summary>Name of the root entity.</summary>
  private const string RootEntityName = "Level";

  /// <summary>Library cell of the E1 test cube.</summary>
  private static readonly LilPoint TestCubeCell = new(1, 2, 3);

  /// <summary>Colour of the E1 test cube.</summary>
  private static readonly Color TestCubeColor = new(230, 140, 50);

  /// <summary>Length of each E1 axis marker bar, in metres.</summary>
  private const float AxisBarLength = 2.0f;

  /// <summary>Thickness of each E1 axis marker bar, in metres.</summary>
  private const float AxisBarThickness = 0.05f;

  /// <summary>Cells per side of each E1 reference grid (one grid per library plane, from the origin).</summary>
  private const int GridCells = 5;

  /// <summary>Line colour of the E1 reference grids.</summary>
  private static readonly Color GridColor = new(170, 170, 170);

  /// <summary>Line model of the E1 reference grids; built once, owned by the mesh set.</summary>
  private Model? _testGridModel;

  /// <summary>Game services; the engine systems are resolved from them on first use.</summary>
  private readonly IServiceRegistry _services;

  /// <summary>Root entity of everything spawned; null until first needed.</summary>
  private Entity? _root;

  /// <summary>Shared meshes; null until first needed.</summary>
  private LevelMeshes? _meshes;

  /// <summary>Material cache; null until first needed.</summary>
  private LevelMaterials? _materials;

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
  public void SpawnCoordinateTest()
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    Clear();

    LevelMaterials materials = Materials();

    // Unit cube filling the test cell.
    SpawnBox("Test cube", LevelCoordinates.CellCenter(TestCubeCell), Vector3.One, materials.Get(EnMaterialKind.Standard, TestCubeColor));

    // Axis bars from the origin along library +X, +Y and +Z, converted like any library data.
    SpawnAxisBar("Axis X", NumVector3.UnitX, materials.Get(EnMaterialKind.Unlit, Color.Red));
    SpawnAxisBar("Axis Y", NumVector3.UnitY, materials.Get(EnMaterialKind.Unlit, Color.Lime));
    SpawnAxisBar("Axis Z", NumVector3.UnitZ, materials.Get(EnMaterialKind.Unlit, Color.Blue));

    // Reference grids on the library planes XY (floor), XZ and YZ, to read the cube's cell off by counting lines.
    _testGridModel ??= Meshes().CreateLines(BuildTestGridLines());
    var grid = new ModelComponent(_testGridModel) { IsShadowCaster = false };
    grid.Materials[0] = materials.Get(EnMaterialKind.Unlit, GridColor);
    Root().AddChild(new Entity("Reference grids") { grid });
  }

  /// <summary>
  /// Builds the E1 reference grid lines: on each library coordinate plane through the origin, a
  /// <see cref="GridCells"/> × <see cref="GridCells"/> grid of 1-cell squares in the positive quadrant.
  /// </summary>
  /// <returns>Segment end points in Stride coordinates, two per line.</returns>
  private static List<Vector3> BuildTestGridLines()
  {
    float length = GridCells * LevelCoordinates.CellSize;
    var ends = new List<Vector3>();

    // Adds one library-frame segment, converted to Stride.
    void Line(NumVector3 from, NumVector3 to)
    {
      ends.Add(LevelCoordinates.ToStridePosition(from));
      ends.Add(LevelCoordinates.ToStridePosition(to));
    }

    for (int index = 0; index <= GridCells; index++)
    {
      float offset = index * LevelCoordinates.CellSize;

      // Floor (library XY, z = 0): lines along X and along Y.
      Line(new NumVector3(0, offset, 0), new NumVector3(length, offset, 0));
      Line(new NumVector3(offset, 0, 0), new NumVector3(offset, length, 0));

      // Wall library XZ (y = 0): lines along X and along Z.
      Line(new NumVector3(0, 0, offset), new NumVector3(length, 0, offset));
      Line(new NumVector3(offset, 0, 0), new NumVector3(offset, 0, length));

      // Wall library YZ (x = 0): lines along Y and along Z.
      Line(new NumVector3(0, 0, offset), new NumVector3(0, length, offset));
      Line(new NumVector3(0, offset, 0), new NumVector3(0, offset, length));
    }
    return ends;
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
    _testGridModel = null;
    _materials = null;
  }

  #endregion

  #region Spawning

  /// <summary>
  /// Spawns an axis marker bar from the origin along a library axis.
  /// </summary>
  /// <param name="name">Entity name.</param>
  /// <param name="libraryAxis">Library unit axis.</param>
  /// <param name="material">Bar material.</param>
  private void SpawnAxisBar(string name, NumVector3 libraryAxis, Material material)
  {
    // Library-frame box: long along the axis, thin across it; centred halfway along the axis.
    NumVector3 libraryScale = libraryAxis * AxisBarLength + (NumVector3.One - libraryAxis) * AxisBarThickness;
    Vector3 center = LevelCoordinates.ToStridePosition(libraryAxis * (AxisBarLength / 2.0f));
    SpawnBox(name, center, LevelCoordinates.ToStrideScale(libraryScale), material);
  }

  /// <summary>
  /// Spawns a box from the shared unit cube under the root entity.
  /// </summary>
  /// <param name="name">Entity name.</param>
  /// <param name="position">Centre of the box, Stride coordinates.</param>
  /// <param name="scale">Size of the box, Stride axes.</param>
  /// <param name="material">Material of this entity.</param>
  /// <returns>The spawned entity.</returns>
  private Entity SpawnBox(string name, Vector3 position, Vector3 scale, Material material)
  {
    var model = new ModelComponent(Meshes().UnitCube);
    // Material slot 0 overridden for this component only; the shared model stays untouched.
    model.Materials[0] = material;

    var entity = new Entity(name) { model };
    entity.Transform.Position = position;
    entity.Transform.Scale = scale;
    Root().AddChild(entity);
    return entity;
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
