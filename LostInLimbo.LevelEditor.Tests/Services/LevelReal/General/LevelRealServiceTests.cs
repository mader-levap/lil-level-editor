using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// Headless tests for <see cref="LevelRealService"/> without a graphics device: generation is faked. Where a test draws a
/// world, so are the realizers, and the world's space is marked as removed, so the debug overlay draws nothing.
/// </summary>
public sealed class LevelRealServiceTests
{
  /// <summary>
  /// Verifies that the debug overlay is hidden when the service is created.
  /// </summary>
  [Fact]
  public void DebugOverlayVisible_NewService_IsFalse()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert: The overlay starts hidden.
    Assert.False(service.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that the debug overlay flag keeps the value it was last set to.
  /// </summary>
  [Fact]
  public void DebugOverlayVisible_Set_KeepsValue()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act: Show the overlay.
    service.DebugOverlayVisible = true;

    // Assert: The overlay is shown.
    Assert.True(service.DebugOverlayVisible);

    // Act: Hide it again.
    service.DebugOverlayVisible = false;

    // Assert: The overlay is hidden.
    Assert.False(service.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that a new service shows every debug overlay part but the collision boxes.
  /// </summary>
  [Fact]
  public void DebugOverlayParts_NewService_AllButCollisions()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert: Only the collision boxes are off.
    var expected = new DebugOverlayParts { ChunkBorders = true, Areas = true, Reservations = true, Collisions = false, Pois = true };
    Assert.Equal(expected, service.DebugOverlayParts);
  }

  /// <summary>
  /// Verifies that the debug overlay parts keep the value they were last set to, also before anything was built.
  /// </summary>
  [Fact]
  public void DebugOverlayParts_Set_KeepsValue()
  {
    // Arrange: A service with an empty registry (no engine systems), and parts with areas hidden.
    using var service = new LevelRealService(new ServiceRegistry());
    var parts = new DebugOverlayParts { Areas = false };

    // Act: Set the parts.
    service.DebugOverlayParts = parts;

    // Assert: The parts are kept.
    Assert.Equal(parts, service.DebugOverlayParts);
  }

  /// <summary>
  /// Verifies that null debug overlay parts are refused.
  /// </summary>
  [Fact]
  public void DebugOverlayParts_SetNull_Throws()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert: Null is refused (null! on purpose: the guard is what is tested).
    Assert.Throws<ArgumentNullException>(() => service.DebugOverlayParts = null!);
  }

  /// <summary>
  /// Creates a service whose registry holds only a fake generation service.
  /// </summary>
  /// <param name="levelGen">The fake generation service.</param>
  /// <returns>The service.</returns>
  private static LevelRealService ServiceWith(FakeLevelGenService levelGen)
  {
    var registry = new ServiceRegistry();
    registry.AddService<ILevelGenService>(levelGen);
    return new LevelRealService(registry);
  }

  /// <summary>
  /// Clearing a service that never drew anything is safe and leaves no labels.
  /// </summary>
  [Fact]
  public void Clear_NewService_NoLabelsNoThrow()
  {
    // Arrange
    using var service = new LevelRealService(new ServiceRegistry());

    // Act
    service.Clear();
    service.Clear();

    // Assert: Still empty; the labels did not change, so their version did not move.
    Assert.Empty(service.OverlayLabels);
    Assert.Equal(0, service.OverlayLabelsVersion);
  }

  /// <summary>
  /// Realizer that draws nothing and notes the calls it gets.
  /// </summary>
  /// <param name="outcome">What it reports for every piece.</param>
  private sealed class RecordingRealizer(PieceRealization outcome) : ILevelRealizer
  {
    /// <summary>Calls so far, in order.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Contexts of the calls that got one.</summary>
    public List<RealizerContext> Contexts { get; } = [];

    /// <inheritdoc />
    public string Name => "recording";

    /// <inheritdoc />
    public bool DrawsWholeWalls => false;

    /// <inheritdoc />
    public bool Draws(string catalogId) => true;

    /// <inheritdoc />
    public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
    {
      Calls.Add($"piece {pieceIndex}");
      Contexts.Add(context);
      return outcome;
    }

    /// <inheritdoc />
    public void FinishLayer(RealizerContext context)
    {
      Calls.Add("layer");
      Contexts.Add(context);
    }

    /// <inheritdoc />
    public void FinishDraw(Entity? root, bool hasPieces) => Calls.Add("draw");

    /// <inheritdoc />
    public void Clear() => Calls.Clear();
  }

