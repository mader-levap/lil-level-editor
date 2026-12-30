using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using Stride.Rendering.Compositing;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// Headless tests for switching <see cref="LevelRealService.SelectedRealizer"/>, with realizers that spawn entities, a
/// group and a light without a graphics device. The real realizers need one, so they are only checked in the app.
/// </summary>
public sealed class LevelRealServiceSwitchTests : IDisposable
{
  /// <summary>
  /// Realizer that draws every piece as an entity, gives every chunk an instanced group and the level a light. Like the
  /// real ones, it holds on to its light until the level is cleared.
  /// </summary>
  /// <param name="name">Its name, part of the name of every entity it makes.</param>
  private sealed class FakeRealizer(string name) : ILevelRealizer
  {
    /// <summary>Its light; null when the level is empty.</summary>
    private Entity? _light;

    /// <summary>Instances of all groups made so far.</summary>
    public List<FakeInstances> Groups { get; } = [];

    /// <summary>Whether it still holds on to a light.</summary>
    public bool HasLight => _light != null;

    /// <summary>Catalogs its chunks were drawn with, in order.</summary>
    public List<ThmCatalog?> Catalogs { get; } = [];

    /// <summary>How many draws it finished.</summary>
    public int DrawCount { get; private set; }

    /// <inheritdoc />
    public string Name => name;

    /// <summary>The only catalog whose levels it draws; null for all.</summary>
    public string? OnlyCatalog { get; set; }

    /// <inheritdoc />
    public bool DrawsWholeWalls => false;

    /// <inheritdoc />
    public bool Draws(string catalogId) => OnlyCatalog == null || OnlyCatalog == catalogId;

    /// <inheritdoc />
    public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
    {
      // A model without buffers stands in for a shared mesh, so the chunk gets bounds.
      var model = new Model();
      model.Meshes.Add(new Mesh { MaterialIndex = 0 });
      model.Materials.Add(new MaterialInstance());
      var box = new LevelBox(LevelCoordinates.ToStridePosition(piece.Position), Quaternion.Identity, Vector3.One);
      context.SpawnMesh(context.LayerEntity, $"{name} piece {pieceIndex}", model, LevelEntities.UnitHalfExtent, box, new Material());
      return PieceRealization.Drawn("test");
    }

    /// <inheritdoc />
    public void FinishLayer(RealizerContext context)
    {
      Catalogs.Add(context.Catalog);
      var instances = new FakeInstances();
      Groups.Add(instances);
      context.LayerEntity.AddChild(new Entity($"{name} group") { new InstancingComponent { Type = instances } });
    }

    /// <inheritdoc />
    public void FinishDraw(Entity? root, bool hasPieces)
    {
      DrawCount++;
      if (_light != null || root == null || !hasPieces) return;
      _light = new Entity($"{name} light");
      root.AddChild(_light);
    }

    /// <inheritdoc />
    public void Clear() => _light = null;
  }

  /// <summary>Catalogs that the worlds are made from.</summary>
  private static readonly ThmCatalog FirstCatalog = TestCatalogs.WithId(FakeCatalogLibrary.First), SecondCatalog = TestCatalogs.WithId(FakeCatalogLibrary.Second);

  /// <summary>First realizer, so the default.</summary>
  private readonly FakeRealizer _advanced = new("advanced");

  /// <summary>Second realizer.</summary>
  private readonly FakeRealizer _simple = new("simple");

  /// <summary>Third realizer.</summary>
  private readonly FakeRealizer _other = new("other");

  /// <summary>
  /// Writes down what the level's service tells about the sky's light.
  /// </summary>
  private sealed class FakeSkyLight : ISkyLightService
  {
    /// <summary>Maps shown, in order; null for each time it was cleared.</summary>
    public List<LilMap?> Shown { get; } = [];

    /// <summary>How often it was updated.</summary>
    public int UpdateCount { get; private set; }

    /// <inheritdoc />
    public void Show(LilMap map) => Shown.Add(map);

    /// <inheritdoc />
    public void Clear() => Shown.Add(null);

    /// <inheritdoc />
    public void Update() => UpdateCount++;
  }

  /// <summary>Light of the sky.</summary>
  private readonly FakeSkyLight _skyLight = new();

  /// <summary>Scripted generation.</summary>
  private readonly FakeLevelGenService _levelGen = new();

  /// <summary>Scene the level goes into.</summary>
  private readonly Scene _scene = new();

