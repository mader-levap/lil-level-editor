using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Engine;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Compositing;

namespace LostInLimbo.LevelEditor.Services.LevelReal.General;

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
  /// The realizer decides what each piece key looks like; a key it does not know is a magenta box. The debug overlay
  /// (chunk boundaries, reservation boxes, area bounds with labels, points of interest) is built every time and shown while
  /// <see cref="DebugOverlayVisible"/> is true.
  /// </remarks>
  /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
  /// <exception cref="ObjectDisposedException">The service was disposed.</exception>
  void Rebuild(LilWorld world);

  /// <summary>
  /// Updates the level when the generation state changed since the last call; otherwise does nothing. Cheap when
  /// nothing changed (no world copy). Called every frame by <see cref="LevelRealScript"/>.
  /// </summary>
  /// <remarks>
  /// A published world (a Start finished, a Step ended, a map was imported) is drawn as <see cref="RedrawPlanner"/>
  /// decides: fully for a new run, otherwise only the chunks changed since the drawn world; the debug overlay is always
  /// rebuilt. Without a world the
  /// level is kept only while a Step or a resumed run is running; otherwise (a new run, a Clear, a canceled or failed
  /// run) it is cleared.
  /// </remarks>
  /// <exception cref="InvalidOperationException">The level generation service is not registered.</exception>
  /// <exception cref="ObjectDisposedException">The service was disposed.</exception>
  void Sync();

  /// <summary>
  /// Whether <see cref="Sync"/> has handled the current generation state, so the level shows the
  /// latest published world (without one it is empty, or kept while a run goes on). Cheap (no world copy).
  /// </summary>
  /// <remarks>
  /// Loop generation waits for this before starting the next run. Stays false while nothing calls
  /// <see cref="Sync"/> (no <see cref="LevelRealScript"/> in the scene).
  /// </remarks>
  bool IsInSync { get; }

  /// <summary>
  /// Whether the debug overlay (reservation and collision boxes, surfaces and holders, chunk boundaries, area bounds and labels, points of
  /// interest) is shown. False at start.
  /// </summary>
  /// <remarks>
  /// Set by the view toolbar's debug overlay toggle. Takes effect at once: the overlay of the last build is
  /// attached to or detached from the level, without a rebuild.
  /// </remarks>
  bool DebugOverlayVisible { get; set; }

  /// <summary>
  /// Which parts of the debug overlay (chunk borders, areas, reservations, collision boxes with surfaces and holders, points of interest) are shown while it is
  /// visible. At start those of <see cref="General.DebugOverlayParts.Default"/>.
  /// </summary>
  /// <remarks>
  /// Set by the view toolbar's overlay parts dropdown. Takes effect at once: the parts of the last build are attached
  /// to or detached from the overlay, without a rebuild. Independent of <see cref="DebugOverlayVisible"/>.
  /// </remarks>
  /// <exception cref="ArgumentNullException">The value set is null.</exception>
  DebugOverlayParts DebugOverlayParts { get; set; }

  /// <summary>
  /// Heights of the level, whatever part of it is shown; null when nothing is drawn or no cell is in use.
  /// </summary>
  LevelHeights? Heights { get; }

  /// <summary>
  /// Height above which the level is hidden, a Z cell coordinate: everything whose base (<see cref="PieceBase"/>) is there or higher,
  /// with its shadows and lights, and the same of the debug overlay. Null, as at the start, hides nothing.
  /// </summary>
  /// <remarks>
  /// Set by the height slider. Takes effect at once, without a redraw. Any number is kept, also for levels that don't reach it or start
  /// above it; what is used for this level is <see cref="ShownHeightLimit"/>.
  /// </remarks>
  int? HeightLimit { get; set; }

  /// <summary>
  /// The limit in use: <see cref="HeightLimit"/> fitted to this level (<see cref="LevelHeights.Fit"/>). Null when everything is shown.
  /// </summary>
  int? ShownHeightLimit { get; }

  /// <summary>
  /// How damaged the level is shown: natural wear and corruption. At the start with the level's own numbers.
  /// </summary>
  /// <remarks>
  /// Set by the view toolbar. Takes effect at once, without a redraw, and stays for every level shown afterwards. With
  /// <see cref="LevelWear.IsFromLevel"/> its wear and corruption are always those of the level, whatever was set, and 0 without one.
  /// </remarks>
  /// <exception cref="ArgumentNullException">The value set is null.</exception>
  /// <exception cref="ArgumentException">The values set are wrong (<see cref="LevelWear.Problem"/>).</exception>
  LevelWear Wear { get; set; }

  /// <summary>
  /// What can be opened: leaves of doors and casements of windows, then the moving parts of entities, such as sliding doors of showers. Each
  /// by the id of its opening or entity and its number. Without those that <see cref="HeightLimit"/> hides.
  /// </summary>
  /// <remarks>
  /// Every draw makes new, closed ones: of the whole level, or of the chunks that changed. Tell them to move on the game thread; what they do
  /// shows at once and doesn't change the world.
  /// </remarks>
  IReadOnlyList<Leaf> Leaves { get; }

  /// <summary>
  /// Finds the leaf that is seen at a point of the main camera's picture.
  /// </summary>
  /// <param name="point">Point, from (0, 0) at the upper left to (1, 1) at the lower right.</param>
  /// <returns>The leaf; null when there is none, a wall or floor hides it, or there is no camera. Furniture doesn't hide it.</returns>
  Leaf? LeafAt(Vector2 point);

  /// <summary>
  /// Id of the theme catalog that the level was made from, also while the level is hidden (<see cref="Problems"/>); empty when it has
  /// none. Without a level, the one picked for new levels.
  /// </summary>
  string CatalogId { get; }

  /// <summary>
  /// Names of the realizers to choose from, in the order to show them: those that draw levels of <see cref="CatalogId"/>. Never
  /// empty; the first is the default.
  /// </summary>
  IReadOnlyList<string> RealizerNames { get; }

  /// <summary>
  /// Name of the realizer that draws levels of <see cref="CatalogId"/>, one of <see cref="RealizerNames"/>.
  /// </summary>
  /// <remarks>
  /// Set by the view toolbar's realizers button and its list. Takes effect at once: the world that is shown is drawn again as a whole,
  /// also while a run goes on; the camera stays where it is. With nothing shown, it holds from the next draw on. The choice is
  /// remembered for this catalog; levels of another one have their own.
  /// </remarks>
  /// <exception cref="ArgumentNullException">The value set is null.</exception>
  /// <exception cref="ArgumentException">The value set is not one of <see cref="RealizerNames"/>.</exception>
  string SelectedRealizer { get; set; }

  /// <summary>Names of the realizers that were picked, by the id of the catalog they were picked for. For saving.</summary>
  IReadOnlyDictionary<string, string> RealizerChoices { get; }

  /// <summary>
  /// Takes over saved choices. For the start: a level that is shown isn't drawn again.
  /// </summary>
  /// <param name="choices">
  /// Names of realizers by catalog id; null for none. An unknown name, or one that doesn't draw that catalog, is ignored.
  /// </param>
  void RestoreRealizerChoices(IReadOnlyDictionary<string, string>? choices);

  /// <summary>
  /// Why no level is shown, one sentence for each problem: the theme catalog picked for new levels can't be used
  /// (<see cref="ILevelGenService.CatalogProblems"/>). Empty when levels are shown. The level isn't lost meanwhile: it is drawn as
  /// soon as another catalog is picked.
  /// </summary>
  IReadOnlyList<string> Problems { get; }

  /// <summary>
  /// Labels of the debug overlay from the last build (area tags, one block per area box, one row per area), without those of areas
  /// that <see cref="HeightLimit"/> hides; empty
  /// after <see cref="Clear"/>. The UI shows them while <see cref="DebugOverlayVisible"/> is true and
  /// <see cref="DebugOverlayParts"/> shows areas.
  /// </summary>
  IReadOnlyList<OverlayLabel> OverlayLabels { get; }

  /// <summary>
  /// Incremented whenever <see cref="OverlayLabels"/> changes, so the UI rebuilds its labels only then.
  /// </summary>
  int OverlayLabelsVersion { get; }

  /// <summary>
  /// Asks to move the camera to a view of the level when the world of the run just started is drawn. Call right after a
  /// successful generation Start (button, F5, loop iteration); Steps never ask.
  /// </summary>
  /// <param name="mode">
  /// <see cref="EnCameraFraming.Always"/> moves the camera to the framed view; <see cref="EnCameraFraming.ZoomOutOnly"/>
  /// only when that view is farther from the level than the camera is.
  /// </param>
  /// <remarks>
  /// The view is chosen by <see cref="GenerationView"/>: a door that leads outside, or from above while <see cref="ShownHeightLimit"/>
  /// hides something, never far from the map's origin and not inside the level if possible. Moving the limit later doesn't move the camera.
  /// Framed on the first draw of that run, whatever its result (Finished, Paused, ValidationError), when anything is
  /// drawn: the whole level's pieces, or the live areas while there are no pieces yet. Dropped when a newer command
  /// (a Step, a Clear, another Start) comes first, for example after a run that ended without a world.
  /// </remarks>
  /// <exception cref="InvalidOperationException">The level generation service is not registered.</exception>
  void RequestFraming(EnCameraFraming mode);

  /// <summary>
  /// Extent of what is drawn, Stride coordinates: all pieces, or the areas while there are no pieces yet. What
  /// <see cref="HeightLimit"/> hides counts too. Null when nothing is drawn.
  /// </summary>
  BoundingBox? ShownBounds { get; }

  /// <summary>
  /// Moves the camera at once so that it shows a box as a whole.
  /// </summary>
  /// <param name="bounds">Box, Stride coordinates.</param>
  /// <param name="yaw">Yaw to look with, radians; null for the usual one (<see cref="CameraFraming.YawRadians"/>).</param>
  /// <param name="pitch">Pitch to look with, radians; null for the usual one (<see cref="CameraFraming.PitchRadians"/>).</param>
  /// <returns>False when the camera was not moved: there is none, its picture has no size, or the box is not finite.</returns>
  bool FrameCamera(BoundingBox bounds, float? yaw = null, float? pitch = null);
}

