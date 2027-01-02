using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Engine.Design;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// Headless tests for what <see cref="LevelRealService"/> does with doors and lamps, with a realizer that needs no graphics device.
/// </summary>
public sealed class LevelRealServiceObjectsTests : IDisposable
{
  /// <summary>Color of the lampshades.</summary>
  private static readonly ShadeMaterial Shade = new(new Color(221, 191, 140), TestCatalogs.Wear(TestCatalogs.ClothWear));

  /// <summary>Realizer that draws every piece as a small box at its pivot, and lamps with their light.</summary>
  private sealed class FakeRealizer : ILevelRealizer
  {
    /// <inheritdoc />
    public string Name => "fake";

    /// <inheritdoc />
    public bool DrawsWholeWalls => false;

    /// <inheritdoc />
    public bool Draws(string catalogId) => true;

    /// <inheritdoc />
    public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
    {
      Vector3 position = LevelCoordinates.ToStridePosition(piece.Position);
      Quaternion rotation = LevelCoordinates.ToStrideRotation(piece.Rotation);
      int before = context.SpawnedCount;
      var model = new Model { BoundingBox = new BoundingBox(new Vector3(-0.1f), new Vector3(0.1f)) };
      context.LayerEntity.AddChild(new Entity(key, position, rotation) { new ModelComponent(model) });
      if (key == TestCatalogs.LampKey)
      {
        var data = new LightData(position, Color.White, 4.0f, 1.0f, null, true);
        PieceObjects.AddLamp(context, LampComponent.Create("Lamp", PlaceholderRealizer.CreateLight("Light", data, null), Shade, position, rotation), before);
      }
      return PieceRealization.Drawn("test");
    }

    /// <inheritdoc />
    public void FinishLayer(RealizerContext context) { }

    /// <inheritdoc />
    public void FinishDraw(Entity? root, bool hasPieces) { }

    /// <inheritdoc />
    public void Clear() { }
  }

  /// <summary>Sky's light, which isn't looked at.</summary>
  private sealed class NoSkyLight : ISkyLightService
  {
    /// <inheritdoc />
    public void Show(LilMap map) { }

    /// <inheritdoc />
    public void Clear() { }

    /// <inheritdoc />
    public void Update() { }
  }

  /// <summary>Scripted generation.</summary>
  private readonly FakeLevelGenService _levelGen = new();

  /// <summary>Scene the level goes into.</summary>
  private readonly Scene _scene = new();

  /// <summary>Main camera, looking along Stride's -Z, which is the map's +Y.</summary>
  private readonly CameraComponent _camera = new() { UseCustomAspectRatio = true, AspectRatio = 1.5f };

  /// <summary>Service under test.</summary>
  private readonly LevelRealService _service;

  /// <summary>A map with a door of two leaves, whose cells start at height 2.</summary>
  private readonly OpeningMap _doors = new(HingedOpenings.Catalog(), -1000);

  /// <summary>Id of the door.</summary>
  private readonly int _door;

  /// <summary>Creates the service over the fakes, and the door.</summary>
  public LevelRealServiceObjectsTests()
  {
    var registry = new ServiceRegistry();
    registry.AddService<ILevelGenService>(_levelGen);
    registry.AddService<ISkyLightService>(new NoSkyLight());
    var compositor = new GraphicsCompositor();
    // While running, the engine puts the camera into its slot; there is no public way.
    var slot = new SceneCameraSlot();
    typeof(SceneCameraSlot).GetProperty(nameof(SceneCameraSlot.Camera))!.SetValue(slot, _camera);
    compositor.Cameras.Add(slot);
    _ = new Entity("Camera") { _camera };
    // As in Game Studio, where no scripts run: those of leaves would need the whole game.
    registry.AddService(new SceneSystem(registry) { SceneInstance = new SceneInstance(registry, _scene, ExecutionMode.Editor), GraphicsCompositor = compositor });
    _service = new LevelRealService(registry, [new FakeRealizer()]);
    (_door, _) = _doors.AddOpening(TestCatalogs.DoorKey, new LilPoint(2, 3, 2), kind: EnOpeningKind.Doorway);
  }

  /// <inheritdoc />
  public void Dispose() => _service.Dispose();

  /// <summary>
  /// Shows the map. All its revisions are negative, so the debug overlay draws nothing (see <see cref="LevelRealServiceHeightTests"/>) and needs
  /// no graphics device.
  /// </summary>
  private void Show()
  {
    Assert.True(_doors.Map.Revision < 0, "The overlay would need a graphics device.");
    _doors.Map.RealizedRevision = _doors.Map.Revision;
    _levelGen.CurrentWorld = new LilWorld { Map = _doors.Map, RunId = 1, Meta = { Catalog = _doors.Catalog } };
    _levelGen.CommandVersion++;
    _levelGen.SetResult(EnGenResult.Finished);
    _service.Sync();
  }

