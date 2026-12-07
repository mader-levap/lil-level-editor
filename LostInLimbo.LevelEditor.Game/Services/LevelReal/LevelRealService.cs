using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Colors;
using Stride.Rendering.Lights;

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
  /// Clears, then builds the whole level from a world's pieces (a full redraw, whatever was drawn before).
  /// </summary>
  /// <param name="world">World to show.</param>
  /// <remarks>
  /// Faces (E2), openings (E3), entities with lamps and the spawn marker (E4); an unknown key is a magenta
  /// box. A dark ambient light is added whenever anything is drawn. The debug overlay (E5: chunk boundaries,
  /// reserved cells, area bounds with labels) is built every time and shown while <see cref="DebugOverlayVisible"/> is true.
  /// </remarks>
  void Rebuild(LilWorld world);

  /// <summary>
  /// Updates the level when the generation state changed since the last call; otherwise does nothing. Cheap when
  /// nothing changed (no world copy). Called every frame by <see cref="LevelRealScript"/>.
  /// </summary>
  /// <remarks>
  /// A published world (a Start finished, a Step ended) is drawn by <see cref="RedrawPlanner"/>: fully for a new run,
  /// otherwise only the chunks changed since the drawn world; the debug overlay is always rebuilt. Without a world the
  /// level is kept, except after a generation Clear or when a new run has no world yet: then it is cleared.
  /// </remarks>
  /// <exception cref="InvalidOperationException">The level generation service is not registered.</exception>
  void Sync();

  /// <summary>
  /// Whether <see cref="Sync"/> has handled the current generation state, so the level shows the
  /// latest published world (or kept the old one when there is none). Cheap (no world copy).
  /// </summary>
  /// <remarks>
  /// Loop generation waits for this before starting the next run. Stays false while nothing calls
  /// <see cref="Sync"/> (no <see cref="LevelRealScript"/> in the scene).
  /// </remarks>
  bool IsInSync { get; }

  /// <summary>
  /// Whether the debug overlay (reserved cells, chunk boundaries, area bounds and labels) is shown. False at start.
  /// </summary>
  /// <remarks>
  /// Set by the view toolbar's debug overlay toggle. Takes effect at once: the overlay of the last build is
  /// attached to or detached from the level, without a rebuild.
  /// </remarks>
  bool DebugOverlayVisible { get; set; }

  /// <summary>
  /// Labels of the debug overlay from the last build (area tags, one block per area box, one row per area); empty
  /// after <see cref="Clear"/>. The UI shows them while <see cref="DebugOverlayVisible"/> is true.
  /// </summary>
  IReadOnlyList<OverlayLabel> OverlayLabels { get; }

  /// <summary>
  /// Incremented whenever <see cref="OverlayLabels"/> changes, so the UI rebuilds its labels only then.
  /// </summary>
  int OverlayLabelsVersion { get; }

  /// <summary>
  /// Asks to frame the camera on the level when the world of the run just started is drawn. Call right after a
  /// successful generation Start (button, F5, loop iteration); Steps never ask.
  /// </summary>
  /// <param name="mode">
  /// <see cref="EnCameraFraming.Always"/> moves the camera to the framed view; <see cref="EnCameraFraming.ZoomOutOnly"/>
  /// only when that view is farther from the level than the camera is.
  /// </param>
  /// <remarks>
  /// Framed on the first draw of that run, whatever its result (Finished, Paused, ValidationError), when anything is
  /// drawn: the whole level's pieces, or the live areas while there are no pieces yet. Dropped when a newer command
  /// (a Step, a Clear, another Start) comes first, for example after a run that ended without a world.
  /// </remarks>
  /// <exception cref="InvalidOperationException">The level generation service is not registered.</exception>
  void RequestFraming(EnCameraFraming mode);
}

/// <summary>
/// Level realization service. Owns the <c>Level</c> root entity in the scene, the shared meshes and
/// the material cache; everything it spawns is a child of <c>Level</c>, so clearing leaks nothing.
/// </summary>
/// <remarks>
/// Registered in <c>LostInLimboEditor.PrepareContext</c>, before the scene system, the graphics device
/// and the content manager exist; they are resolved on first use. Driven by <see cref="LevelRealScript"/>.
/// Hierarchy: <c>Level</c> → <c>Space {id}</c> → <c>Chunk (x, y, z)</c> → piece entities (a chunk entity is the unit
/// of redrawing, see <see cref="ILevelRealService.Sync"/>); the debug overlay
/// mirrors it under <c>Level</c> → <c>Debug overlay</c> → <c>Space {id}</c> → <c>Chunk (x, y, z)</c>, attached
/// only while it is visible.
/// </remarks>
public sealed class LevelRealService : GameServiceBase, ILevelRealService, IDisposable
{
  /// <summary>Name of the root entity.</summary>
  private const string RootEntityName = "Level";

  /// <summary>Name of the debug overlay's root entity.</summary>
  private const string OverlayEntityName = "Debug overlay";

  /// <summary>Revision passed to <see cref="LilSpace.ChunksChangedSince"/> to get every chunk ever changed.</summary>
  private const long AllChunksRevision = -1;

  /// <summary>Most broken pieces described one by one in the log per build; the rest are only counted.</summary>
  private const int MaxReportedProblems = 5;

  /// <summary>Half size of the unit cube, cylinder and cone.</summary>
  private static readonly Vector3 UnitHalfExtent = new(0.5f);

