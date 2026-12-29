using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// Headless tests for <see cref="LevelRealService.HeightLimit"/>. The debug overlay would need a graphics device, so it is only
/// checked in the app.
/// </summary>
/// <remarks>
/// The overlay draws every chunk that was changed after revision −1. All changes of these maps have lower revisions, so it draws nothing.
/// </remarks>
public sealed class LevelRealServiceHeightTests : IDisposable
{
  /// <summary>Revision that the maps start with.</summary>
  private const long FirstRevision = -1000;

  /// <summary>Realizer that draws every piece as an entity with a light, and gives every layer an instanced group.</summary>
  private sealed class LayerRealizer : ILevelRealizer
  {
    /// <summary>Instances of all groups made so far.</summary>
    public List<FakeInstances> Groups { get; } = [];

    /// <inheritdoc />
    public string Name => "layers";

    /// <inheritdoc />
    public bool DrawsWholeWalls => false;

    /// <inheritdoc />
    public bool Draws(string catalogId) => true;

    /// <inheritdoc />
    public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
    {
      var entity = new Entity($"piece {pieceIndex}");
      entity.AddChild(new Entity($"light {pieceIndex}") { new LightComponent() });
      context.LayerEntity.AddChild(entity);
      return PieceRealization.Drawn("test");
    }

    /// <inheritdoc />
    public void FinishLayer(RealizerContext context)
    {
      var instances = new FakeInstances();
      Groups.Add(instances);
      context.LayerEntity.AddChild(new Entity("group") { new InstancingComponent { Type = instances } });
    }

    /// <inheritdoc />
    public void FinishDraw(Entity? root, bool hasPieces)
    {
    }

    /// <inheritdoc />
    public void Clear()
    {
    }
  }

  /// <summary>Realizer.</summary>
  private readonly LayerRealizer _realizer = new();

  /// <summary>Scripted generation.</summary>
  private readonly FakeLevelGenService _levelGen = new();

  /// <summary>Scene the level goes into.</summary>
  private readonly Scene _scene = new();

  /// <summary>Service under test.</summary>
  private readonly LevelRealService _service;

  /// <summary>Creates the service over the fakes.</summary>
  public LevelRealServiceHeightTests()
  {
    var registry = new ServiceRegistry();
    registry.AddService<ILevelGenService>(_levelGen);
    registry.AddService(new SceneSystem(registry) { SceneInstance = new SceneInstance(registry, _scene) });
    _service = new LevelRealService(registry, [_realizer]);
  }

  /// <inheritdoc />
  public void Dispose() => _service.Dispose();

  /// <summary>Makes a world whose space has solid cells between two heights and no pieces yet.</summary>
  private static LilWorld World(int bottom, int top, long runId = 1)
  {
    var map = new LilMap { Revision = FirstRevision, RealizedRevision = FirstRevision };
    var editor = new LevelMapEditor(map, 1L);
    int space = editor.AddSpace();
    editor.FillCells(space, new LilBox(new LilPoint(0, 0, bottom), new LilPoint(1, 1, top - bottom)), LilCell.Solid(0));
    return new LilWorld { Map = map, RunId = runId };
  }

  /// <summary>Adds a piece of a wall, <paramref name="height"/> cells high, and gives its index.</summary>
  private static int AddWall(LilWorld world, int x, int z, int height = 1) => new LevelMapEditor(world.Map, 1L).AddPiece(new LilPieceSpec
  {
    Key = "test", SpaceId = 1, Position = new System.Numerics.Vector3(x + 0.5f, 0.0f, z),
    Source = new LilPieceSource(EnPieceSource.Faces, null, new LilFaceRect(EnDimension.Y, 0, x, z, 1, height), 0),
  });

  /// <summary>Publishes a world, as the end of a run or step does, and lets the service draw it.</summary>
  private void Publish(LilWorld world)
  {
    world.Map.RealizedRevision = world.Map.Revision;
    Assert.True(world.Map.Revision < 0, "The overlay would need a graphics device.");
    _levelGen.CurrentWorld = world;
    _levelGen.CommandVersion++;
    _levelGen.SetResult(EnGenResult.Finished);
    _service.Sync();
    world.Map.Revision++; // what changes from now on belongs to the next step
  }

  /// <summary>Names of all entities in the scene whose name starts with a word, sorted.</summary>
  private List<string> Shown(string word)
  {
    var names = new List<string>();
    foreach (Entity entity in _scene.Entities) Add(entity);
    names.Sort(StringComparer.Ordinal);
    return names;

    void Add(Entity entity)
    {
      if (entity.Name!.StartsWith(word, StringComparison.Ordinal)) names.Add(entity.Name);
      foreach (TransformComponent child in entity.Transform.Children) Add(child.Entity);
    }
  }