  /// <summary>Components of a kind in the scene.</summary>
  private T[] InScene<T>() where T : EntityComponent => [.. _scene.Entities.SelectMany(LevelEntities.Find<T>)];

  /// <summary>Puts the camera in front of the hinge of a leaf.</summary>
  private void LookAt(int number)
  {
    Vector3 hinge = InScene<LeafComponent>().Single(leaf => leaf.Leaf!.Number == number).Entity.Transform.Position;
    _camera.Entity.Transform.Position = hinge with { Z = 0 };
    _camera.Entity.Transform.UpdateWorldMatrix();
  }

  /// <summary>
  /// The leaves of the level are known while they are shown. They stay as they are until they are drawn anew; the new ones are closed.
  /// </summary>
  [Fact]
  public void Leaves_FollowLevel()
  {
    // Act + Assert: Nothing, then the door.
    Assert.Empty(_service.Leaves);
    Show();
    IReadOnlyList<Leaf> leaves = _service.Leaves;
    Assert.Equal([(_door, 1), (_door, 2)], leaves.Select(leaf => (leaf.OwnerId, leaf.Number)));

    // Act + Assert: Above the limit they are hidden.
    _service.HeightLimit = 1;
    Assert.Empty(_service.Leaves);
    _service.HeightLimit = null;
    Assert.Equal(leaves, _service.Leaves);

    // Act + Assert: Published again without a change, then drawn again.
    leaves[0].MoveTo(1.0f);
    Show();
    Assert.Equal([1.0f, 0.0f], _service.Leaves.Select(leaf => leaf.Target));
    _service.Rebuild(_levelGen.CurrentWorld!);
    Assert.Equal([0.0f, 0.0f], _service.Leaves.Select(leaf => leaf.Target));
    _service.Clear();
    Assert.Empty(_service.Leaves);
  }

  /// <summary>
  /// The leaf in the middle of the picture is found, unless it is hidden or a wall stands in front of it.
  /// </summary>
  [Fact]
  public void LeafAt_FindsWhatIsSeen()
  {
    // Arrange
    Assert.Null(_service.LeafAt(new Vector2(0.5f)));
    Show();

    // Act + Assert
    foreach (Leaf leaf in _service.Leaves)
    {
      LookAt(leaf.Number);
      Assert.Same(leaf, _service.LeafAt(new Vector2(0.5f)));
      Assert.Null(_service.LeafAt(new Vector2(0.5f, 0.0f)));
    }
    _service.HeightLimit = 1;
    Assert.Null(_service.LeafAt(new Vector2(0.5f)));
    _service.HeightLimit = null;

    // Act + Assert: A wall between them, at Y = 1 of the map.
    _doors.Editor.AddPiece(new LilPieceSpec
    {
      Key = TestCatalogs.FillerKey, SpaceId = _doors.Map.Spaces[0].Id, Position = new NumVector3(0, 1, 2), Scale = new NumVector3(5, 0.2f, 3),
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(0, 1, 2)), null, 0),
    });
    Show();
    LookAt(1);
    Assert.Null(_service.LeafAt(new Vector2(0.5f)));
  }

  /// <summary>
  /// Lamps get darker with the damage at once, also those above the height limit and those drawn later.
  /// </summary>
  [Fact]
  public void Wear_DimsLamps()
  {
    // Arrange: One lamp below the later limit and one above it.
    foreach (int z in new[] { 0, 5 })
    {
      _doors.Editor.AddPiece(new LilPieceSpec
      {
        Key = TestCatalogs.LampKey, SpaceId = _doors.Map.Spaces[0].Id, Position = new NumVector3(0.5f, 0.5f, z + 0.5f),
        Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(0, 0, z)), null, 0),
      });
    }
    LevelWear clean = LevelWear.None with { Unevenness = 0.0f }, worn = clean with { Wear = 0.8f };
    _service.Wear = clean;
    Show();
    Assert.Equal([new Color3(1.0f), new Color3(1.0f)], InScene<LampComponent>().Select(lamp => lamp.Through));

    // Act: While one of them is hidden.
    _service.HeightLimit = 3;
    Assert.Single(InScene<LampComponent>());
    _service.Wear = worn;
    _service.HeightLimit = null;

    // Assert
    Color3 expected = ShadeLight.Through(Shade, worn, Vector3.Zero);
    Assert.NotEqual(new Color3(1.0f), expected);
    Assert.Equal([expected, expected], InScene<LampComponent>().Select(lamp => lamp.Through));

    // Act + Assert: New lamps.
    _service.Rebuild(_levelGen.CurrentWorld!);
    Assert.Equal([expected, expected], InScene<LampComponent>().Select(lamp => lamp.Through));
  }
}