  /// <summary>Half size of the unit capsule (1 × 2 × 1 m).</summary>
  private static readonly Vector3 UnitCapsuleHalfExtent = new(0.5f, 1.0f, 0.5f);

  /// <summary>
  /// Pieces drawn in one build, by kind.
  /// </summary>
  private sealed class BuildCounts
  {
    /// <summary>Face pieces drawn.</summary>
    public int Faces { get; set; }

    /// <summary>Opening pieces drawn.</summary>
    public int Openings { get; set; }

    /// <summary>Entity pieces drawn.</summary>
    public int Entities { get; set; }

    /// <summary>Notch filler pieces drawn.</summary>
    public int Fillers { get; set; }

    /// <summary>Pieces with an unknown key, drawn as magenta boxes.</summary>
    public int Unknown { get; set; }

    /// <summary>Everything drawn.</summary>
    public int Total => Faces + Openings + Entities + Fillers + Unknown;

    /// <summary>Pieces with an unknown key (drawn magenta), by key.</summary>
    public SortedDictionary<string, int> UnknownByKey { get; } = new(StringComparer.Ordinal);

    /// <summary>Broken pieces (not drawn).</summary>
    public List<string> Problems { get; } = [];
  }

  /// <summary>
  /// What one build put into the debug overlay.
  /// </summary>
  /// <param name="Chunks">Chunks drawn (boundary wires).</param>
  /// <param name="ReservedCells">Reserved cells drawn.</param>
  /// <param name="Areas">Area wireframes drawn.</param>
  /// <param name="Problems">Reservations that could not be read (not drawn).</param>
  private sealed record OverlayCounts(int Chunks, int ReservedCells, int Areas, IReadOnlyList<string> Problems);

  /// <summary>Game services; the engine systems are resolved from them on first use.</summary>
  private readonly IServiceRegistry _services;

  /// <summary>Root entity of everything spawned; null until first needed.</summary>
  private Entity? _root;

  /// <summary>Shared meshes; null until first needed.</summary>
  private LevelMeshes? _meshes;

  /// <summary>Material cache; null until first needed.</summary>
  private LevelMaterials? _materials;

  /// <summary>Pending camera framing (see <see cref="RequestFraming"/>); null when none.</summary>
  private FramingRequest? _framingRequest;

  /// <summary>Bounds of every chunk entity's pieces, Stride coordinates: the level's extent for framing.</summary>
  private readonly Dictionary<SpaceChunk, BoundingBox> _chunkBounds = new();

  /// <summary>Backing field of <see cref="DebugOverlayVisible"/>.</summary>
  private bool _debugOverlayVisible;

  /// <summary>
  /// Debug overlay of the last build; attached to the root only while visible. Null before the first build that
  /// draws an overlay, and after <see cref="Clear"/>.
  /// </summary>
  private Entity? _overlayRoot;

  /// <summary>Backing field of <see cref="OverlayLabels"/>.</summary>
  private IReadOnlyList<OverlayLabel> _overlayLabels = [];

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <summary>Generation result handled by the last <see cref="Sync"/>; null before the first.</summary>
  private EnGenResult? _syncedResult;

  /// <summary>Run inputs handled by the last <see cref="Sync"/> (compared by reference).</summary>
  private LevelGenRunInputs? _syncedRunInputs;

  /// <summary>Command version handled by the last <see cref="Sync"/> (see <see cref="ILevelGenService.CommandVersion"/>).</summary>
  private long _syncedVersion;

  /// <summary>What the level shows; null when nothing is drawn (start, after <see cref="Clear"/>).</summary>
  private DrawnLevel? _drawn;

  /// <summary>Space entities under the root, by space id.</summary>
  private readonly Dictionary<int, Entity> _spaceEntities = new();

  /// <summary>Chunk entities under their space entities: the units of redrawing.</summary>
  private readonly Dictionary<SpaceChunk, Entity> _chunkEntities = new();

  /// <summary>The level's ambient light under the root; null while nothing is drawn.</summary>
  private Entity? _ambientLight;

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
  public bool IsInSync
  {
    get
    {
      if (_syncedResult == null) return false;
      ILevelGenService levelGen = Require<ILevelGenService>();
      return !PublishedWorldCheck.HasChanged(_syncedResult, _syncedRunInputs, _syncedVersion,
                                             levelGen.Status().Result, levelGen.RunInputs(), levelGen.CommandVersion);
    }
  }

  /// <inheritdoc />
  public bool DebugOverlayVisible
  {
    get => _debugOverlayVisible;
    set
    {
      if (_debugOverlayVisible == value) return;
      _debugOverlayVisible = value;

      // An overlay exists only after a build, and then the root exists too.
      if (_overlayRoot != null && _root != null)
      {
        if (value) _root.AddChild(_overlayRoot);
        else _root.RemoveChild(_overlayRoot);
      }
      Log.Info($"Debug overlay {(value ? "shown" : "hidden")}.");
    }
  }

  /// <inheritdoc />
  public IReadOnlyList<OverlayLabel> OverlayLabels
  {
    get => _overlayLabels;
    private set
    {
      _overlayLabels = value;
      OverlayLabelsVersion++;
    }
  }

  /// <inheritdoc />
  public int OverlayLabelsVersion { get; private set; }