  /// <summary>
  /// Everything from the limit up is hidden, with its lights; what starts below it is shown whole. Nothing is drawn again.
  /// </summary>
  /// <param name="limit">Limit.</param>
  /// <param name="expected">Numbers of the pieces shown.</param>
  [Theory]
  [InlineData(null, "0 1 2 3")]
  [InlineData(6, "0 1 2 3")]
  [InlineData(5, "0 1 2 3")]
  [InlineData(4, "0 1 3")]
  [InlineData(1, "0 1 3")]
  [InlineData(0, "0")]
  [InlineData(-1, "0")]
  [InlineData(-50, "0")]
  public void HeightLimit_HidesWhatStartsAtItOrAbove(int? limit, string expected)
  {
    // Arrange: A basement wall, a door of two cells on the ground, a wall in the next chunk above and one more on the ground.
    LilWorld world = World(-2, 5);
    AddWall(world, 0, -2);
    AddWall(world, 1, 0, 2);
    AddWall(world, 2, 4);
    AddWall(world, 20, 0);
    Publish(world);
    int groups = _realizer.Groups.Count;

    // Act
    _service.HeightLimit = limit;

    // Assert
    Assert.Equal(expected.Split(' ').Select(number => $"piece {number}"), Shown("piece"));
    Assert.Equal(expected.Split(' ').Select(number => $"light {number}"), Shown("light"));
    Assert.Equal(limit, _service.HeightLimit);
    Assert.Equal(groups, _realizer.Groups.Count);

    // Act + Assert: Everything comes back.
    _service.HeightLimit = null;
    Assert.Equal(["piece 0", "piece 1", "piece 2", "piece 3"], Shown("piece"));
    Assert.All(_realizer.Groups, group => Assert.Equal(0, group.DisposeCount));
  }

  /// <summary>
  /// Damage is kept as set and draws nothing again; wrong values change nothing.
  /// </summary>
  [Fact]
  public void Wear_IsKept_WithoutRedraw()
  {
    // Arrange
    LilWorld world = World(0, 3);
    AddWall(world, 0, 0);
    Publish(world);
    int groups = _realizer.Groups.Count;
    var wear = new LevelWear(0.5f, 0.25f, WearSets.Veins.Name);

    // Act
    LevelWear atStart = _service.Wear;
    _service.Wear = wear;
    _service.Sync();

    // Assert: No damage at the start; the same entities as before.
    Assert.Equal((0.0f, 0.0f), (atStart.Wear, atStart.Corruption));
    Assert.Equal(wear, _service.Wear);
    Assert.Equal(groups, _realizer.Groups.Count);
    Assert.All(_realizer.Groups, group => Assert.Equal(0, group.DisposeCount));

    // Act + Assert: Refused.
    Assert.Throws<ArgumentException>(() => _service.Wear = wear with { Wear = 1.5f });
    Assert.Throws<ArgumentException>(() => _service.Wear = wear with { CorruptionSet = "nothing" });
    Assert.Equal(wear, _service.Wear);
  }

  /// <summary>
  /// Each level is shown with its own damage, until the user sets numbers; these stay for the next levels. Asking for the level's
  /// brings back those of the one that is shown.
  /// </summary>
  [Fact]
  public void Wear_FollowsLevel_UntilSet()
  {
    // Act + Assert: The numbers of each level, and none without one.
    PublishWorn(0.25f, 130.0f, 1);
    Assert.Equal((0.25f, 0.5f), Shown());
    PublishWorn(0.75f, 200.0f, 2);
    Assert.Equal((0.75f, 1.0f), Shown());
    _service.Clear();
    Assert.Equal((0.0f, 0.0f), Shown());

    // Act + Assert: Other settings don't end it, and numbers that are set along with it don't count.
    PublishWorn(0.5f, 0.0f, 3);
    _service.Wear = _service.Wear with { Wear = 0.9f, CorruptionSet = WearSets.Veins.Name };
    Assert.Equal((0.5f, 0.0f), Shown());
    Assert.Equal(WearSets.Veins.Name, _service.Wear.CorruptionSet);

    // Act + Assert: Turned off, the numbers stay as they were, also for the next level.
    _service.Wear = _service.Wear with { IsFromLevel = false };
    PublishWorn(1.0f, 200.0f, 4);
    Assert.Equal((0.5f, 0.0f), Shown());

    // Act + Assert: Turned on, they are those of the level again.
    _service.Wear = _service.Wear with { IsFromLevel = true };
    Assert.Equal((1.0f, 1.0f), Shown());

    (float, float) Shown() => (_service.Wear.Wear, _service.Wear.Corruption);

    // Publishes a level; corruption goes from degeneration 60 to 200.
    void PublishWorn(float wear, float degeneration, long runId)
    {
      LilWorld world = World(0, 3, runId);
      (world.Map.Wear, world.Map.Degeneration) = (wear, degeneration);
      world.Meta.Catalog = ThmCatalog.Create(new ThmAssets { Id = "worn" }, new ThmDegeneration { StartCorruption = 60.0f, FullCorruption = 200.0f }, []);
      AddWall(world, 0, 0);
      Publish(world);
    }
  }