  /// <summary>Main camera, with a fixed aspect ratio.</summary>
  private readonly CameraComponent _camera = new() { UseCustomAspectRatio = true, AspectRatio = 1.5f };

  /// <summary>Service under test.</summary>
  private readonly LevelRealService _service;

  /// <summary>Creates the service over the fakes.</summary>
  public LevelRealServiceSwitchTests()
  {
    var registry = new ServiceRegistry();
    registry.AddService<ILevelGenService>(_levelGen);
    registry.AddService<ISkyLightService>(_skyLight);
    var compositor = new GraphicsCompositor();
    // While running, the engine puts the camera into its slot; there is no public way.
    var slot = new SceneCameraSlot();
    typeof(SceneCameraSlot).GetProperty(nameof(SceneCameraSlot.Camera))!.SetValue(slot, _camera);
    compositor.Cameras.Add(slot);
    _ = new Entity("Camera") { _camera };
    _camera.Update();
    registry.AddService(new SceneSystem(registry)
    {
      SceneInstance = new SceneInstance(registry, _scene), GraphicsCompositor = compositor,
    });
    _service = new LevelRealService(registry, [_advanced, _simple, _other]);
  }

  /// <inheritdoc />
  public void Dispose() => _service.Dispose();

  /// <summary>
  /// Makes a world with one piece per given X, chunks being 16 m wide. Its space is marked as removed: the debug overlay
  /// then draws nothing, so no graphics device is needed.
  /// </summary>
  /// <param name="runId">Id of its run.</param>
  /// <param name="xs">Cells of the pieces.</param>
  /// <returns>The world, made from the catalog that is picked at first.</returns>
  private static LilWorld World(long runId, params int[] xs)
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int space = editor.AddSpace();
    foreach (int x in xs)
    {
      editor.AddPiece(new LilPieceSpec
      {
        Key = "test", SpaceId = space, Position = new System.Numerics.Vector3(x + 0.5f, 0.5f, 0.5f),
        Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(x, 0, 0)), null, 0),
      });
    }
    map.Spaces[0].Removed = true;
    return new LilWorld { Map = map, RunId = runId, Meta = { Catalog = FirstCatalog } };
  }

  /// <summary>
  /// Makes a world with one piece from the second catalog.
  /// </summary>
  /// <param name="runId">Id of its run.</param>
  /// <returns>The world.</returns>
  private static LilWorld SecondWorld(long runId)
  {
    LilWorld world = World(runId, 0);
    world.Meta.Catalog = SecondCatalog;
    return world;
  }

  /// <summary>
  /// Publishes a world of a new run.
  /// </summary>
  /// <param name="world">The world.</param>
  private void PublishNew(LilWorld world)
  {
    _levelGen.CommandVersion++;
    Publish(world);
  }

  /// <summary>
  /// Publishes a world, as the end of a run or step does, and lets the service draw it.
  /// </summary>
  /// <param name="world">The world.</param>
  private void Publish(LilWorld world)
  {
    _levelGen.CurrentWorld = world;
    _levelGen.SetResult(EnGenResult.Finished);
    _service.Sync();
  }

  /// <summary>
  /// Lists all entities of the scene, indented by depth, in order.
  /// </summary>
  /// <returns>One line per entity.</returns>
  private List<string> Tree()
  {
    var lines = new List<string>();
    foreach (Entity entity in _scene.Entities) Add(entity, 0);
    return lines;

    void Add(Entity entity, int depth)
    {
      lines.Add(new string(' ', depth) + entity.Name);
      foreach (TransformComponent child in entity.Transform.Children) Add(child.Entity, depth + 1);
    }
  }

  /// <summary>
  /// A new service offers its realizers in the order given and uses the first one, and only that one.
  /// </summary>
  [Fact]
  public void NewService_UsesFirstRealizer()
  {
    // Act
    Publish(World(1, 0));

    // Assert: All names in order; only the first realizer draws.
    Assert.Equal(["advanced", "simple", "other"], _service.RealizerNames);
    Assert.Equal("advanced", _service.SelectedRealizer);
    Assert.Equal(1, _advanced.DrawCount);
    Assert.Equal(0, _simple.DrawCount);
    Assert.Equal(0, _other.DrawCount);
  }

  /// <summary>
  /// The sky's light is calculated for every level that is drawn, taken over every frame, and forgotten with the level.
  /// </summary>
  [Fact]
  public void SkyLight_FollowsLevel()
  {
    // Act + Assert: A new level.
    LilWorld world = World(1, 0);
    PublishNew(world);
    Assert.Same(world.Map, _skyLight.Shown[^1]);

    // Act + Assert: A frame without changes only takes over what is done.
    (int shown, int updates) = (_skyLight.Shown.Count, _skyLight.UpdateCount);
    _service.Sync();
    Assert.Equal((shown, updates + 1), (_skyLight.Shown.Count, _skyLight.UpdateCount));

    // Act + Assert: The level is gone.
    _service.Clear();
    Assert.Null(_skyLight.Shown[^1]);
  }

  /// <summary>
  /// Switching draws the same pieces with the other realizer and leaves nothing of the first one; switching back gives the
  /// same entities as before. No group is freed twice or forgotten.
  /// </summary>
  [Fact]
  public void Switch_ThereAndBack_SameLevelNothingLeft()
  {
    // Arrange: Pieces in two chunks.
    Publish(World(1, 0, 1, 20));
    List<string> before = Tree();

    // Act
    _service.SelectedRealizer = "simple";
    List<string> switched = Tree();

    // Assert: The other realizer's entities at the same places, light included.
    Assert.Equal("simple", _service.SelectedRealizer);
    Assert.Equal(before.Select(line => line.Replace("advanced", "simple")), switched);
    Assert.Contains(" simple light", switched);
    Assert.False(_advanced.HasLight, "The realizer that is no longer used must let go of its light.");
    Assert.Equal([1, 1], _advanced.Groups.Select(group => group.DisposeCount));
    Assert.Equal([0, 0], _simple.Groups.Select(group => group.DisposeCount));

    // Act: Back.
    _service.SelectedRealizer = "advanced";

    // Assert: As at the start; nothing freed twice.
    Assert.Equal("advanced", _service.SelectedRealizer);
    Assert.Equal(before, Tree());
    Assert.Equal([1, 1, 0, 0], _advanced.Groups.Select(group => group.DisposeCount));
    Assert.Equal([1, 1], _simple.Groups.Select(group => group.DisposeCount));
  }

  /// <summary>
  /// Every realizer can follow every other one: the level is always drawn by the selected one alone.
  /// </summary>
  [Fact]
  public void Switch_ThroughAll_OnlySelectedDraws()
  {
    // Arrange
    Publish(World(1, 0));

    foreach (string name in (string[])["other", "simple", "other", "advanced"])
    {
      // Act
      _service.SelectedRealizer = name;

      // Assert: The space and chunk entities have no realizer's name.
      Assert.Equal(name, _service.SelectedRealizer);
      List<string> tree = Tree();
      Assert.Contains($"    {name} piece 0", tree);
      Assert.All(_service.RealizerNames.Where(other => other != name),
                 other => Assert.DoesNotContain(tree, line => line.Contains(other)));
    }
  }

  /// <summary>
  /// Realizers get the catalog of the world they draw, not that of new runs, also after a switch.
  /// </summary>
  [Fact]
  public void Draw_GivesCatalogOfTheWorld()
  {
    // Arrange: A world with its own catalog, as an imported one has.
    LilWorld world = World(1, 0);
    world.Meta.Catalog = TestCatalogs.WithExtraMaterial();

    // Act: Drawn, drawn again by another realizer, then replaced by a world with another catalog of the same id.
    Publish(world);
    _service.SelectedRealizer = "simple";
    LilWorld next = World(2, 0);
    _service.Rebuild(next);

    // Assert
    Assert.Same(world.Meta.Catalog, Assert.Single(_advanced.Catalogs));
    Assert.Equal(2, _simple.Catalogs.Count);
    Assert.Same(world.Meta.Catalog, _simple.Catalogs[0]);
    Assert.Same(next.Meta.Catalog, _simple.Catalogs[1]);
  }

  /// <summary>
  /// A name that no realizer has is refused; the realizer in use and the level stay.
  /// </summary>
  /// <param name="name">The name.</param>
  [Theory]
  [InlineData("gone")]
  [InlineData("")]
  [InlineData(null)]
  public void SetUnknownName_ThrowsAndKeepsRealizer(string? name)
  {
    // Arrange: Not the default one, so falling back to that would show.
    Publish(World(1, 0));
    _service.SelectedRealizer = "simple";
    List<string> before = Tree();

    // Act + Assert: Refused, and nothing changes (null! on purpose: the guard is what is tested).
    Assert.ThrowsAny<ArgumentException>(() => _service.SelectedRealizer = name!);
    Assert.Equal("simple", _service.SelectedRealizer);
    Assert.Equal(before, Tree());
    Assert.Equal(1, _simple.DrawCount);
  }

  /// <summary>
  /// Setting the value it already has draws nothing.
  /// </summary>
  [Fact]
  public void SetSameValue_DrawsNothing()
  {
    // Arrange
    Publish(World(1, 0));

    // Act
    _service.SelectedRealizer = "advanced";

    // Assert: No second draw, and its group stays in use.
    Assert.Equal(1, _advanced.DrawCount);
    Assert.Equal(0, Assert.Single(_advanced.Groups).DisposeCount);
  }

  /// <summary>
  /// With nothing shown, whether never or no longer, switching draws nothing; the next world gets the new realizer.
  /// </summary>
  /// <param name="wasDrawn">Whether a level was shown and cleared before.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Switch_NothingShown_HoldsForNextWorld(bool wasDrawn)
  {
    // Arrange
    if (wasDrawn)
    {
      Publish(World(1, 0));
      _service.Clear();
    }

    // Act
    _service.SelectedRealizer = "simple";

    // Assert: Nothing drawn.
    Assert.Equal(0, _simple.DrawCount);
    Assert.DoesNotContain(Tree(), line => line.Contains("simple"));

    // Act: The next world.
    _levelGen.CommandVersion++;
    Publish(World(2, 0));

    // Assert: Drawn once, by the new realizer.
    Assert.Equal(1, _simple.DrawCount);
    Assert.Contains("    simple piece 0", Tree());
  }

  /// <summary>
  /// While a step is running, generation has no world, but the level stays. Switching then draws what is shown, and the
  /// step's world is still drawn afterward.
  /// </summary>
  [Fact]
  public void Switch_WhileStepping_RedrawsShownLevel()
  {
    // Arrange: A level shown, and a step under way.
    Publish(World(1, 0));
    _levelGen.CurrentWorld = null;
    _levelGen.CommandVersion++;
    _levelGen.SetResult(EnGenResult.Running);
    _service.Sync();

    // Act
    _service.SelectedRealizer = "simple";

    // Assert: The shown level, drawn by the new realizer only.
    Assert.Contains("    simple piece 0", Tree());
    Assert.DoesNotContain(Tree(), line => line.Contains("advanced"));

    // Act: The step ends with one more piece.
    LilWorld next = World(1, 0, 20);
    next.Map!.RealizedRevision++;
    Publish(next);

    // Assert: The new state is handled, by the new realizer.
    Assert.True(_service.IsInSync);
    Assert.Equal(2, _simple.DrawCount);
    Assert.Equal(1, _advanced.DrawCount);
  }

  /// <summary>
  /// Switching never moves the camera. A framing asked for by a run that is still going waits for that run's world.
  /// </summary>
  [Fact]
  public void Switch_FramingPending_CameraWaitsForRun()
  {
    // Arrange: A level shown, and a paused run resumed by Start, which asks for framing.
    Publish(World(1, 0));
    _levelGen.CurrentWorld = null;
    _levelGen.CommandVersion++;
    _levelGen.SetResult(EnGenResult.Running);
    _service.RequestFraming(EnCameraFraming.Always);
    _service.Sync();
    Vector3 place = _camera.Entity.Transform.Position;

    // Act
    _service.SelectedRealizer = "simple";

    // Assert: Not moved.
    Assert.Equal(place, _camera.Entity.Transform.Position);

    // Act: The run ends.
    Publish(World(1, 0));

    // Assert: Framed now.
    Assert.NotEqual(place, _camera.Entity.Transform.Position);
  }

  #region Catalogs

  /// <summary>
  /// A level of another catalog is drawn by a realizer that can, and only those can be chosen then. The next level of the first catalog
  /// is drawn as before. Nothing is left of the other realizer's level.
  /// </summary>
  [Fact]
  public void OtherCatalog_SwitchesRealizerAndBack()
  {
    // Arrange
    _advanced.OnlyCatalog = FakeCatalogLibrary.First;
    Publish(World(1, 0));
    List<string> before = Tree();

    // Act
    PublishNew(SecondWorld(2));

    // Assert
    Assert.Equal(FakeCatalogLibrary.Second, _service.CatalogId);
    Assert.Equal(["simple", "other"], _service.RealizerNames);
    Assert.Equal("simple", _service.SelectedRealizer);
    Assert.Contains("    simple piece 0", Tree());
    Assert.DoesNotContain(Tree(), line => line.Contains("advanced"));
    Assert.False(_advanced.HasLight, "The realizer that is no longer used must let go of its light.");
    Assert.Equal(1, Assert.Single(_advanced.Groups).DisposeCount);

    // Act + Assert: Back.
    PublishNew(World(3, 0));
    Assert.Equal("advanced", _service.SelectedRealizer);
    Assert.Equal(before, Tree());
  }

  /// <summary>
  /// The choice belongs to the catalog of the level shown, whatever is picked for new levels.
  /// </summary>
  [Fact]
  public void Choice_RememberedPerCatalog()
  {
    // Arrange + Act: One choice for each catalog.
    Publish(World(1, 0));
    _service.SelectedRealizer = "simple";
    PublishNew(SecondWorld(2));
    Assert.Equal("advanced", _service.SelectedRealizer);
    _service.SelectedRealizer = "other";

    // Assert: Both are kept.
    PublishNew(World(3, 0));
    Assert.Equal("simple", _service.SelectedRealizer);
    PublishNew(SecondWorld(4));
    Assert.Equal("other", _service.SelectedRealizer);
    Assert.Contains("    other piece 0", Tree());
    Assert.Equal(new Dictionary<string, string> { [FakeCatalogLibrary.First] = "simple", [FakeCatalogLibrary.Second] = "other" },
                 _service.RealizerChoices);
  }

  /// <summary>
  /// A realizer that can't draw the level is refused, and nothing changes.
  /// </summary>
  [Fact]
  public void SetRealizerThatDoesNotFit_ThrowsAndKeepsRealizer()
  {
    // Arrange
    _advanced.OnlyCatalog = FakeCatalogLibrary.First;
    Publish(SecondWorld(1));
    List<string> before = Tree();

    // Act + Assert
    Assert.Throws<ArgumentException>(() => _service.SelectedRealizer = "advanced");
    Assert.Equal("simple", _service.SelectedRealizer);
    Assert.Empty(_service.RealizerChoices);
    Assert.Equal(before, Tree());
  }

  /// <summary>
  /// Without a level, the catalog picked for new ones counts.
  /// </summary>
  [Fact]
  public void NoLevel_PickedCatalogCounts()
  {
    // Arrange
    _advanced.OnlyCatalog = FakeCatalogLibrary.First;
    Assert.Equal("advanced", _service.SelectedRealizer);

    // Act
    _levelGen.Catalogs.Select(FakeCatalogLibrary.Second);

    // Assert
    Assert.Equal(FakeCatalogLibrary.Second, _service.CatalogId);
    Assert.Equal(["simple", "other"], _service.RealizerNames);
    Assert.Equal("simple", _service.SelectedRealizer);
  }

  /// <summary>
  /// Saved choices are taken over whatever their case; a name that is unknown or can't draw the catalog is dropped.
  /// </summary>
  [Fact]
  public void RestoreChoices_TakesOverWhatFits()
  {
    // Arrange
    _advanced.OnlyCatalog = FakeCatalogLibrary.First;

    // Act
    _service.RestoreRealizerChoices(new Dictionary<string, string> { [FakeCatalogLibrary.First.ToUpperInvariant()] = "OTHER", [FakeCatalogLibrary.Second] = "advanced", ["third"] = "gone" });

    // Assert
    Assert.Equal("other", _service.SelectedRealizer);
    Assert.Equal(["other"], _service.RealizerChoices.Values);

    // Act + Assert: Nothing saved.
    _service.RestoreRealizerChoices(null);
    Assert.Equal("advanced", _service.SelectedRealizer);
    Assert.Empty(_service.RealizerChoices);
  }

  /// <summary>
  /// While the picked catalog can't be used, no level is shown. It isn't lost: it comes back when a usable one is picked.
  /// </summary>
  [Fact]
  public void BrokenCatalog_HidesLevelUntilAnotherIsPicked()
  {
    // Arrange
    Publish(World(1, 0));
    List<string> before = Tree();
    Assert.NotNull(_service.ShownBounds);
    _levelGen.Catalogs.Break(FakeCatalogLibrary.Second, "Broken.");

    // Act
    _levelGen.Catalogs.Select(FakeCatalogLibrary.Second);
    bool inSyncBefore = _service.IsInSync;
    _service.Sync();

    // Assert: Gone, but still known; nothing is left to do.
    Assert.False(inSyncBefore, "The level still has to be taken away.");
    Assert.True(_service.IsInSync);
    Assert.Equal(["Broken."], _service.Problems);
    Assert.DoesNotContain(Tree(), line => line.Contains("piece"));
    Assert.Null(_service.ShownBounds);
    Assert.Equal(FakeCatalogLibrary.First, _service.CatalogId);

    // Act + Assert: Another realizer can be chosen meanwhile, but draws nothing yet.
    _service.SelectedRealizer = "simple";
    Assert.Equal(0, _simple.DrawCount);

    // Act + Assert: Back, by the realizer chosen meanwhile.
    _levelGen.Catalogs.Select(FakeCatalogLibrary.First);
    Assert.False(_service.IsInSync);
    _service.Sync();
    Assert.True(_service.IsInSync);
    Assert.Equal(before.Select(line => line.Replace("advanced", "simple")), Tree());
    Assert.NotNull(_service.ShownBounds);
  }

  /// <summary>
  /// A level that arrives while nothing can be shown appears later, and only then the camera frames it.
  /// </summary>
  [Fact]
  public void BrokenCatalog_NewLevelAppearsLaterAndIsFramed()
  {
    // Arrange
    _levelGen.Catalogs.Break(FakeCatalogLibrary.First, "Broken.");
    Vector3 place = _camera.Entity.Transform.Position;

    // Act: As an import does.
    _levelGen.CommandVersion++;
    _service.RequestFraming(EnCameraFraming.Always);
    Publish(World(1, 0));

    // Assert: Handled, but not shown.
    Assert.True(_service.IsInSync);
    Assert.Equal(0, _advanced.DrawCount);
    Assert.Equal(place, _camera.Entity.Transform.Position);

    // Act
    _levelGen.Catalogs.Select(FakeCatalogLibrary.Second);
    _service.Sync();

    // Assert
    Assert.Contains("    advanced piece 0", Tree());
    Assert.NotEqual(place, _camera.Entity.Transform.Position);
  }

  /// <summary>
  /// A hidden level that is cleared meanwhile doesn't come back.
  /// </summary>
  [Fact]
  public void BrokenCatalog_LevelClearedMeanwhile_StaysAway()
  {
    // Arrange
    Publish(World(1, 0));
    _levelGen.LoseCatalog("Broken.");
    _service.Sync();

    // Act
    _levelGen.CurrentWorld = null;
    _levelGen.CommandVersion++;
    _levelGen.SetResult(EnGenResult.None);
    _service.Sync();
    _levelGen.Catalogs.Select(FakeCatalogLibrary.Second);
    _service.Sync();

    // Assert
    Assert.True(_service.IsInSync);
    Assert.DoesNotContain(Tree(), line => line.Contains("piece"));
    Assert.Equal(FakeCatalogLibrary.Second, _service.CatalogId);
  }

  /// <summary>
  /// Without a level the service asks for no catalog, because that may read its files.
  /// </summary>
  [Fact]
  public void NoLevel_CatalogNotRead()
  {
    // Act
    _service.Sync();
    _service.Sync();

    // Assert
    Assert.True(_service.IsInSync);
    Assert.Empty(_levelGen.Catalogs.Requests);
  }

  #endregion

  /// <summary>
  /// A missing list of realizers is refused.
  /// </summary>
  [Fact]
  public void Constructor_NullList_Throws()
  {
    // Act + Assert: Refused (null! on purpose: the guard is what is tested).
    Assert.Throws<ArgumentNullException>(() => new LevelRealService(new ServiceRegistry(), null!));
  }

  /// <summary>
  /// A list the user could not choose from by name is refused: empty, or with a missing realizer, a blank or a repeated name.
  /// </summary>
  /// <param name="names">Names of the realizers; null stands for a missing realizer.</param>
  [Theory]
  [InlineData]
  [InlineData("a", null)]
  [InlineData("a", " ")]
  [InlineData("a", "b", "a")]
  [InlineData("a", "A")]
  public void Constructor_BadList_Throws(params string?[] names)
  {
    // Arrange: The realizers (null! on purpose: the guard is what is tested).
    ILevelRealizer[] realizers = [.. names.Select(name => name == null ? null! : new FakeRealizer(name))];

    // Act + Assert: Refused.
    Assert.Throws<ArgumentException>(() => new LevelRealService(new ServiceRegistry(), realizers));
  }

  #region Camera

  /// <summary>
  /// Makes a world with a room, one piece in it, and a door in its wall toward the map's -Y. The overlay draws nothing (see
  /// <see cref="LevelRealServiceHeightTests"/>), which needs an area without bounds.
  /// </summary>
  private static LilWorld DoorWorld(long runId, int room = 0)
  {
    var map = new DoorMap();
    map.AddArea(new LilPoint(room, 0, 0), new LilPoint(4, 4, 3));
    map.AddOpening(EnDimension.Y, new LilPoint(room + 1, 0, 0));
    map.Editor.FillCells(1, new LilBox(new LilPoint(room, 3, 0), new LilPoint(1, 1, 3)), LilCell.Solid(0));
    map.Editor.AddPiece(new LilPieceSpec
    {
      Key = "test", SpaceId = 1, Position = new System.Numerics.Vector3(room + 2, 2, 1),
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(room + 2, 2, 1)), null, 0),
    });
    map.Map.Areas[0].Bounds = null;
    map.Map.RealizedRevision = map.Map.Revision;
    Assert.True(map.Map.Revision < 0, "The overlay would need a graphics device.");
    return new LilWorld { Map = map.Map, RunId = runId, Meta = { Catalog = FirstCatalog } };
  }

  /// <summary>Publishes a world of a run that asks for a view, and gives the direction the camera then looks in.</summary>
  private Vector3 Generate(LilWorld world, EnCameraFraming mode = EnCameraFraming.Always)
  {
    _levelGen.CommandVersion++;
    _service.RequestFraming(mode);
    Publish(world);
    return Vector3.Transform(-Vector3.UnitZ, _camera.Entity.Transform.Rotation);
  }

  /// <summary>
  /// A run shows the door; with a height limit, the level from above. Moving the limit alone doesn't move the camera.
  /// </summary>
  [Fact]
  public void Generate_ShowsDoor_OrFromAbove()
  {
    // Act
    Vector3 forward = Generate(DoorWorld(1));

    // Assert: The map's -Y is Stride's +Z: the camera is there and looks back, not steeply.
    Vector3 place = _camera.Entity.Transform.Position;
    Assert.True(place.Z > 0 && forward.Z < -0.4f && forward.Y is < 0 and > -0.7f, $"{place}, {forward}");

    // Act + Assert: The limit alone changes nothing.
    _service.HeightLimit = 2;
    _service.Sync();
    Assert.Equal(place, _camera.Entity.Transform.Position);

    // Act + Assert: The next run is seen from above.
    Assert.True(Generate(DoorWorld(2)).Y < -0.9f);

    // Act + Assert: A limit above the level hides nothing, so the door is shown again.
    _service.HeightLimit = 20;
    Assert.True(Generate(DoorWorld(3)).Y > -0.7f);
  }

  /// <summary>
  /// A loop moves the camera only when the new view is farther away.
  /// </summary>
  [Fact]
  public void Generate_ZoomOutOnly_StaysWhenFartherAway()
  {
    // Arrange
    Generate(DoorWorld(1));
    Vector3 far = new(0, 0, 300), near = new(2, 1, -1);

    // Act + Assert
    _camera.Entity.Transform.Position = far;
    Generate(DoorWorld(2), EnCameraFraming.ZoomOutOnly);
    Assert.Equal(far, _camera.Entity.Transform.Position);
    _camera.Entity.Transform.Position = near;
    Generate(DoorWorld(3), EnCameraFraming.ZoomOutOnly);
    Assert.NotEqual(near, _camera.Entity.Transform.Position);
  }

  /// <summary>
  /// Only the view after a run stays near the origin; asking for a box doesn't.
  /// </summary>
  [Fact]
  public void FrameCamera_IsNotLimited()
  {
    // Act + Assert
    Generate(DoorWorld(1, room: 200));
    Assert.InRange(_camera.Entity.Transform.Position.Length(), 0.0f, GenerationView.MaximumDistance + 0.01f);
    Assert.True(_service.FrameCamera(new BoundingBox(new Vector3(200, 0, -4), new Vector3(204, 3, 0))));
    Assert.True(_camera.Entity.Transform.Position.Length() > 100.0f);
  }

  #endregion
}