/// <summary>
/// Level realization service. Owns the <c>Level</c> root entity in the scene, the shared meshes and
/// the material cache; everything it spawns is a child of <c>Level</c>, so clearing leaks nothing.
/// </summary>
/// <remarks>
/// <para>
/// Registered in <c>LostInLimboEditor.PrepareContext</c>, before the scene system, the graphics device
/// and the content manager exist; they are resolved on first use. Driven by <see cref="LevelRealScript"/>.
/// Hierarchy: <c>Level</c> → <c>Space {id}</c> → <c>Chunk (x, y, z)</c> → <c>Layer {z}</c> → piece entities. A chunk entity is the
/// unit of redrawing, see <see cref="ILevelRealService.Sync"/>; a layer entity, with the pieces of one base, that of hiding, see
/// <see cref="ILevelRealService.HeightLimit"/>. The debug overlay
/// mirrors it once per part under <c>Level</c> → <c>Debug overlay</c> → <c>Chunk borders</c> / <c>Reservations</c> /
/// <c>Collisions</c> / <c>Areas</c> / <c>POIs</c> → <c>Space {id}</c> → <c>Chunk (x, y, z)</c> (collisions, areas and POIs: their entities). The overlay is attached only
/// while it is visible, each part root only while its part is shown (see <see cref="ILevelRealService.DebugOverlayParts"/>).
/// </para>
/// <para>
/// The work is split: this service does what every realizer shares (syncing with generation, the hierarchy, partial
/// redraws, the debug overlay, camera framing, the error box of unknown keys, the log); an <see cref="ILevelRealizer"/>
/// turns each piece into entities (see <c>Realizers/</c>). One of them is in use at a time
/// (see <see cref="ILevelRealService.SelectedRealizer"/>): which ones may draw a level follows from its theme catalog.
/// </para>
/// </remarks>
public sealed class LevelRealService : GameServiceBase, ILevelRealService, IDisposable
{
  /// <summary>Name of the root entity.</summary>
  private const string RootEntityName = "Level";

  /// <summary>Name of the debug overlay's root entity.</summary>
  private const string OverlayEntityName = "Debug overlay";

  /// <summary>Name of the overlay part root holding chunk boundary wires.</summary>
  private const string ChunkBordersEntityName = "Chunk borders";

  /// <summary>Name of the overlay part root holding reservation boxes.</summary>
  private const string ReservationsEntityName = "Reservations";

  /// <summary>Name of the overlay part root holding collision boxes, surfaces and holders.</summary>
  private const string CollisionsEntityName = "Collisions";

  /// <summary>Name of the overlay part root holding area wireframes.</summary>
  private const string AreasEntityName = "Areas";

  /// <summary>Name of the overlay part root holding the markers of points of interest.</summary>
  private const string PoisEntityName = "POIs";

  /// <summary>Most broken pieces described one by one in the log per build; the rest are only counted.</summary>
  private const int MaxReportedProblems = 5;

  /// <summary>Log kind of a drawn piece whose realizer gave no kind (does not happen with <see cref="PieceRealization.Drawn"/>).</summary>
  private const string UnnamedPieceKind = "piece";

  /// <summary>
  /// Pieces drawn in one build, by kind.
  /// </summary>
  private sealed class BuildCounts
  {
    /// <summary>Pieces drawn by the realizer, by the kind it reported.</summary>
    public SortedDictionary<string, int> DrawnByKind { get; } = new(StringComparer.Ordinal);

    /// <summary>Pieces with an unknown key (drawn magenta), by key.</summary>
    public SortedDictionary<string, int> UnknownByKey { get; } = new(StringComparer.Ordinal);

    /// <summary>Broken pieces (not drawn).</summary>
    public List<string> Problems { get; } = [];
  }

  /// <summary>
  /// What one build put into the debug overlay.
  /// </summary>
  /// <param name="Chunks">Chunks drawn (boundary wires).</param>
  /// <param name="Reservations">Reservation boxes drawn.</param>
  /// <param name="Collisions">Collision boxes drawn.</param>
  /// <param name="Spots">Surfaces and holders drawn.</param>
  /// <param name="Areas">Area wireframes drawn.</param>
  /// <param name="Pois">Points of interest marked.</param>
  /// <param name="Problems">Reservations, collision boxes, surfaces, holders and points of interest that could not be read (not drawn).</param>
  private sealed record OverlayCounts(int Chunks, int Reservations, int Collisions, int Spots, int Areas, int Pois, IReadOnlyList<string> Problems);

  /// <summary>Game services; the engine systems are resolved from them on first use.</summary>
  private readonly IServiceRegistry _services;

  /// <summary>All realizers, in the order to show them.</summary>
  private readonly ILevelRealizer[] _realizers;

  /// <summary>The realizer in use: turns pieces into entities. Set before each full draw (<see cref="RealizerFor"/>).</summary>
  private ILevelRealizer _realizer;

  /// <summary>Realizers the user picked, by catalog id.</summary>
  private readonly Dictionary<string, ILevelRealizer> _choices = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>Root entity of everything spawned; null until first needed.</summary>
  private Entity? _root;

  /// <summary>Shared meshes; null until first needed.</summary>
  private LevelMeshes? _meshes;

  /// <summary>Material cache; null until first needed.</summary>
  private LevelMaterials? _materials;

  /// <summary>Models and materials that are assets; null until first used.</summary>
  private LevelModels? _models;

  /// <summary>Damages the materials of both; null until one of them is needed.</summary>
  private WearMaterials? _wearMaterials;

  /// <summary>What was set as <see cref="Wear"/>; the numbers of the level are not in it.</summary>
  private LevelWear _wear = LevelWear.Default;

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

  /// <summary>Backing field of <see cref="DebugOverlayParts"/>.</summary>
  private DebugOverlayParts _debugOverlayParts = DebugOverlayParts.Default;

  /// <summary>Part root of chunk boundary wires in <see cref="_overlayRoot"/>; null whenever that is null.</summary>
  private Entity? _overlayChunkBorders;

  /// <summary>Part root of reservation boxes in <see cref="_overlayRoot"/>; null whenever that is null.</summary>
  private Entity? _overlayReservations;

  /// <summary>Part root of collision boxes, surfaces and holders in <see cref="_overlayRoot"/>; null whenever that is null.</summary>
  private Entity? _overlayCollisions;

  /// <summary>Part root of area wireframes in <see cref="_overlayRoot"/>; null whenever that is null.</summary>
  private Entity? _overlayAreas;

  /// <summary>Part root of the markers of points of interest in <see cref="_overlayRoot"/>; null whenever that is null.</summary>
  private Entity? _overlayPois;

  /// <summary>
  /// What the height limit hides in the overlay: each entity with its parent and base. Entities in it are attached only while shown.
  /// </summary>
  private readonly List<(Entity Parent, Entity Item, int Base)> _overlayItems = [];

  /// <summary>Labels of the last build, also the hidden ones.</summary>
  private IReadOnlyList<OverlayLabel> _allOverlayLabels = [];