  /// <summary>
  /// Every chunk is finished once, with its own context, after its last piece and before the next chunk's first one,
  /// whether its pieces were drawn or broken.
  /// </summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Rebuild_FinishesEveryChunkAfterItsPieces(bool isDrawn)
  {
    // Arrange: Pieces 0 and 2 in one chunk, piece 1 in the next. The space is marked as removed: the overlay then draws
    // nothing, so no graphics device is needed.
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int space = editor.AddSpace();
    foreach (float x in new[] { 0.5f, 20.5f, 1.5f })
    {
      editor.AddPiece(new LilPieceSpec
      {
        Key = "test", SpaceId = space, Position = new System.Numerics.Vector3(x, 0.5f, 0.5f),
        Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint((int)x, 0, 0)), null, 0),
      });
    }
    map.Spaces[0].Removed = true;
    var realizer = new RecordingRealizer(isDrawn ? PieceRealization.Drawn("test") : PieceRealization.Broken("test"));
    using var service = new LevelRealService(new ServiceRegistry(), [realizer]);

    // Act
    service.Rebuild(new LilWorld { Map = map });

    // Assert: Pieces of a chunk, then its end; each chunk with one context of its own.
    Assert.Equal(["piece 0", "piece 2", "layer", "piece 1", "layer", "draw"], realizer.Calls);
    Assert.Same(realizer.Contexts[0], realizer.Contexts[2]);
    Assert.Same(realizer.Contexts[3], realizer.Contexts[4]);
    Assert.NotSame(realizer.Contexts[2], realizer.Contexts[3]);
  }

  /// <summary>
  /// Realizer that gives every chunk one instanced group and keeps its instances.
  /// </summary>
  private sealed class GroupRealizer : ILevelRealizer
  {
    /// <summary>Instances of all groups made so far.</summary>
    public List<FakeInstances> Groups { get; } = [];

    /// <inheritdoc />
    public string Name => "groups";

    /// <inheritdoc />
    public bool DrawsWholeWalls => false;

    /// <inheritdoc />
    public bool Draws(string catalogId) => true;

    /// <inheritdoc />
    public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
      => PieceRealization.Drawn("test");

    /// <inheritdoc />
    public void FinishLayer(RealizerContext context)
    {
      var instances = new FakeInstances();
      Groups.Add(instances);
      context.LayerEntity.AddChild(new Entity("Group") { new InstancingComponent { Type = instances } });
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

  /// <summary>
  /// Instanced groups are freed exactly once, however they go away: replaced by a full redraw, with their space, or with the
  /// whole level. (A single redrawn chunk isn't covered: the overlay of a live space needs a graphics device.)
  /// </summary>
  [Theory]
  [InlineData("redraw")]
  [InlineData("space")]
  [InlineData("clear")]
  [InlineData("dispose")]
  public void RemovedGroups_AreFreedOnce(string way)
  {
    // Arrange: Two pieces in two chunks. The space is marked as removed, so the overlay needs no graphics device.
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int space = editor.AddSpace();
    foreach (int x in new[] { 0, 20 })
    {
      editor.AddPiece(new LilPieceSpec
      {
        Key = "test", SpaceId = space, Position = new System.Numerics.Vector3(x + 0.5f, 0.5f, 0.5f),
        Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(x, 0, 0)), null, 0),
      });
    }
    map.Spaces[0].Removed = true;
    var levelGen = new FakeLevelGenService { CurrentWorld = new LilWorld { Map = map, RunId = 1 } };
    levelGen.SetResult(EnGenResult.Finished);
    var registry = new ServiceRegistry();
    registry.AddService<ILevelGenService>(levelGen);
    registry.AddService(new SceneSystem(registry) { SceneInstance = new SceneInstance(registry, new Scene()) });
    var realizer = new GroupRealizer();
    using var service = new LevelRealService(registry, [realizer]);
    service.Sync();
    FakeInstances[] first = [.. realizer.Groups];
    Assert.Equal([0, 0], first.Select(group => group.DisposeCount));

    // Act
    switch (way)
    {
      case "redraw":
        service.Rebuild(levelGen.CurrentWorld);
        break;
      case "space":
        map.RealizedRevision++; // the same run, further on: the drawn space is gone from it
        levelGen.CommandVersion++;
        service.Sync();
        break;
      case "clear":
        service.Clear();
        break;
      default:
        service.Dispose();
        break;
    }

    // Assert: The old groups are freed; those of the redraw are in use.
    Assert.Equal([1, 1], first.Select(group => group.DisposeCount));
    Assert.Equal(way == "redraw" ? 4 : 2, realizer.Groups.Count);
    Assert.All(realizer.Groups.Skip(2), group => Assert.Equal(0, group.DisposeCount));
  }

  /// <summary>
  /// The service is not in sync before its first Sync, is after it, and falls out of sync when generation moves on.
  /// </summary>
  [Fact]
  public void IsInSync_FollowsGenerationState()
  {
    // Arrange: Generation with nothing published.
    var levelGen = new FakeLevelGenService();
    using var service = ServiceWith(levelGen);

    // Assert: Nothing handled yet.
    Assert.False(service.IsInSync);

    // Act + Assert: Sync handles the state (no world: the level is cleared).
    service.Sync();
    Assert.True(service.IsInSync);

    // Act + Assert: A new command, a new result or new run inputs each make it stale until the next Sync.
    levelGen.CommandVersion++;
    Assert.False(service.IsInSync);
    service.Sync();
    Assert.True(service.IsInSync);

    levelGen.SetResult(EnGenResult.Paused);
    Assert.False(service.IsInSync);
    service.Sync();
    Assert.True(service.IsInSync);

    levelGen.CurrentRunInputs = new LevelGenRunInputs(PropMain.Default, CnfLevelGeneration.Default);
    Assert.False(service.IsInSync);
    service.Sync();
    Assert.True(service.IsInSync);
  }

  /// <summary>
  /// Without a registered generation service, the members that need it say so.
  /// </summary>
  [Fact]
  public void GenerationMembers_NoGenerationService_Throw()
  {
    // Arrange
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert: Both say so.
    Assert.Throws<InvalidOperationException>(() => service.Sync());
    Assert.Throws<InvalidOperationException>(() => service.RequestFraming(EnCameraFraming.Always));
  }

  /// <summary>
  /// A disposed service refuses to sync; disposing twice is safe.
  /// </summary>
  [Fact]
  public void Sync_AfterDispose_Throws()
  {
    // Arrange
    var service = ServiceWith(new FakeLevelGenService());

    // Act
    service.Dispose();
    service.Dispose();

    // Assert: Refused.
    Assert.Throws<ObjectDisposedException>(() => service.Sync());
  }
}