  /// <inheritdoc />
  public void RequestFraming(EnCameraFraming mode)
  {
    _framingRequest = new FramingRequest(mode, Require<ILevelGenService>().CommandVersion);
  }

  /// <inheritdoc />
  public void Sync()
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    ILevelGenService levelGen = Require<ILevelGenService>();

    // Cheap check first: fetching the world deep-copies it.
    long version = levelGen.CommandVersion;
    EnGenResult result = levelGen.Status().Result;
    LevelGenRunInputs? runInputs = levelGen.RunInputs();
    if (!PublishedWorldCheck.HasChanged(_syncedResult, _syncedRunInputs, _syncedVersion, result, runInputs, version)) return;

    bool runInputsChanged = !ReferenceEquals(runInputs, _syncedRunInputs);
    _syncedResult = result;
    _syncedRunInputs = runInputs;
    _syncedVersion = version;

    LilWorld? world = levelGen.World();
    EnSyncAction action = PublishedWorldCheck.Decide(world != null, result, runInputsChanged);
    if (action == EnSyncAction.Draw && world != null) Show(world);
    else if (action == EnSyncAction.Clear) Clear();
  }

  /// <inheritdoc />
  public void Clear()
  {
    // Detaching the children from the root removes them (and their subtrees) from the scene. A hidden overlay
    // is not a child; dropping the reference is enough.
    _root?.Transform.Children.Clear();
    _overlayRoot = null;
    _spaceEntities.Clear();
    _chunkEntities.Clear();
    _chunkBounds.Clear();
    _ambientLight = null;
    _drawn = null;
    if (_overlayLabels.Count > 0) OverlayLabels = [];
  }

  /// <inheritdoc />
  public void Rebuild(LilWorld world)
  {
    ArgumentNullException.ThrowIfNull(world);
    ObjectDisposedException.ThrowIf(_disposed, this);
    Clear();

    LilMap? map = world.Map;
    if (map == null) return;

    var counts = new BuildCounts();
    foreach (PieceGroup group in PieceGrouping.Group(map.Pieces))
    {
      SpawnGroup(map, group, counts);
    }

    FinishDraw(world, map, counts, "full rebuild");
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
  /// Draws a published world: fully, only its changed chunks, or no pieces at all, as <see cref="RedrawPlanner"/>
  /// decides from the drawn world; the debug overlay is rebuilt in every case.
  /// </summary>
  /// <param name="world">Published world.</param>
  private void Show(LilWorld world)
  {
    LilMap? map = world.Map;
    if (map == null)
    {
      Clear();
      return;
    }

    RedrawPlan plan = RedrawPlanner.Plan(_drawn, world.RunId, map);
    switch (plan.Kind)
    {
      case EnRedrawKind.Full:
        Rebuild(world);
        break;
      case EnRedrawKind.Partial:
        RedrawChunks(world, map, plan);
        break;
      case EnRedrawKind.Nothing:
        FinishDraw(world, map, new BuildCounts(), "pieces unchanged");
        break;
      default:
        throw new InvalidOperationException($"Unknown redraw kind {plan.Kind}.");
    }
  }

  /// <summary>
  /// Redraws the planned chunks (old entity out, current pieces in; a chunk without pieces left loses its entity) and
  /// drops the entities of removed spaces.
  /// </summary>
  /// <param name="world">Published world.</param>
  /// <param name="map">Its map.</param>
  /// <param name="plan">A partial plan.</param>
  private void RedrawChunks(LilWorld world, LilMap map, RedrawPlan plan)
  {
    foreach (int spaceId in plan.RemovedSpaces)
    {
      RemoveSpaceEntity(spaceId);
    }

    var counts = new BuildCounts();
    if (plan.Chunks.Count > 0)
    {
      Dictionary<SpaceChunk, PieceGroup> groups = PieceGrouping.Group(map.Pieces)
        .ToDictionary(group => new SpaceChunk(group.SpaceId, group.ChunkKey));
      foreach (SpaceChunk chunk in plan.Chunks)
      {
        RemoveChunkEntity(chunk);
        if (groups.TryGetValue(chunk, out PieceGroup? group)) SpawnGroup(map, group, counts);
      }
    }

    // Spaces whose last chunk went away.
    foreach (int spaceId in _spaceEntities.Where(entry => entry.Value.Transform.Children.Count == 0).Select(entry => entry.Key).ToArray())
    {
      RemoveSpaceEntity(spaceId);
    }

    FinishDraw(world, map, counts,
               $"redrew {plan.Chunks.Count} changed chunks, dropped {plan.RemovedSpaces.Count} removed spaces");
  }

  /// <summary>
  /// Ends every draw: rebuilds the debug overlay, records what is drawn, logs, keeps the ambient light while anything
  /// is drawn and frames the camera when a Start asked for it (see <see cref="RequestFraming"/>).
  /// </summary>
  /// <param name="world">Drawn world.</param>
  /// <param name="map">Its map.</param>
  /// <param name="counts">Pieces drawn now.</param>
  /// <param name="kind">What kind of draw it was, for the log.</param>
  private void FinishDraw(LilWorld world, LilMap map, BuildCounts counts, string kind)
  {
    OverlayCounts overlay = BuildOverlay(map);
    _drawn = new DrawnLevel(world.RunId, map.RealizedRevision, _spaceEntities.Keys.ToArray());
    LogBuild(kind, counts, overlay);
    ApplyFramingRequest(map);

    if (_chunkEntities.Count == 0)
    {
      if (_ambientLight != null)
      {
        _ambientLight.Transform.Parent = null;
        _ambientLight = null;
      }
      return;
    }

    _ambientLight ??= SpawnAmbientLight();
  }

  /// <summary>
  /// Frames the camera when this draw shows the world of the run that requested it (see <see cref="RequestFraming"/>).
  /// </summary>
  /// <param name="map">Drawn map (its areas are framed while no pieces are drawn).</param>
  private void ApplyFramingRequest(LilMap map)
  {
    switch (FramingRequestCheck.Decide(_framingRequest, _syncedVersion))
    {
      case EnFramingDecision.Wait:
        return;
      case EnFramingDecision.Discard:
        _framingRequest = null;
        return;
    }

    EnCameraFraming mode = _framingRequest?.Mode ?? EnCameraFraming.Always;
    _framingRequest = null;
    BoundingBox bounds = LevelBounds(map);
    if (bounds == BoundingBox.Empty) return; // nothing to frame
    FrameCamera(bounds, mode);
  }

  /// <summary>
  /// Extent of what is drawn: all piece chunks, or the live areas while there are no pieces.
  /// </summary>
  /// <param name="map">Drawn map.</param>
  /// <returns>Bounds, Stride coordinates; <see cref="BoundingBox.Empty"/> when nothing can be framed.</returns>
  private BoundingBox LevelBounds(LilMap map)
  {
    BoundingBox bounds = BoundingBox.Empty;
    foreach (BoundingBox chunkBounds in _chunkBounds.Values)
    {
      bounds = BoundingBox.Merge(bounds, chunkBounds);
    }
    if (_chunkBounds.Count > 0) return bounds;

    foreach (AreaOverlayItem area in AreaOverlay.Collect(map))
    {
      bounds = BoundingBox.Merge(bounds, OverlayLayout.CellBounds(area.Bounds));
    }
    return bounds;
  }

  /// <summary>
  /// Spawns the pieces of one chunk group under a new chunk entity (registered for redrawing); broken pieces are
  /// reported and skipped, and no entity is made when nothing in the group can be drawn. The chunk's bounds are kept
  /// for framing.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="group">The chunk's pieces.</param>
  /// <param name="counts">Counts; grown by what is drawn.</param>
  private void SpawnGroup(LilMap map, PieceGroup group, BuildCounts counts)
  {
    BoundingBox groupBounds = BoundingBox.Empty;
    SpawnGroupPieces(map, group, counts, ref groupBounds);
    var key = new SpaceChunk(group.SpaceId, group.ChunkKey);
    if (_chunkEntities.ContainsKey(key)) _chunkBounds[key] = groupBounds;
  }

  /// <summary>
  /// Spawns the pieces of one chunk group (see <see cref="SpawnGroup"/>).
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="group">The chunk's pieces.</param>
  /// <param name="counts">Counts; grown by what is drawn.</param>
  /// <param name="bounds">Bounds of the group's pieces; grown by them.</param>
  private void SpawnGroupPieces(LilMap map, PieceGroup group, BuildCounts counts, ref BoundingBox bounds)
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
          counts.Problems.Add($"piece {pieceIndex} ({key}): {problem}");
          continue;
        }

        chunkEntity ??= LevelChunkEntity(group);
        SpawnFacePiece(chunkEntity, key, piece, face, ref bounds);
        counts.Faces++;
      }
      else if (DebugAssetCatalog.IsOpeningPiece(key))
      {
        if (!OpeningPieceReader.TryRead(map, piece, out OpeningPieceData? opening, out string? problem))
        {
          counts.Problems.Add($"piece {pieceIndex} ({key}): {problem}");
          continue;
        }

        chunkEntity ??= LevelChunkEntity(group);
        SpawnOpeningPiece(chunkEntity, key, piece, opening, ref bounds);
        counts.Openings++;
      }
      else if (DebugAssetCatalog.IsFillerPiece(key))
      {
        if (!FillerPieceReader.TryRead(map, piece, out FillerPieceData? filler, out string? problem))
        {
          counts.Problems.Add($"piece {pieceIndex} ({key}): {problem}");
          continue;
        }

        chunkEntity ??= LevelChunkEntity(group);
        SpawnFillerPiece(chunkEntity, key, piece, filler, ref bounds);
        counts.Fillers++;
      }
      else if (DebugAssetCatalog.IsKnownEntity(key))
      {
        if (!EntityPieceReader.TryRead(map, piece, out EntityPieceData? entityData, out string? problem))
        {
          counts.Problems.Add($"piece {pieceIndex} ({key}): {problem}");
          continue;
        }

        chunkEntity ??= LevelChunkEntity(group);
        SpawnEntityPiece(chunkEntity, key, piece, entityData, ref bounds);
        counts.Entities++;
      }
      else
      {
        // Unknown key: a magenta box, so it cannot go unnoticed.
        chunkEntity ??= LevelChunkEntity(group);
        SpawnBox(chunkEntity, $"{key} (unknown)", UnknownPieceLayout.Layout(piece.Position, piece.Rotation, piece.Scale, piece.Source.Kind),
                 Materials().Get(EnMaterialKind.Standard, DebugAssetCatalog.ErrorColor), ref bounds);
        counts.UnknownByKey[key] = counts.UnknownByKey.GetValueOrDefault(key) + 1;
        counts.Unknown++;
      }
    }
  }

  /// <summary>
  /// Creates the level entity of one chunk under its space entity (created when missing) and registers it.
  /// </summary>
  /// <param name="group">The chunk's pieces.</param>
  /// <returns>Chunk entity.</returns>
  private Entity LevelChunkEntity(PieceGroup group)
  {
    if (!_spaceEntities.TryGetValue(group.SpaceId, out Entity? space))
    {
      space = new Entity($"Space {group.SpaceId}");
      Root().AddChild(space);
      _spaceEntities[group.SpaceId] = space;
    }

    var chunk = new Entity($"Chunk ({group.ChunkKey.X}, {group.ChunkKey.Y}, {group.ChunkKey.Z})");
    space.AddChild(chunk);
    _chunkEntities[new SpaceChunk(group.SpaceId, group.ChunkKey)] = chunk;
    return chunk;
  }

  /// <summary>
  /// Takes one chunk's entity (and its pieces) out of the scene, when it has one.
  /// </summary>
  /// <param name="chunk">The chunk.</param>
  private void RemoveChunkEntity(SpaceChunk chunk)
  {
    _chunkBounds.Remove(chunk);
    if (!_chunkEntities.Remove(chunk, out Entity? entity)) return;
    entity.Transform.Parent = null;
  }

  /// <summary>
  /// Takes one space's entity (with all its chunks) out of the scene, when it has one.
  /// </summary>
  /// <param name="spaceId">Id of the space.</param>
  private void RemoveSpaceEntity(int spaceId)
  {
    if (!_spaceEntities.Remove(spaceId, out Entity? space)) return;
    space.Transform.Parent = null;
    foreach (SpaceChunk chunk in _chunkEntities.Keys.Where(chunk => chunk.SpaceId == spaceId).ToArray())
    {
      _chunkEntities.Remove(chunk);
      _chunkBounds.Remove(chunk);
    }
  }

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
  /// Creates the entity of one chunk under its space's entity, which is created under the parent when missing.
  /// </summary>
  /// <param name="parent">Parent of the space entities (the overlay root).</param>
  /// <param name="spaceId">Id of the space.</param>
  /// <param name="chunkKey">Chunk key.</param>
  /// <returns>Chunk entity.</returns>
  private static Entity ChunkEntity(Entity parent, int spaceId, LilPoint chunkKey)
  {
    Entity space = SpaceEntity(parent, spaceId);
    var chunk = new Entity($"Chunk ({chunkKey.X}, {chunkKey.Y}, {chunkKey.Z})");
    space.AddChild(chunk);
    return chunk;
  }

  /// <summary>
  /// Gets a space's entity under a parent, creating it when missing.
  /// </summary>
  /// <param name="parent">Parent of the space entities (the overlay root).</param>
  /// <param name="spaceId">Id of the space.</param>
  /// <returns>Space entity.</returns>
  private static Entity SpaceEntity(Entity parent, int spaceId)
  {
    string spaceName = $"Space {spaceId}";
    Entity? space = parent.Transform.Children.Select(child => child.Entity).FirstOrDefault(entity => entity.Name == spaceName);
    if (space != null) return space;

    space = new Entity(spaceName);
    parent.AddChild(space);
    return space;
  }

  /// <summary>
  /// Builds the debug overlay of a map: the boundary wires of every chunk a live space has touched, the
  /// reserved cells (one translucent self-lit box with edge lines per cell), grouped like the pieces, and the area
  /// wireframes; sets <see cref="OverlayLabels"/> to the area labels. Attaches it
  /// to the root only while <see cref="DebugOverlayVisible"/> is true. Does not grow the camera bounds.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>What was drawn.</returns>
  private OverlayCounts BuildOverlay(LilMap map)
  {
    // The overlay of the previous draw goes as a whole (it is attached only while visible).
    if (_overlayRoot != null)
    {
      _overlayRoot.Transform.Parent = null;
      _overlayRoot = null;
    }

    ReservedCellsResult reserved = ReservedCells.Collect(map);

    // Chunks by space id, then key (X, Y, Z): deterministic order, as in PieceGrouping.
    var chunks = new SortedDictionary<(int SpaceId, int X, int Y, int Z), List<ReservedCell>>();
    foreach (LilSpace space in map.Spaces)
    {
      if (space.Removed) continue;
      foreach (LilPoint key in space.ChunksChangedSince(AllChunksRevision))
      {
        chunks.TryAdd((space.Id, key.X, key.Y, key.Z), []);
      }
    }
    foreach (ReservedCell cell in reserved.Cells)
    {
      LilPoint key = LilSpace.ChunkKeyOf(cell.Cell);
      var chunkId = (cell.SpaceId, key.X, key.Y, key.Z);
      if (!chunks.TryGetValue(chunkId, out List<ReservedCell>? cells))
      {
        cells = [];
        chunks[chunkId] = cells;
      }
      cells.Add(cell);
    }

    IReadOnlyList<AreaOverlayItem> areas = AreaOverlay.Collect(map);
    OverlayLabels = BuildAreaLabels(areas);

    // The early, areas-only steps have areas but no chunks yet.
    if (chunks.Count == 0 && areas.Count == 0) return new OverlayCounts(0, 0, 0, reserved.Problems);

    LevelMeshes meshes = Meshes();
    LevelMaterials materials = Materials();
    Material wireMaterial = materials.Get(EnMaterialKind.Unlit, DebugAssetCatalog.ChunkWireColor);
    Material fillMaterial = materials.Get(EnMaterialKind.OverlayTranslucent, DebugAssetCatalog.ReservationColor);
    Material edgeMaterial = materials.Get(EnMaterialKind.Unlit, DebugAssetCatalog.ReservationColor);
    BoundingBox ignoredBounds = BoundingBox.Empty; // the overlay does not take part in camera framing

    var overlay = new Entity(OverlayEntityName);
    foreach (KeyValuePair<(int SpaceId, int X, int Y, int Z), List<ReservedCell>> entry in chunks)
    {
      var key = new LilPoint(entry.Key.X, entry.Key.Y, entry.Key.Z);
      Entity chunk = ChunkEntity(overlay, entry.Key.SpaceId, key);
      SpawnOverlayMesh(chunk, "Bounds", meshes.UnitWireCube, OverlayLayout.ChunkBounds(key), wireMaterial, ref ignoredBounds);

      foreach (ReservedCell cell in entry.Value)
      {
        var cellEntity = new Entity($"Reserved ({cell.Cell.X}, {cell.Cell.Y}, {cell.Cell.Z}): {string.Join(", ", cell.Keys)}");
        LevelBox box = OverlayLayout.ReservedCell(cell.Cell);
        SpawnOverlayMesh(cellEntity, "Fill", meshes.UnitCube, box, fillMaterial, ref ignoredBounds);
        SpawnOverlayMesh(cellEntity, "Edges", meshes.UnitWireCube, box, edgeMaterial, ref ignoredBounds);
        chunk.AddChild(cellEntity);
      }
    }

    SpawnAreaWireframes(overlay, areas, meshes, materials);

    _overlayRoot = overlay;
    if (_debugOverlayVisible) Root().AddChild(overlay);
    return new OverlayCounts(chunks.Count, reserved.Cells.Count, areas.Count, reserved.Problems);
  }

  /// <summary>
  /// Spawns the wireframe of every live area under <c>Space {id}</c> → <c>Areas</c> of the overlay: 12 thick unlit bars
  /// around the area box, grown by its rank, coloured by depth.
  /// </summary>
  /// <param name="overlay">Overlay root.</param>
  /// <param name="areas">Live areas from <see cref="AreaOverlay.Collect"/>.</param>
  /// <param name="meshes">Shared meshes.</param>
  /// <param name="materials">Material cache.</param>
  private static void SpawnAreaWireframes(Entity overlay, IReadOnlyList<AreaOverlayItem> areas, LevelMeshes meshes, LevelMaterials materials)
  {
    BoundingBox ignoredBounds = BoundingBox.Empty; // the overlay does not take part in camera framing
    var areasBySpace = new Dictionary<int, Entity>();
    foreach (AreaOverlayItem area in areas)
    {
      if (!areasBySpace.TryGetValue(area.SpaceId, out Entity? spaceAreas))
      {
        spaceAreas = new Entity("Areas");
        SpaceEntity(overlay, area.SpaceId).AddChild(spaceAreas);
        areasBySpace[area.SpaceId] = spaceAreas;
      }

      Material material = materials.Get(EnMaterialKind.Unlit, DebugAssetCatalog.AreaColor(area.Depth));
      var areaEntity = new Entity($"Area {area.AreaId} ({area.LabelText})");
      IReadOnlyList<LevelBox> bars = AreaOverlayLayout.Bars(area.Bounds, AreaOverlayLayout.Grow(area.Rank));
      for (int index = 0; index < bars.Count; index++)
      {
        SpawnOverlayMesh(areaEntity, $"Bar {index}", meshes.UnitCube, bars[index], material, ref ignoredBounds);
      }
      spaceAreas.AddChild(areaEntity);
    }
  }

  /// <summary>
  /// Builds the area labels: one per box shared by areas, one row per area in rank order, anchored at the top
  /// corner of the outermost grown box, rows tinted with their area's colour.
  /// </summary>
  /// <param name="areas">Live areas from <see cref="AreaOverlay.Collect"/>.</param>
  /// <returns>Labels.</returns>
  private static IReadOnlyList<OverlayLabel> BuildAreaLabels(IReadOnlyList<AreaOverlayItem> areas)
  {
    var labels = new List<OverlayLabel>();
    foreach (AreaLabelGroup group in AreaOverlay.GroupLabels(areas))
    {
      int outermostRank = group.Rows[^1].Rank;
      Vector3 anchor = AreaOverlayLayout.LabelAnchor(group.Bounds, AreaOverlayLayout.Grow(outermostRank));
      OverlayLabelRow[] rows = group.Rows
        .Select(area => new OverlayLabelRow(area.LabelText, DebugAssetCatalog.AreaColor(area.Depth)))
        .ToArray();
      labels.Add(new OverlayLabel(anchor, rows));
    }
    return labels;
  }

  /// <summary>
  /// Spawns one overlay mesh (a shared unit model, centred on its origin): no shadows.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared unit model.</param>
  /// <param name="box">Placement, Stride coordinates.</param>
  /// <param name="material">Material of this entity.</param>
  /// <param name="bounds">Throw-away bounds (the overlay is not framed).</param>
  private static void SpawnOverlayMesh(Entity parent, string name, Model mesh, LevelBox box, Material material, ref BoundingBox bounds)
  {
    Entity entity = SpawnMesh(parent, name, mesh, UnitHalfExtent, box, material, ref bounds);
    entity.Get<ModelComponent>().IsShadowCaster = false;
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
    FaceBoxes boxes = FaceBoxLayout.Layout(piece.Position, piece.Rotation, face.Face.Axis, face.Thickness);
    LevelMaterials materials = Materials();

    var entity = new Entity($"{key} {face.Face.Cell}/{face.Face.Axis}");
    SpawnBox(entity, "A", boxes.SideA, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FinishColor(face.FinishKeyA)), ref bounds);
    SpawnBox(entity, "B", boxes.SideB, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FinishColor(face.FinishKeyB)), ref bounds);
    parent.AddChild(entity);
  }

  /// <summary>
  /// Spawns a notch filler: a plain box in its X finish colour when all finishes are equal, otherwise the
  /// per-axis cube with one finish colour per pair of opposite sides.
  /// </summary>
  /// <param name="parent">Chunk entity.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="filler">Filler data read from the map.</param>
  /// <param name="bounds">Bounds of everything drawn; grown by this piece.</param>
  private void SpawnFillerPiece(Entity parent, string key, LilPiece piece, FillerPieceData filler, ref BoundingBox bounds)
  {
    LevelBox box = FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
    LevelMaterials materials = Materials();
    Material materialX = materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FinishColor(filler.FinishKeyX));
    string name = $"{key} {piece.Position}";

    if (!DebugAssetCatalog.IsThreeFinishFiller(key))
    {
      SpawnBox(parent, name, box, materialX, ref bounds);
      return;
    }

    // Slot 0 (X) is set by SpawnMesh; slots 1 (Y) and 2 (Z) per component, the shared model stays untouched.
    Entity entity = SpawnMesh(parent, name, Meshes().UnitCubeByAxis, UnitHalfExtent, box, materialX, ref bounds);
    ModelComponent model = entity.Get<ModelComponent>();
    model.Materials[AxisCubeSplit.SlotY] = materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FinishColor(filler.FinishKeyY));
    model.Materials[AxisCubeSplit.SlotZ] = materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FinishColor(filler.FinishKeyZ));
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
    OpeningBoxes boxes = OpeningLayout.Layout(piece.Position, piece.Rotation, opening, DebugAssetCatalog.HasGlass(key),
                                              DebugAssetCatalog.JoinedSides(key));
    LevelMaterials materials = Materials();
    Material frameMaterial = materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FrameColor(key));

    var entity = new Entity($"{key} #{opening.OpeningId}");
    for (int index = 0; index < boxes.Frame.Count; index++)
    {
      SpawnBox(entity, $"Frame {index}", boxes.Frame[index], frameMaterial, ref bounds);
    }
    if (boxes.Glass != null)
    {
      // A flat two-sided pane (not a cube): no end faces, so the panes of a wide window meet without a seam.
      // The glass box's across-plane axis is Stride local Z, the pane's normal.
      Entity glass = SpawnMesh(entity, "Glass", Meshes().UnitPane, UnitHalfExtent, boxes.Glass,
                               materials.Get(EnMaterialKind.Glass, DebugAssetCatalog.GlassColor), ref bounds);
      glass.Get<ModelComponent>().IsShadowCaster = false;
    }
    if (boxes.Sill != null)
    {
      SpawnBox(entity, "Sill", boxes.Sill, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.SillColor(key)), ref bounds);
    }
    parent.AddChild(entity);
  }

  /// <summary>
  /// Spawns an entity piece: the spawn marker, or the type box with its facing tab and lamp light.
  /// </summary>
  /// <param name="parent">Chunk entity.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Entity data read from the map.</param>
  /// <param name="bounds">Bounds of everything drawn; grown by this piece.</param>
  private void SpawnEntityPiece(Entity parent, string key, LilPiece piece, EntityPieceData data, ref BoundingBox bounds)
  {
    LevelMaterials materials = Materials();
    LevelMeshes meshes = Meshes();
    Color color = DebugAssetCatalog.EntityColor(key);
    var entity = new Entity($"{key} #{data.EntityId}");

    if (DebugAssetCatalog.IsSpawn(key))
    {
      SpawnMarkerParts marker = SpawnMarkerLayout.Layout(piece.Position, piece.Rotation, data);
      Material material = materials.Get(EnMaterialKind.Standard, color);
      SpawnMesh(entity, "Capsule", meshes.UnitCapsule, UnitCapsuleHalfExtent, marker.Capsule, material, ref bounds);
      SpawnMesh(entity, "Arrow shaft", meshes.UnitCylinder, UnitHalfExtent, marker.ArrowShaft, material, ref bounds);
      SpawnMesh(entity, "Arrow head", meshes.UnitCone, UnitHalfExtent, marker.ArrowHead, material, ref bounds);
      parent.AddChild(entity);
      return;
    }

    EntityVisual visual = EntityLayout.Layout(piece.Position, piece.Rotation, data);
    bool isLamp = DebugAssetCatalog.LampKind(key) != EnLampKind.None;
    SpawnBox(entity, "Body", visual.Body, materials.Get(isLamp ? EnMaterialKind.Emissive : EnMaterialKind.Standard, color), ref bounds);
    if (visual.FacingTab != null)
    {
      SpawnBox(entity, "Tab", visual.FacingTab, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FacingTabColor(key)), ref bounds);
    }
    if (visual.Light != null)
    {
      entity.AddChild(CreateLampLight(visual.Light));
    }
    parent.AddChild(entity);
  }

  /// <summary>
  /// Creates a lamp's point light entity (shadows off).
  /// </summary>
  /// <param name="placement">Where the light goes.</param>
  /// <returns>Light entity.</returns>
  private static Entity CreateLampLight(LightPlacement placement)
  {
    var light = new LightComponent
    {
      Type = new LightPoint
      {
        Radius = DebugAssetCatalog.PointLightRadius,
        Color = new ColorRgbProvider(DebugAssetCatalog.LampLightColor.ToColor3()),
        Shadow = { Enabled = false },
      },
      Intensity = DebugAssetCatalog.PointLightIntensity,
    };

    var entity = new Entity("Light") { light };
    entity.Transform.Position = placement.Position;
    return entity;
  }

  /// <summary>
  /// Adds the level's dark ambient light under the root, so the lamps matter.
  /// </summary>
  /// <returns>The light's entity.</returns>
  private Entity SpawnAmbientLight()
  {
    var light = new LightComponent
    {
      Type = new LightAmbient { Color = new ColorRgbProvider(DebugAssetCatalog.AmbientLightColor.ToColor3()) },
      Intensity = DebugAssetCatalog.AmbientLightIntensity,
    };
    var entity = new Entity("Ambient light") { light };
    Root().AddChild(entity);
    return entity;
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
    => SpawnMesh(parent, name, Meshes().UnitCube, UnitHalfExtent, box, material, ref bounds);

  /// <summary>
  /// Spawns one of the shared unit meshes, placed and scaled like a box.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared unit model.</param>
  /// <param name="halfExtent">Half size of the unit model, for the bounds.</param>
  /// <param name="box">Placement, Stride coordinates.</param>
  /// <param name="material">Material of this entity.</param>
  /// <param name="bounds">Bounds of everything drawn; grown by this mesh.</param>
  /// <returns>The spawned entity.</returns>
  private static Entity SpawnMesh(Entity parent, string name, Model mesh, Vector3 halfExtent, LevelBox box, Material material,
                                  ref BoundingBox bounds)
  {
    var model = new ModelComponent(mesh);
    // Material slot 0 overridden for this component only; the shared model stays untouched.
    model.Materials[0] = material;

    var entity = new Entity(name) { model };
    entity.Transform.Position = box.Center;
    entity.Transform.Rotation = box.Rotation;
    entity.Transform.Scale = box.Scale;
    parent.AddChild(entity);

    // Unit model centred on the origin, transformed like the entity: its world-space box.
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(-halfExtent, halfExtent);
    BoundingBox.Transform(ref unit, ref world, out BoundingBox boxBounds);
    bounds = BoundingBox.Merge(bounds, boxBounds);
    return entity;
  }

  /// <summary>
  /// Logs one summary line per draw, plus the first few broken pieces.
  /// </summary>
  /// <param name="kind">What kind of draw it was.</param>
  /// <param name="counts">Pieces drawn, by kind, with unknown keys and broken pieces.</param>
  /// <param name="overlay">What went into the debug overlay.</param>
  private void LogBuild(string kind, BuildCounts counts, OverlayCounts overlay)
  {
    SortedDictionary<string, int> unknownByKey = counts.UnknownByKey;
    List<string> problems = counts.Problems;
    string unknown = unknownByKey.Count == 0
      ? "none"
      : string.Join(", ", unknownByKey.Select(entry => $"{entry.Key} × {entry.Value}"));
    Log.Info($"LevelReal: {kind} ({_chunkEntities.Count} chunks shown); drew {counts.Faces} face, {counts.Openings} opening, {counts.Fillers} filler and {counts.Entities} entity pieces; "
             + $"unknown keys (magenta): {unknown}; broken: {problems.Count}; "
             + $"overlay: {overlay.Chunks} chunks, {overlay.ReservedCells} reserved cells, {overlay.Areas} areas, broken reservations: {overlay.Problems.Count}.");

    foreach (string problem in problems.Take(MaxReportedProblems))
    {
      Log.Warning($"LevelReal: broken {problem}");
    }
    foreach (string problem in overlay.Problems.Take(MaxReportedProblems))
    {
      Log.Warning($"LevelReal: broken {problem}");
    }
  }

  /// <summary>
  /// Moves the scene's main camera to a 3/4 view of the given bounds.
  /// </summary>
  /// <param name="bounds">Bounds to show, Stride coordinates.</param>
  /// <param name="mode">Whether to move always, or only when the view zooms out.</param>
  /// <returns>True when a camera was found and moved.</returns>
  private bool FrameCamera(BoundingBox bounds, EnCameraFraming mode)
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
    if (mode == EnCameraFraming.ZoomOutOnly
        && !CameraFraming.IsFarther(camera.Entity.Transform.Position, placement, bounds.Center))
      return false; // the camera already sees it from farther away

    camera.Entity.Transform.Position = placement.Position;
    camera.Entity.Transform.Rotation = placement.Rotation;
    Log.Info($"LevelReal: camera framed ({mode}).");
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