  /// <summary>Backing field of <see cref="OverlayLabels"/>.</summary>
  private IReadOnlyList<OverlayLabel> _overlayLabels = [];

  /// <summary>Backing field of <see cref="HeightLimit"/>.</summary>
  private int? _heightLimit;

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

  /// <summary>Edges of walls that the level draws; null when nothing is drawn, or the realizer draws them all.</summary>
  private DrawnEdges? _edges;

  /// <summary>
  /// World of the level, for drawing it again (see <see cref="SelectedRealizer"/>); null when there is none. While it is hidden
  /// (see <see cref="Problems"/>), <see cref="_drawn"/> is null.
  /// Kept because generation has no world to give while a run goes on. Shared, so read-only.
  /// </summary>
  private LilWorld? _world;

  /// <summary>Space entities under the root, by space id.</summary>
  private readonly Dictionary<int, Entity> _spaceEntities = new();

  /// <summary>Chunk entities under their space entities: the units of redrawing.</summary>
  private readonly Dictionary<SpaceChunk, Entity> _chunkEntities = new();

  /// <summary>
  /// Layer entities of every chunk entity, with their bases. A hidden layer isn't attached to its chunk entity, so this is the only
  /// way to it.
  /// </summary>
  private readonly Dictionary<SpaceChunk, List<(int Base, Entity Entity)>> _layerEntities = new();

  /// <summary>What lets the sky's light in through windows only; null when there is none, as in tests.</summary>
  private ISkyLightService? SkyLight => _services.GetService<ISkyLightService>();

  /// <summary>
  /// Creates the service with all realizers of the editor (see <see cref="LevelRealizers"/>).
  /// </summary>
  /// <param name="services">Game services (engine systems may not be registered yet).</param>
  /// <exception cref="ArgumentNullException"><paramref name="services"/> is null.</exception>
  public LevelRealService(IServiceRegistry services)
    : this(services, LevelRealizers.CreateAll())
  {
  }