  /// <summary>
  /// The limit holds for the next level, set before or after it is drawn. What it means there depends on the level; the chosen number
  /// itself never changes.
  /// </summary>
  [Fact]
  public void HeightLimit_KeptOverLevels()
  {
    // Arrange: Set before there is a level.
    _service.HeightLimit = 2;
    Assert.Null(_service.Heights);
    Assert.Null(_service.ShownHeightLimit);
    LilWorld level = World(0, 3), low = World(0, 1, 2), high = World(5, 8, 3);
    foreach (int z in new[] { 0, 1, 2 }) AddWall(level, 0, z);
    AddWall(low, 0, 0);
    foreach (int z in new[] { 5, 6 }) AddWall(high, 0, z);

    // Act + Assert: Cut as chosen.
    Publish(level);
    Assert.Equal((new LevelHeights(0, 3), 2), (_service.Heights, _service.ShownHeightLimit));
    Assert.Equal(["piece 0", "piece 1"], Shown("piece"));

    // Act + Assert: A lower level is whole.
    Publish(low);
    Assert.Null(_service.ShownHeightLimit);
    Assert.Equal(["piece 0"], Shown("piece"));

    // Act + Assert: A higher one at its lowest position.
    Publish(high);
    Assert.Equal(6, _service.ShownHeightLimit);
    Assert.Equal(["piece 0"], Shown("piece"));
    Assert.Equal(2, _service.HeightLimit);

    // Act + Assert: No level.
    _service.Clear();
    Assert.Null(_service.Heights);
    Assert.Equal(2, _service.HeightLimit);
  }

  /// <summary>
  /// When the top of a wall is drawn by a piece in the chunk above, the wall's own chunk is drawn again too: it was closed there.
  /// </summary>
  [Fact]
  public void Sync_EdgeDrawnInNextChunk_RedrawsTheWall()
  {
    // Arrange: A wall that ends where the next chunk starts, and one far away.
    LilWorld world = World(0, 5);
    world.Meta.Catalog = TestCatalogs.Surfaces();
    int wall = AddWall(world, 0, 3);
    AddWall(world, 20, 3);
    Publish(world);
    FakeInstances[] first = [.. _realizer.Groups];

    // Act
    new LevelMapEditor(world.Map, 1L).AddPiece(new LilPieceSpec
    {
      Key = TestCatalogs.HalfPanelKey, SpaceId = 1, Position = new System.Numerics.Vector3(1.0f, 0.0f, 4.0f),
      Rotation = new System.Numerics.Quaternion(0.0f, 0.70710677f, 0.70710677f, 0.0f), Scale = new System.Numerics.Vector3(1.0f, 1.0f, 0.1f),
      Source = world.Map.Pieces[wall].Source,
    });
    Publish(world);

    // Assert: Only the group of the wall beside it was replaced.
    Assert.Equal([1, 0], first.Select(group => group.DisposeCount));
  }

  /// <summary>
  /// While a level is stepped on, only changed chunks are drawn again. All chunks stay cut, also when the level grows so that the limit
  /// means something else, and the groups of what was replaced are freed, hidden or not.
  /// </summary>
  [Fact]
  public void HeightLimit_PartialRedraw_KeepsCutAndFrees()
  {
    // Arrange: Two chunks beside each other, two cells high.
    LilWorld world = World(0, 2);
    foreach (int x in new[] { 0, 20 })
    {
      AddWall(world, x, 0);
      AddWall(world, x, 1);
    }
    Publish(world);
    _service.HeightLimit = 1;
    FakeInstances[] first = [.. _realizer.Groups];
    Assert.Equal(4, first.Length);

    // Act: The first chunk gets another piece at the ground and one above.
    AddWall(world, 2, 0);
    AddWall(world, 3, 1);
    Publish(world);

    // Assert: Only the changed chunk was drawn again; its hidden layer was freed as well.
    Assert.Equal(["piece 0", "piece 2", "piece 4"], Shown("piece"));
    Assert.Equal([1, 1, 0, 0], first.Select(group => group.DisposeCount));
    Assert.Equal(6, _realizer.Groups.Count);

    // Act: The level gets a basement. Only then a limit down there means what it says, also for chunks that aren't drawn again.
    _service.HeightLimit = -1;
    Assert.Equal((1, 3), (_service.ShownHeightLimit, Shown("piece").Count));
    new LevelMapEditor(world.Map, 1L).FillCells(1, new LilBox(new LilPoint(0, 0, -3), new LilPoint(1, 1, 3)), LilCell.Solid(0));
    AddWall(world, 40, -3);
    Publish(world);

    // Assert
    Assert.Equal(-1, _service.ShownHeightLimit);
    Assert.Equal(["piece 6"], Shown("piece"));

    // Act + Assert: In the end every group was freed once, hidden or not.
    _service.HeightLimit = 1;
    _service.Clear();
    Assert.All(_realizer.Groups, group => Assert.Equal(1, group.DisposeCount));
    Assert.Empty(Shown("piece"));
  }
}