  /// <summary>
  /// Creates the service.
  /// </summary>
  /// <param name="services">Game services (engine systems may not be registered yet).</param>
  /// <param name="realizers">Realizers to choose from, in the order to show them; every level must have one that draws it.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">
  /// <paramref name="realizers"/> is empty, or holds null, a blank name or two names that differ at most in case.
  /// </exception>
  public LevelRealService(IServiceRegistry services, IReadOnlyList<ILevelRealizer> realizers)
  {
    _services = services ?? throw new ArgumentNullException(nameof(services));
    ArgumentNullException.ThrowIfNull(realizers);
    if (realizers.Count == 0) throw new ArgumentException("At least one realizer is needed.", nameof(realizers));

    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (ILevelRealizer? realizer in realizers)
    {
      if (realizer == null) throw new ArgumentException("A realizer is null.", nameof(realizers));
      if (string.IsNullOrWhiteSpace(realizer.Name))
        throw new ArgumentException($"The realizer {realizer.GetType().Name} has no name.", nameof(realizers));
      if (!names.Add(realizer.Name)) throw new ArgumentException($"Two realizers are named \"{realizer.Name}\".", nameof(realizers));
    }

    _realizers = [.. realizers];
    _realizer = _realizers[0];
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
                                             levelGen.Status().Result, levelGen.RunInputs(), levelGen.CommandVersion)
             && IsVisibilityRight;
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
    }
  }

  /// <inheritdoc />
  public DebugOverlayParts DebugOverlayParts
  {
    get => _debugOverlayParts;
    set
    {
      ArgumentNullException.ThrowIfNull(value);
      if (_debugOverlayParts == value) return;
      _debugOverlayParts = value;
      ApplyOverlayParts();
    }
  }

  /// <inheritdoc />
  public LevelWear Wear
  {
    get => _wear.For(_world);
    set
    {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Problem() is { } problem) throw new ArgumentException(problem, nameof(value));
      _wear = value;
      ShowWear();
    }
  }

  /// <inheritdoc />
  public LevelHeights? Heights { get; private set; }

  /// <inheritdoc />
  public int? HeightLimit
  {
    get => _heightLimit;
    set
    {
      if (_heightLimit == value) return;
      _heightLimit = value;
      ApplyHeightLimit();
    }
  }

  /// <inheritdoc />
  public int? ShownHeightLimit => Heights?.Fit(_heightLimit);

  #region Realizers

  /// <inheritdoc />
  public string CatalogId => _world != null
    ? CatalogIdOf(_world)
    : _services.GetService<ILevelGenService>()?.Catalogs.Selected.Id ?? string.Empty;

  /// <inheritdoc />
  public IReadOnlyList<string> RealizerNames
  {
    get
    {
      string catalogId = CatalogId;
      return [.. _realizers.Where(realizer => realizer.Draws(catalogId)).Select(realizer => realizer.Name)];
    }
  }

  /// <inheritdoc />
  public string SelectedRealizer
  {
    get => RealizerFor(CatalogId).Name;
    set
    {
      ArgumentNullException.ThrowIfNull(value);
      string catalogId = CatalogId;
      _choices[catalogId] = Array.Find(_realizers, realizer => realizer.Name == value && realizer.Draws(catalogId))
        ?? throw new ArgumentException($"No realizer named \"{value}\" draws levels of the catalog \"{catalogId}\".", nameof(value));

      // The camera stays, also with a framing request pending: that one waits for the world of its own run.
      if (_drawn != null && !ReferenceEquals(_realizer, RealizerFor(catalogId))) DrawAgain("realizer switched", mayFrame: false);
    }
  }

  /// <inheritdoc />
  public IReadOnlyDictionary<string, string> RealizerChoices => _choices.ToDictionary(choice => choice.Key, choice => choice.Value.Name);

  /// <inheritdoc />
  public void RestoreRealizerChoices(IReadOnlyDictionary<string, string>? choices)
  {
    _choices.Clear();
    if (choices == null) return;
    foreach ((string catalogId, string name) in choices)
    {
      ILevelRealizer? realizer = Array.Find(
        _realizers, known => string.Equals(known.Name, name, StringComparison.OrdinalIgnoreCase) && known.Draws(catalogId));
      if (realizer != null) _choices[catalogId] = realizer;
    }
  }

  /// <summary>
  /// Gives the realizer for levels of a catalog.
  /// </summary>
  /// <param name="catalogId">Id of the catalog; empty for none.</param>
  /// <returns>The one the user picked for it, otherwise the first that draws it.</returns>
  /// <exception cref="InvalidOperationException">No realizer draws it.</exception>
  private ILevelRealizer RealizerFor(string catalogId) =>
    _choices.GetValueOrDefault(catalogId)
    ?? Array.Find(_realizers, realizer => realizer.Draws(catalogId))
    ?? throw new InvalidOperationException($"No realizer draws levels of the catalog \"{catalogId}\".");

  /// <summary>
  /// Gives the id of a world's catalog.
  /// </summary>
  /// <param name="world">World.</param>
  /// <returns>Id; empty when there is none.</returns>
  private static string CatalogIdOf(LilWorld world) => world.Meta.Catalog?.Assets.Id ?? string.Empty;

  #endregion

  #region Hiding

  /// <inheritdoc />
  public IReadOnlyList<string> Problems => _services.GetService<ILevelGenService>()?.CatalogProblems ?? [];

  /// <summary>
  /// Whether the level is drawn or hidden as it has to be. Without a level the picked catalog isn't asked, as that may read its files.
  /// </summary>
  private bool IsVisibilityRight => _world == null || (_drawn != null) == (Problems.Count == 0);

  /// <summary>
  /// Takes the level away, but remembers its world (see <see cref="Problems"/>).
  /// </summary>
  /// <param name="world">World of the level.</param>
  private void Hide(LilWorld world)
  {
    Clear();
    _world = world;
  }

  #endregion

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
    SkyLight?.Update();

    // Cheap check first: a new world (copied once per published state) means a redraw.
    long version = levelGen.CommandVersion;
    EnGenResult result = levelGen.Status().Result;
    LevelGenRunInputs? runInputs = levelGen.RunInputs();
    if (!PublishedWorldCheck.HasChanged(_syncedResult, _syncedRunInputs, _syncedVersion, result, runInputs, version))
    {
      if (IsVisibilityRight) return;
      // Another catalog was picked. A level that appears only now gets the view its run or import asked for.
      if (_drawn != null && _world != null) Hide(_world);
      else DrawAgain("catalog can be used", mayFrame: true);
      return;
    }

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
    foreach (SpaceChunk chunk in _layerEntities.Keys.ToArray()) ReleaseLayers(chunk);
    _overlayItems.Clear();
    _overlayRoot = null;
    _overlayChunkBorders = null;
    _overlayReservations = null;
    _overlayCollisions = null;
    _overlayAreas = null;
    _overlayPois = null;
    _spaceEntities.Clear();
    _chunkEntities.Clear();
    _chunkBounds.Clear();
    _realizer.Clear();
    _drawn = null;
    _edges = null;
    _world = null;
    Heights = null;
    SkyLight?.Clear();
    _allOverlayLabels = [];
    if (_overlayLabels.Count > 0) OverlayLabels = [];
  }

  /// <inheritdoc />
  public void Rebuild(LilWorld world)
  {
    ArgumentNullException.ThrowIfNull(world);
    ObjectDisposedException.ThrowIf(_disposed, this);
    _world = world;
    DrawAgain("full rebuild", mayFrame: true);
  }

  /// <summary>
  /// Removes everything, takes the root entity out of the scene and disposes the shared meshes, models and materials.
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
    _materials?.Dispose();
    _materials = null;
    _models?.Dispose();
    _models = null;
    _wearMaterials?.Dispose();
    _wearMaterials = null;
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

    if (Problems.Count > 0)
    {
      Hide(world);
      return;
    }

    // Parts must be drawn by the realizer that drew the rest.
    RedrawPlan plan = RedrawPlanner.Plan(_drawn, world.RunId, map);
    bool sameRealizer = ReferenceEquals(_realizer, RealizerFor(CatalogIdOf(world)));
    switch (sameRealizer ? plan.Kind : EnRedrawKind.Full)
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
  /// Removes what is drawn and draws the whole world again, with the realizer of its catalog. Hides it while the picked catalog can't
  /// be used.
  /// </summary>
  /// <param name="kind">What kind of draw it is, for the log.</param>
  /// <param name="mayFrame">Whether a pending framing request may move the camera now.</param>
  private void DrawAgain(string kind, bool mayFrame)
  {
    // Cleared first, while the realizer that drew the level is still in use: it has to drop what it holds.
    LilWorld? world = _world;
    Clear();
    if (world?.Map is not { } map) return;

    if (Problems.Count > 0)
    {
      _world = world;
      return;
    }
    _realizer = RealizerFor(CatalogIdOf(world));
    DrawAll(world, map, kind, mayFrame);
  }

  /// <summary>
  /// Draws all pieces of a world into the empty level.
  /// </summary>
  /// <param name="world">World to show.</param>
  /// <param name="map">Its map.</param>
  /// <param name="kind">What kind of draw it is, for the log.</param>
  /// <param name="mayFrame">Whether a pending framing request may move the camera now.</param>
  private void DrawAll(LilWorld world, LilMap map, string kind, bool mayFrame)
  {
    SkyLight?.Show(map); // calculated while the pieces are drawn
    Heights = LevelHeights.Of(map); // first, so nothing hidden gets into the scene
    var counts = new BuildCounts();
    Lazy<OpeningPieceIndex> openings = IndexOpenings(world, map);
    _edges = FindEdges(world, map);
    foreach (PieceGroup group in PieceGrouping.Group(map.Pieces))
    {
      SpawnGroup(world, map, openings, group, counts);
    }

    FinishDraw(world, map, counts, kind, mayFrame);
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
    SkyLight?.Show(map); // the whole level: light from a new window goes on into other chunks
    Heights = LevelHeights.Of(map); // first, so nothing hidden gets into the scene
    foreach (int spaceId in plan.RemovedSpaces)
    {
      RemoveSpaceEntity(spaceId);
    }

    var counts = new BuildCounts();
    // What draws the edge of a wall may lie in the next chunk; the wall must then be closed there, or no longer be, as well.
    DrawnEdges? edges = FindEdges(world, map);
    List<SpaceChunk> chunks = [.. plan.Chunks];
    if (edges != null && _edges != null) chunks.AddRange(edges.ChunksChangedSince(map, _edges).Except(plan.Chunks));
    _edges = edges;
    if (chunks.Count > 0)
    {
      Dictionary<SpaceChunk, PieceGroup> groups = PieceGrouping.Group(map.Pieces)
        .ToDictionary(group => new SpaceChunk(group.SpaceId, group.ChunkKey));
      Lazy<OpeningPieceIndex> openings = IndexOpenings(world, map);
      foreach (SpaceChunk chunk in chunks)
      {
        RemoveChunkEntity(chunk);
        if (groups.TryGetValue(chunk, out PieceGroup? group)) SpawnGroup(world, map, openings, group, counts);
      }
    }

    // Spaces whose last chunk went away.
    foreach (int spaceId in _spaceEntities.Where(entry => entry.Value.Transform.Children.Count == 0).Select(entry => entry.Key).ToArray())
    {
      RemoveSpaceEntity(spaceId);
    }

    FinishDraw(world, map, counts,
               $"redrew {chunks.Count} changed chunks, dropped {plan.RemovedSpaces.Count} removed spaces");
  }

  /// <summary>
  /// Ends every draw: rebuilds the debug overlay, records what is drawn, logs, frames the camera when a Start asked
  /// for it (see <see cref="RequestFraming"/>) and lets the realizer finish (level-wide entities such as lights).
  /// </summary>
  /// <param name="world">Drawn world.</param>
  /// <param name="map">Its map.</param>
  /// <param name="counts">Pieces drawn now.</param>
  /// <param name="kind">What kind of draw it was, for the log.</param>
  /// <param name="mayFrame">Whether a pending framing request may move the camera now; otherwise it stays pending.</param>
  private void FinishDraw(LilWorld world, LilMap map, BuildCounts counts, string kind, bool mayFrame = true)
  {
    Heights = LevelHeights.Of(map);
    OverlayCounts overlay = BuildOverlay(map);
    ApplyHeightLimit(); // chunks that weren't redrawn, too: the level may span other heights now
    _drawn = new DrawnLevel(world.RunId, map.RealizedRevision, _spaceEntities.Keys.ToArray());
    _world = world;
    LogBuild(kind, counts, overlay);
    if (mayFrame) ApplyFramingRequest(world, map);
    _realizer.FinishDraw(_root, _chunkEntities.Count > 0);
    ShowWear(); // last: all materials exist now, and get their damage together
    SkyLight?.Update(); // often there already, so a new level isn't shown too bright first
  }

  /// <summary>
  /// Shows the level as damaged as <see cref="Wear"/> says, also on materials that are new, and dims the lamps with their shades.
  /// </summary>
  private void ShowWear()
  {
    LevelWear wear = Wear;
    if (_wearMaterials != null) _wearMaterials.Wear = wear;
    // Hidden ones too: moving the height limit draws nothing anew.
    foreach (LampComponent lamp in ComponentsOf<LampComponent>(isHiddenToo: true)) lamp.ShowDamage(wear);
  }

  /// <summary>
  /// Finds the components of a kind that belong to the level's pieces.
  /// </summary>
  /// <typeparam name="T">Kind of component.</typeparam>
  /// <param name="isHiddenToo">Whether those above the height limit count, too.</param>
  /// <returns>The components.</returns>
  private IEnumerable<T> ComponentsOf<T>(bool isHiddenToo) where T : EntityComponent
  {
    int? limit = isHiddenToo ? null : ShownHeightLimit;
    return _layerEntities.Values.SelectMany(layers => layers).Where(layer => LevelHeights.IsShown(layer.Base, limit))
      .SelectMany(layer => LevelEntities.Find<T>(layer.Entity));
  }

  /// <inheritdoc />
  public IReadOnlyList<Leaf> Leaves =>
    [.. ComponentsOf<LeafComponent>(isHiddenToo: false).Select(component => component.Leaf).OfType<Leaf>()
      .OrderBy(leaf => leaf.Owner).ThenBy(leaf => leaf.OwnerId).ThenBy(leaf => leaf.Number)];

  /// <inheritdoc />
  public Leaf? LeafAt(Vector2 point)
  {
    if (_world?.Map is not { } map || _drawn == null || FindCamera()?.Entity is not { } entity) return null;
    ViewLens lens = LensOf(entity.Get<CameraComponent>());
    if (!(float.IsFinite(lens.AspectRatio) && lens.AspectRatio > 0.0f)) return null; // a minimized window
    entity.Transform.GetWorldTransformation(out Vector3 position, out Quaternion rotation, out _);
    ThmCatalog? catalog = _world.Meta.Catalog;
    return LeafPicker.FindFirst(position, LeafPicker.EndOfSight(point, lens, position, rotation), ComponentsOf<LeafComponent>(isHiddenToo: false),
                                () => WallsOf(map, catalog, ShownHeightLimit));
  }

  /// <summary>
  /// Lists the walls and floors.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="catalog">Catalog of its world.</param>
  /// <param name="limit">Height from which on nothing is shown; null for none.</param>
  /// <returns>Boxes of all their pieces shown.</returns>
  private static IEnumerable<LevelBox> WallsOf(LilMap map, ThmCatalog? catalog, int? limit)
  {
    var openings = new OpeningPieceIndex(map, null); // walls need none
    return Enumerable.Range(0, map.Pieces.Count).Where(index =>
    {
      LilPiece piece = map.Pieces[index];
      return catalog != null && catalog.Assets.Assets.TryGetValue(PieceKeys.Resolve(map, piece), out ThmAsset? asset) && SurfacePieceReader.IsSurface(asset.Kind)
        && LevelHeights.IsShown(PieceBase.Of(map, catalog, piece), limit);
    }).SelectMany(index => PieceBoxes.Of(map, catalog, openings, index));
  }

  /// <summary>
  /// Frames the camera when this draw shows the world of the run that requested it (see <see cref="RequestFraming"/>).
  /// </summary>
  /// <param name="world">Drawn world.</param>
  /// <param name="map">Its map (its areas are framed while no pieces are drawn).</param>
  private void ApplyFramingRequest(LilWorld world, LilMap map)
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
    if (FindCameraFor(bounds) is not { } camera) return;

    var outside = new OutsideCells(map);
    int? limit = ShownHeightLimit;
    OutsideDoor? door = limit == null ? OutsideDoors.FindClosest(map, outside) : null;
    GenerationViewResult view = GenerationView.Choose(new GenerationViewRequest(
      bounds, limit, door, LensOf(camera), () => ObstaclesOf(world, map, door, limit), position => outside.Contains(position, limit)));
    if (!view.IsFree) Log.Warning("LevelReal: found no place for the camera outside the level's walls and rooms; it may be inside something.");
    MoveCamera(camera, view.Placement, bounds, mode);
  }

  /// <summary>
  /// Lists what the camera may run into or what may hide the door.
  /// </summary>
  /// <param name="world">Drawn world.</param>
  /// <param name="map">Its map.</param>
  /// <param name="door">Door to look at; null for none.</param>
  /// <param name="limit">Height from which on nothing is shown; null for none.</param>
  /// <returns>Boxes of all pieces shown; those of the door are marked with <see cref="GenerationView.DoorOwner"/>.</returns>
  private static List<ViewObstacle> ObstaclesOf(LilWorld world, LilMap map, OutsideDoor? door, int? limit)
  {
    var openings = new OpeningPieceIndex(map, world.Meta.Catalog);
    var obstacles = new List<ViewObstacle>();
    for (int index = 0; index < map.Pieces.Count; index++)
    {
      LilPiece piece = map.Pieces[index];
      if (limit != null && !LevelHeights.IsShown(PieceBase.Of(map, world.Meta.Catalog, piece), limit)) continue;
      int owner = door != null && piece.Source.Kind == EnPieceSource.Opening && piece.Source.Id == door.OpeningId ? GenerationView.DoorOwner : GenerationView.OtherOwner;
      foreach (LevelBox box in PieceBoxes.Of(map, world.Meta.Catalog, openings, index)) obstacles.Add(new ViewObstacle(box, owner));
    }
    return obstacles;
  }

  /// <inheritdoc />
  public BoundingBox? ShownBounds
  {
    get
    {
      if (_world == null || _drawn == null) return null;
      BoundingBox bounds = LevelBounds(_world.Map);
      return bounds == BoundingBox.Empty ? null : bounds;
    }
  }

  /// <inheritdoc />
  public bool FrameCamera(BoundingBox bounds, float? yaw = null, float? pitch = null)
  {
    if (FindCameraFor(bounds) is not { } camera) return false;
    ViewLens lens = LensOf(camera);
    MoveCamera(camera, CameraFraming.Frame(bounds, lens.VerticalFieldOfView, lens.AspectRatio, yaw, pitch), bounds, EnCameraFraming.Always);
    return true;
  }

  /// <summary>
  /// Extent of what is drawn: all piece chunks, or the live areas while there are no pieces.
  /// </summary>
  /// <param name="map">Drawn map.</param>
  /// <returns>Bounds, Stride coordinates; <see cref="BoundingBox.Empty"/> when nothing can be framed.</returns>
  private BoundingBox LevelBounds(LilMap map)
  {
    // Areas are collected only when they are needed (no chunk drawn).
    IReadOnlyList<AreaOverlayItem> areas = _chunkBounds.Count > 0 ? [] : AreaOverlay.Collect(map);
    return FramingBounds.Of(_chunkBounds.Values, areas);
  }

  /// <summary>
  /// Prepares the index of a map's doors and windows, made when the first one is drawn. One draw needs one for all its chunks:
  /// the pieces of a door may lie in several.
  /// </summary>
  /// <param name="world">The world drawn.</param>
  /// <param name="map">Its map.</param>
  /// <returns>The index.</returns>
  private static Lazy<OpeningPieceIndex> IndexOpenings(LilWorld world, LilMap map) => new(() => new OpeningPieceIndex(map, world.Meta.Catalog));

  /// <summary>
  /// Finds the edges of walls that a map draws, for closing the others.
  /// </summary>
  /// <param name="world">The world drawn.</param>
  /// <param name="map">Its map.</param>
  /// <returns>The edges; null when the realizer draws them all anyway.</returns>
  private DrawnEdges? FindEdges(LilWorld world, LilMap map) => _realizer.DrawsWholeWalls ? null : new DrawnEdges(map, world.Meta.Catalog);

  /// <summary>
  /// Spawns the pieces of one chunk group under a new chunk entity (registered for redrawing), layer by layer. No entity is made when
  /// nothing in the group can be drawn. The chunk's bounds are kept for framing.
  /// </summary>
  /// <param name="world">The world drawn.</param>
  /// <param name="map">Its map.</param>
  /// <param name="openings">Index of the map's doors and windows.</param>
  /// <param name="group">The chunk's pieces.</param>
  /// <param name="counts">Counts; grown by what is drawn.</param>
  private void SpawnGroup(LilWorld world, LilMap map, Lazy<OpeningPieceIndex> openings, PieceGroup group, BuildCounts counts)
  {
    foreach (PieceLayer layer in PieceGrouping.Layers(group, index => PieceBase.Of(map, world.Meta.Catalog, map.Pieces[index])))
    {
      var context = new RealizerContext(() => LevelLayerEntity(group, layer.Base), Meshes, Materials, Models, world.Meta.Catalog, openings, LogProblem);
      SpawnLayer(map, layer, context, counts);
      if (!context.HasLayerEntity) continue;
      var chunk = new SpaceChunk(group.SpaceId, group.ChunkKey);
      _chunkBounds[chunk] = _chunkBounds.TryGetValue(chunk, out BoundingBox bounds) ? BoundingBox.Merge(bounds, context.Bounds) : context.Bounds;
    }
  }

  /// <summary>
  /// Spawns the pieces of one layer through the realizer; broken pieces are reported and skipped, an unknown key is a magenta box.
  /// Points of interest are left to the debug overlay. Walls are closed where the height limit can cut them.
  /// </summary>
  /// <param name="map">Its map.</param>
  /// <param name="layer">The layer's pieces.</param>
  /// <param name="context">The layer's context.</param>
  /// <param name="counts">Counts; grown by what is drawn.</param>
  /// <exception cref="InvalidOperationException">The realizer returned an unknown outcome.</exception>
  private void SpawnLayer(LilMap map, PieceLayer layer, RealizerContext context, BuildCounts counts)
  {
    var cuts = new List<LevelRectangle>();
    foreach (int pieceIndex in layer.PieceIndices)
    {
      LilPiece piece = map.Pieces[pieceIndex];
      if (PoiMarkers.IsPoi(map, piece)) continue; // drawn, or reported as broken, by the overlay
      string key = PieceKeys.Resolve(map, piece);

      // A transform Stride cannot use is reported like any other broken piece (known key or not).
      if (!PieceTransformCheck.TryCheck(piece, out string? transformProblem))
      {
        counts.Problems.Add($"piece {pieceIndex} ({key}): {transformProblem}");
        continue;
      }

      int spawnedBefore = context.SpawnedCount;
      PieceRealization result = _realizer.RealizePiece(context, map, pieceIndex, piece, key);
      switch (result.Outcome)
      {
        case EnPieceOutcome.Drawn:
          string kind = result.Kind ?? UnnamedPieceKind;
          counts.DrawnByKind[kind] = counts.DrawnByKind.GetValueOrDefault(kind) + 1;
          if (!context.TryGetAsset(key, out ThmAsset? asset)) break;
          PieceObjects.Hang(context, map, pieceIndex, asset, spawnedBefore);
          CutSurfaces.Collect(map, piece, asset, _edges, cuts);
          break;
        case EnPieceOutcome.Broken:
          counts.Problems.Add($"piece {pieceIndex} ({key}): {result.Problem}");
          break;
        case EnPieceOutcome.Unknown:
          // Unknown key: a magenta box, so it cannot go unnoticed.
          context.SpawnBox(context.LayerEntity, $"{key} (unknown)",
                           UnknownPieceLayout.Layout(map, piece),
                           context.Materials.Get(EnMaterialKind.Standard, LevelRealColors.Error));
          counts.UnknownByKey[key] = counts.UnknownByKey.GetValueOrDefault(key) + 1;
          break;
        default:
          throw new InvalidOperationException($"Unknown piece outcome {result.Outcome}.");
      }
    }

    _realizer.FinishLayer(context);
    if (cuts.Count == 0) return;
    Entity cutEntity = context.SpawnRectangles(context.LayerEntity, "Cut walls", cuts, context.Materials.Get(EnMaterialKind.Standard, LevelRealColors.Cut));
    cutEntity.Get<ModelComponent>().IsShadowCaster = false; // the walls themselves do
  }

  /// <summary>
  /// Creates the entity of one layer of a chunk, under the chunk's entity while it is shown, and registers it.
  /// </summary>
  /// <param name="group">The chunk's pieces.</param>
  /// <param name="baseHeight">Base of the layer.</param>
  /// <returns>Layer entity.</returns>
  private Entity LevelLayerEntity(PieceGroup group, int baseHeight)
  {
    var chunk = new SpaceChunk(group.SpaceId, group.ChunkKey);
    if (!_chunkEntities.TryGetValue(chunk, out Entity? chunkEntity)) chunkEntity = LevelChunkEntity(group);
    var layer = new Entity($"Layer {baseHeight}");
    if (!_layerEntities.TryGetValue(chunk, out List<(int Base, Entity Entity)>? layers)) _layerEntities[chunk] = layers = [];
    layers.Add((baseHeight, layer));
    SetChildAttached(chunkEntity, layer, LevelHeights.IsShown(baseHeight, ShownHeightLimit));
    return layer;
  }

  /// <summary>
  /// Shows the layers and parts of the overlay below the height limit and hides the others.
  /// </summary>
  private void ApplyHeightLimit()
  {
    int? limit = ShownHeightLimit;
    foreach ((SpaceChunk chunk, List<(int Base, Entity Entity)> layers) in _layerEntities)
    {
      foreach ((int baseHeight, Entity layer) in layers) SetChildAttached(_chunkEntities[chunk], layer, LevelHeights.IsShown(baseHeight, limit));
    }
    foreach ((Entity parent, Entity item, int baseHeight) in _overlayItems) SetChildAttached(parent, item, LevelHeights.IsShown(baseHeight, limit));

    OverlayLabel[] labels = [.. _allOverlayLabels.Where(label => LevelHeights.IsShown(label.Base, limit))];
    if (!labels.SequenceEqual(_overlayLabels)) OverlayLabels = labels;
  }

  /// <summary>
  /// Forgets the layers of a chunk, also hidden ones, and frees their instances. Call it after the chunk was taken out of the scene.
  /// </summary>
  /// <param name="chunk">The chunk.</param>
  private void ReleaseLayers(SpaceChunk chunk)
  {
    if (!_layerEntities.Remove(chunk, out List<(int Base, Entity Entity)>? layers)) return;
    foreach ((_, Entity layer) in layers) LevelEntities.ReleaseInstances(layer);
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
    ReleaseLayers(chunk);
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
      ReleaseLayers(chunk);
      _chunkEntities.Remove(chunk);
      _chunkBounds.Remove(chunk);
    }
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
  /// Builds the debug overlay of a map: the boundary wires of every chunk a live space has touched, the reservation
  /// boxes (one translucent self-lit box with edge lines per reservation, at its world box), grouped like the pieces,
  /// the collision boxes with the surfaces and holders, the area wireframes and the markers of points of interest, each part under its own part root;
  /// keeps the area labels. What the height limit can hide is noted; <see cref="ApplyHeightLimit"/> has to follow. Attaches it to the root
  /// only while <see cref="DebugOverlayVisible"/> is true, and each part root to it only while <see cref="DebugOverlayParts"/> shows that part. Does not grow the camera bounds.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <returns>What was drawn.</returns>
  private OverlayCounts BuildOverlay(LilMap map)
  {
    // The overlay of the previous draw goes as a whole (it is attached only while visible).
    _overlayItems.Clear();
    if (_overlayRoot != null)
    {
      _overlayRoot.Transform.Parent = null;
      _overlayRoot = null;
      _overlayChunkBorders = null;
      _overlayReservations = null;
      _overlayCollisions = null;
      _overlayAreas = null;
      _overlayPois = null;
    }

    ReservedBoxesResult reserved = ReservedBoxes.Collect(map);
    IReadOnlyList<OverlayChunk> chunks = OverlayChunkPlan.Collect(map, reserved.Boxes);

    IReadOnlyList<AreaOverlayItem> areas = AreaOverlay.Collect(map);
    _allOverlayLabels = AreaLabelBuilder.Build(areas);

    PoiMarkersResult pois = PoiMarkers.Collect(map);
    CollisionBoxesResult collisions = CollisionBoxes.Collect(map);
    PlacementSpotsResult spots = PlacementSpots.Collect(map);
    string[] problems = [.. reserved.Problems, .. collisions.Problems, .. spots.Problems, .. pois.Problems];

    // The early, areas-only steps have areas but no chunks yet.
    if (chunks.Count == 0 && areas.Count == 0 && collisions.Boxes.Count == 0 && spots.Spots.Count == 0 && pois.Markers.Count == 0)
      return new OverlayCounts(0, 0, 0, 0, 0, 0, problems);

    LevelMeshes meshes = Meshes();
    LevelMaterials materials = Materials();
    Material wireMaterial = materials.Get(EnMaterialKind.Unlit, LevelRealColors.ChunkWire);
    Material fillMaterial = materials.Get(EnMaterialKind.OverlayTranslucent, LevelRealColors.Reservation);
    Material edgeMaterial = materials.Get(EnMaterialKind.Unlit, LevelRealColors.Reservation);
    BoundingBox ignoredBounds = BoundingBox.Empty; // the overlay does not take part in camera framing

    // Part roots are filled while detached; ApplyOverlayParts attaches the shown ones.
    var overlay = new Entity(OverlayEntityName);
    var chunkBorders = new Entity(ChunkBordersEntityName);
    var reservations = new Entity(ReservationsEntityName);
    var collisionBoxes = new Entity(CollisionsEntityName);
    var areaWires = new Entity(AreasEntityName);
    var poiMarkers = new Entity(PoisEntityName);
    foreach (OverlayChunk overlayChunk in chunks)
    {
      LilPoint key = overlayChunk.ChunkKey;
      Entity borderChunk = ChunkEntity(chunkBorders, overlayChunk.SpaceId, key);
      SpawnOverlayMesh(borderChunk, "Bounds", meshes.UnitWireCube, OverlayLayout.ChunkBounds(key), wireMaterial, ref ignoredBounds);
      _overlayItems.Add((SpaceEntity(chunkBorders, overlayChunk.SpaceId), borderChunk, LilSpace.ChunkBox(key).Min.Z));

      if (overlayChunk.Boxes.Count == 0) continue;
      Entity reservedChunk = ChunkEntity(reservations, overlayChunk.SpaceId, key);
      foreach (ReservedBox reservation in overlayChunk.Boxes)
      {
        var boxEntity = new Entity($"Reserved #{reservation.EntityId}: {reservation.Key}");
        LevelBox box = OverlayLayout.ReservedBox(reservation.Min, reservation.Max);
        SpawnOverlayMesh(boxEntity, "Fill", meshes.UnitCube, box, fillMaterial, ref ignoredBounds);
        SpawnOverlayMesh(boxEntity, "Edges", meshes.UnitWireCube, box, edgeMaterial, ref ignoredBounds);
        AddOverlayItem(reservedChunk, boxEntity, reservation.FirstCell.Z);
      }
    }

    SpawnCollisionBoxes(map, collisionBoxes, collisions.Boxes, meshes, materials);
    SpawnPlacementSpots(map, collisionBoxes, spots.Spots, meshes, materials);
    SpawnAreaWireframes(areaWires, areas, meshes, materials);
    SpawnPoiMarkers(map, poiMarkers, pois.Markers, meshes, materials);

    _overlayRoot = overlay;
    _overlayChunkBorders = chunkBorders;
    _overlayReservations = reservations;
    _overlayCollisions = collisionBoxes;
    _overlayAreas = areaWires;
    _overlayPois = poiMarkers;
    ApplyOverlayParts();
    if (_debugOverlayVisible) Root().AddChild(overlay);
    return new OverlayCounts(chunks.Count, reserved.Boxes.Count, collisions.Boxes.Count, spots.Spots.Count, areas.Count, pois.Markers.Count, problems);
  }

  /// <summary>
  /// Spawns the collision boxes under <c>Space {id}</c> of the collisions part root: an outline for a solid one, a translucent box with
  /// edge lines for one that is kept clear.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="collisionsRoot">Collisions part root of the overlay.</param>
  /// <param name="boxes">Boxes from <see cref="CollisionBoxes.Collect"/>.</param>
  /// <param name="meshes">Shared meshes.</param>
  /// <param name="materials">Material cache.</param>
  private void SpawnCollisionBoxes(LilMap map, Entity collisionsRoot, IReadOnlyList<CollisionBox> boxes, LevelMeshes meshes, LevelMaterials materials)
  {
    if (boxes.Count == 0) return;
    BoundingBox ignoredBounds = BoundingBox.Empty; // the overlay does not take part in camera framing
    Material solidEdges = materials.Get(EnMaterialKind.Unlit, LevelRealColors.SolidCollision);
    Material clearEdges = materials.Get(EnMaterialKind.Unlit, LevelRealColors.ClearCollision);
    Material clearFill = materials.Get(EnMaterialKind.OverlayTranslucent, LevelRealColors.ClearCollision);
    foreach (CollisionBox collision in boxes)
    {
      var entity = new Entity($"{(collision.Clear ? "Clear" : "Solid")} #{collision.EntityId}: {collision.Key}");
      if (collision.Clear) SpawnOverlayMesh(entity, "Fill", meshes.UnitCube, collision.Box, clearFill, ref ignoredBounds);
      SpawnOverlayMesh(entity, "Edges", meshes.UnitWireCube, collision.Box, collision.Clear ? clearEdges : solidEdges, ref ignoredBounds);
      AddOverlayItem(SpaceEntity(collisionsRoot, collision.SpaceId), entity, BaseOfEntity(map, collision.EntityId));
    }
  }

  /// <summary>
  /// Spawns the surfaces and holders of entities under <c>Space {id}</c> of the collisions part root: a translucent rectangle with edge
  /// lines for each.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="collisionsRoot">Collisions part root of the overlay.</param>
  /// <param name="spots">Places from <see cref="PlacementSpots.Collect"/>.</param>
  /// <param name="meshes">Shared meshes.</param>
  /// <param name="materials">Material cache.</param>
  private void SpawnPlacementSpots(LilMap map, Entity collisionsRoot, IReadOnlyList<PlacementSpot> spots, LevelMeshes meshes, LevelMaterials materials)
  {
    if (spots.Count == 0) return;
    BoundingBox ignoredBounds = BoundingBox.Empty; // the overlay does not take part in camera framing
    Material edges = materials.Get(EnMaterialKind.Unlit, LevelRealColors.PlacementSpot);
    Material fill = materials.Get(EnMaterialKind.OverlayTranslucent, LevelRealColors.PlacementSpot);
    foreach (PlacementSpot spot in spots)
    {
      var entity = new Entity($"{(spot.Holder ? "Holder" : "Surface")} #{spot.EntityId}: {spot.Key}");
      SpawnOverlayMesh(entity, "Fill", meshes.UnitCube, spot.Box, fill, ref ignoredBounds);
      SpawnOverlayMesh(entity, "Edges", meshes.UnitWireCube, spot.Box, edges, ref ignoredBounds);
      AddOverlayItem(SpaceEntity(collisionsRoot, spot.SpaceId), entity, BaseOfEntity(map, spot.EntityId));
    }
  }

  /// <summary>
  /// Spawns the wireframe of every live area under <c>Space {id}</c> of the areas part root: 12 thick unlit bars
  /// around the area box, grown by its rank, colored by depth.
  /// </summary>
  /// <param name="areasRoot">Areas part root of the overlay.</param>
  /// <param name="areas">Live areas from <see cref="AreaOverlay.Collect"/>.</param>
  /// <param name="meshes">Shared meshes.</param>
  /// <param name="materials">Material cache.</param>
  private void SpawnAreaWireframes(Entity areasRoot, IReadOnlyList<AreaOverlayItem> areas, LevelMeshes meshes, LevelMaterials materials)
  {
    BoundingBox ignoredBounds = BoundingBox.Empty; // the overlay does not take part in camera framing
    foreach (AreaOverlayItem area in areas)
    {
      Entity spaceAreas = SpaceEntity(areasRoot, area.SpaceId);
      Material material = materials.Get(EnMaterialKind.Unlit, LevelRealColors.AreaColor(area.Depth));
      var areaEntity = new Entity($"Area {area.AreaId} ({area.LabelText})");
      IReadOnlyList<LevelBox> bars = AreaOverlayLayout.Bars(area.Bounds, AreaOverlayLayout.Grow(area.Rank));
      for (int index = 0; index < bars.Count; index++)
      {
        SpawnOverlayMesh(areaEntity, $"Bar {index}", meshes.UnitCube, bars[index], material, ref ignoredBounds);
      }
      AddOverlayItem(spaceAreas, areaEntity, area.Bounds.Min.Z);
    }
  }

  /// <summary>
  /// Spawns the marker of every point of interest under <c>Space {id}</c> of the POIs part root: so far the capsule and
  /// arrow of a player spawn point.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="poisRoot">POIs part root of the overlay.</param>
  /// <param name="markers">Markers from <see cref="PoiMarkers.Collect"/>.</param>
  /// <param name="meshes">Shared meshes.</param>
  /// <param name="materials">Material cache.</param>
  private void SpawnPoiMarkers(LilMap map, Entity poisRoot, IReadOnlyList<PoiMarker> markers, LevelMeshes meshes, LevelMaterials materials)
  {
    if (markers.Count == 0) return;
    BoundingBox ignoredBounds = BoundingBox.Empty; // the overlay does not take part in camera framing
    Material material = materials.Get(EnMaterialKind.Standard, LevelRealColors.PlayerSpawn);
    foreach (PoiMarker marker in markers)
    {
      var entity = new Entity($"{marker.Key} #{marker.EntityId}");
      SpawnOverlayMesh(entity, "Capsule", meshes.UnitCapsule, marker.Parts.Capsule, material, ref ignoredBounds);
      SpawnOverlayMesh(entity, "Arrow shaft", meshes.UnitCylinder, marker.Parts.ArrowShaft, material, ref ignoredBounds);
      SpawnOverlayMesh(entity, "Arrow head", meshes.UnitCone, marker.Parts.ArrowHead, material, ref ignoredBounds);
      AddOverlayItem(SpaceEntity(poisRoot, marker.SpaceId), entity, BaseOfEntity(map, marker.EntityId));
    }
  }

  /// <summary>
  /// Adds an entity to the overlay and notes it for the height limit.
  /// </summary>
  /// <param name="parent">Its parent.</param>
  /// <param name="item">The entity.</param>
  /// <param name="baseHeight">Its base.</param>
  private void AddOverlayItem(Entity parent, Entity item, int baseHeight)
  {
    parent.AddChild(item);
    _overlayItems.Add((parent, item, baseHeight));
  }

  /// <summary>Gets the base of a map entity that the overlay marks, by its id.</summary>
  private static int BaseOfEntity(LilMap map, int id) => PieceBase.OfEntity(map, map.Entities[id - 1]);

  /// <summary>
  /// Attaches each part root of the current overlay to it while <see cref="DebugOverlayParts"/> shows that part, and
  /// detaches it otherwise. Does nothing before the first overlay is built.
  /// </summary>
  private void ApplyOverlayParts()
  {
    if (_overlayRoot == null) return;
    SetChildAttached(_overlayRoot, _overlayChunkBorders, _debugOverlayParts.ChunkBorders);
    SetChildAttached(_overlayRoot, _overlayReservations, _debugOverlayParts.Reservations);
    SetChildAttached(_overlayRoot, _overlayCollisions, _debugOverlayParts.Collisions);
    SetChildAttached(_overlayRoot, _overlayAreas, _debugOverlayParts.Areas);
    SetChildAttached(_overlayRoot, _overlayPois, _debugOverlayParts.Pois);
  }

  /// <summary>
  /// Makes an entity a child of a parent, or takes it away from that parent; nothing happens when it already is as
  /// asked.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="child">Child entity; null does nothing.</param>
  /// <param name="attached">Whether the child should be attached.</param>
  private static void SetChildAttached(Entity parent, Entity? child, bool attached)
  {
    if (child == null) return;
    bool isChild = child.Transform.Parent == parent.Transform;
    if (attached && !isChild) parent.AddChild(child);
    else if (!attached && isChild) parent.RemoveChild(child);
  }

  /// <summary>
  /// Spawns one overlay mesh (a shared unit model, centered on its origin): no shadows.
  /// </summary>
  /// <param name="parent">Parent entity.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="mesh">Shared unit model.</param>
  /// <param name="box">Placement, Stride coordinates.</param>
  /// <param name="material">Material of this entity.</param>
  /// <param name="bounds">Throw-away bounds (the overlay is not framed).</param>
  private static void SpawnOverlayMesh(Entity parent, string name, Model mesh, LevelBox box, Material material, ref BoundingBox bounds)
  {
    Entity entity = LevelEntities.SpawnMesh(parent, name, mesh, LevelEntities.UnitHalfExtent, box, material, ref bounds);
    entity.Get<ModelComponent>().IsShadowCaster = false;
  }

  /// <summary>
  /// Finds the scene's main camera.
  /// </summary>
  /// <returns>Camera; null when there is none. It may have no entity.</returns>
  private CameraComponent? FindCamera()
  {
    GraphicsCompositor? compositor = Require<SceneSystem>().GraphicsCompositor;
    return compositor?.Cameras.Count > 0 ? compositor.Cameras[0].Camera : null;
  }

  /// <summary>
  /// Finds the scene's main camera, and checks that it can be moved to a view of the given bounds. Logs why not.
  /// </summary>
  /// <param name="bounds">Bounds to show, Stride coordinates.</param>
  /// <returns>Camera, with an entity; null when there is none, or its picture or the bounds are not usable.</returns>
  private CameraComponent? FindCameraFor(BoundingBox bounds)
  {
    CameraComponent? camera = FindCamera();
    if (camera?.Entity == null)
    {
      Log.Warning("LevelReal: no camera in the compositor's first slot; the view was not framed.");
      return null;
    }

    // A minimized window can report no usable aspect ratio; corrupt data can give non-finite bounds. Skip framing
    // rather than throw out of the redraw.
    float aspectRatio = camera.ActuallyUsedAspectRatio;
    if (!(float.IsFinite(aspectRatio) && aspectRatio > 0.0f))
    {
      Log.Warning($"LevelReal: camera aspect ratio {aspectRatio} is not usable; the view was not framed.");
      return null;
    }
    if (!(float.IsFinite(bounds.Minimum.X) && float.IsFinite(bounds.Minimum.Y) && float.IsFinite(bounds.Minimum.Z)
          && float.IsFinite(bounds.Maximum.X) && float.IsFinite(bounds.Maximum.Y) && float.IsFinite(bounds.Maximum.Z)))
    {
      Log.Warning($"LevelReal: level bounds {bounds} are not finite; the view was not framed.");
      return null;
    }
    return camera;
  }

  /// <summary>Tells what a camera takes in. Stride gives its field of view in degrees.</summary>
  private static ViewLens LensOf(CameraComponent camera) =>
    new(MathUtil.DegreesToRadians(camera.VerticalFieldOfView), camera.ActuallyUsedAspectRatio, camera.NearClipPlane);

  /// <summary>
  /// Moves a camera.
  /// </summary>
  /// <param name="camera">Camera, with an entity.</param>
  /// <param name="placement">Where to.</param>
  /// <param name="bounds">Bounds it shows, Stride coordinates.</param>
  /// <param name="mode">Whether to move always, or only when the view zooms out.</param>
  private void MoveCamera(CameraComponent camera, CameraPlacement placement, BoundingBox bounds, EnCameraFraming mode)
  {
    if (mode == EnCameraFraming.ZoomOutOnly
        && !CameraFraming.IsFarther(camera.Entity.Transform.Position, placement, bounds.Center))
      return; // the camera already sees it from farther away

    if (camera.FarClipPlane < placement.RequiredFarPlane)
    {
      Log.Warning($"LevelReal: the level reaches {placement.RequiredFarPlane:0} m from the framed camera, beyond its far "
        + $"clip plane ({camera.FarClipPlane:0} m); the far side is clipped. Raise the camera's Far plane in Game Studio.");
    }

    camera.Entity.Transform.Position = placement.Position;
    camera.Entity.Transform.Rotation = placement.Rotation;
  }

  #endregion

  #region Logging

  /// <summary>
  /// Logs one summary line per draw, plus the first few broken pieces.
  /// </summary>
  /// <param name="kind">What kind of draw it was.</param>
  /// <param name="counts">Pieces drawn, by kind, with unknown keys and broken pieces.</param>
  /// <param name="overlay">What went into the debug overlay.</param>
  private void LogBuild(string kind, BuildCounts counts, OverlayCounts overlay)
  {
    string drawn = ResolveDrawnCount(counts);
    string unknown = ResolveUnknown(counts);
    List<string> problems = counts.Problems;

    string logMsg = $"LevelReal: {kind} ({_chunkEntities.Count} chunks shown, realizer: {_realizer.Name});"
             + $"\ndrew {drawn};";
    if (unknown != "none" || problems.Count > 0) logMsg += $"\nunknown keys: {unknown}; broken: {problems.Count};";
    logMsg += $"\noverlay: {overlay.Chunks} chunk(s), {overlay.Reservations} reservation(s), "
             + $"{overlay.Collisions} collision box(es), {overlay.Spots} surface(s) and holder(s), {overlay.Areas} area(s), {overlay.Pois} POI(s)";
    if (overlay.Problems.Count > 0) logMsg += $", {overlay.Problems.Count} broken";
    logMsg += ".";

    Log.Info(logMsg);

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
  /// Describes the pieces with unknown keys for the log.
  /// </summary>
  /// <param name="counts">Pieces drawn, by kind, with unknown keys and broken pieces.</param>
  /// <returns>Keys and how often each was drawn; "none" without any.</returns>
  private static string ResolveUnknown(BuildCounts counts)
  {
    SortedDictionary<string, int> unknownByKey = counts.UnknownByKey;
    return unknownByKey.Count == 0
      ? "none"
      : string.Join(", ", unknownByKey.Select(entry => $"{entry.Key} = {entry.Value}"));
  }

  /// <summary>
  /// Describes the drawn pieces for the log.
  /// </summary>
  /// <param name="counts">Pieces drawn, by kind, with unknown keys and broken pieces.</param>
  /// <returns>Number of pieces, in total and by kind; "nothing" without any.</returns>
  private static string ResolveDrawnCount(BuildCounts counts)
  {
    int drawnCount = counts.DrawnByKind.Values.Sum();
    return drawnCount == 0
      ? "nothing"
      : $"{drawnCount} piece(s) ({string.Join(", ", counts.DrawnByKind.Select(entry => $"{entry.Key} = {entry.Value}"))})";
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
    return _materials ??= new LevelMaterials(Device(), Require<ContentManager>(), LogProblem, WearMaterials());
  }

  /// <summary>
  /// Gets what damages the materials, creating it on first use.
  /// </summary>
  /// <returns>The materials that can be damaged.</returns>
  /// <exception cref="InvalidOperationException">The graphics device does not exist yet.</exception>
  private WearMaterials WearMaterials() => _wearMaterials ??= new WearMaterials(Device(), Require<ContentManager>(), LogProblem);

  /// <summary>
  /// Gets the graphics device.
  /// </summary>
  /// <returns>Graphics device.</returns>
  /// <exception cref="InvalidOperationException">It does not exist yet.</exception>
  private GraphicsDevice Device() =>
    Require<IGraphicsDeviceService>().GraphicsDevice ?? throw new InvalidOperationException("LevelReal: the graphics device does not exist yet.");

  /// <summary>
  /// Gets the models and materials that are assets, creating their cache on first use.
  /// </summary>
  /// <returns>Models and materials.</returns>
  private LevelModels Models() => _models ??= new LevelModels(Require<ContentManager>(), WearMaterials());

  /// <summary>Logs a problem that doesn't keep the level from being drawn.</summary>
  /// <param name="problem">What is wrong.</param>
  private void LogProblem(string problem) => Log.Warning($"LevelReal: {problem}");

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
