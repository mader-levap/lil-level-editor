using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Headless tests for <see cref="RestPlaceFeature"/>, which never draws here.
/// </summary>
public sealed class RestPlaceFeatureTests
{
  /// <summary>
  /// A part of something that slides and turns has the very same rest place all the time: where it was spawned, which is its closed place.
  /// </summary>
  [Fact]
  public void Of_MovingPart_StaysTheSame()
  {
    // Arrange: A part beside the pivot, of an entity turned by 90 degrees.
    Quaternion closed = Quaternion.RotationY(MathF.PI / 2);
    var leaf = new Leaf(EnPieceSource.Entity, 1, 1, new LeafMotion(EnDimension.Z, 60, new NumVector3(0.35f, 0, 0)));
    Entity owner = LeafComponent.Create("Leaf", leaf, new Vector3(1, 2, 3), closed), part = Spawn(new Vector3(1, 2.1f, 2.8f), closed);
    PieceObjects.MoveUnder(part, owner);
    var places = new List<Vector3>();

    // Act
    leaf.MoveTo(1.0f);
    for (int i = 0; i < 5; i++)
    {
      places.Add(RestPlaceFeature.Of(part, InLevel(part)));
      owner.Get<LeafComponent>().Advance(Leaf.SecondsToOpen / 4);
    }

    // Assert
    Assert.Equal([new Vector3(1, 2.1f, 2.8f)], places.Distinct());
    Assert.True(Vector3.Distance(places[0], InLevel(part)) > 0.3f, "It didn't move.");
  }

  /// <summary>
  /// Something loose keeps its rest place when it is moved and tipped over, and when it is put under another entity, which moves then.
  /// </summary>
  [Fact]
  public void Of_LooseThing_StaysTheSame()
  {
    // Arrange
    var first = new Vector3(4.005f, 0.88f, -2.5f);
    Entity cup = Spawn(first, Quaternion.Identity), hand = new("Hand", new Vector3(5, 1, -2));
    var places = new List<Vector3>();

    // Act
    for (int i = 0; i < 3; i++)
    {
      cup.Transform.Position += new Vector3(0.013f, -0.1f, 0.3f);
      cup.Transform.Rotation *= Quaternion.RotationYawPitchRoll(0.2f, 0.5f, 0.1f);
      places.Add(RestPlaceFeature.Of(cup, InLevel(cup)));
    }

    PieceObjects.MoveUnder(cup, hand);
    hand.Transform.Position += new Vector3(1, 0, 0);
    places.Add(RestPlaceFeature.Of(cup, InLevel(cup)));

    // Assert
    Assert.Equal([first], places.Distinct());
    Assert.True(Vector3.Distance(first, InLevel(cup)) > 1, "It didn't move.");
  }

  /// <summary>
  /// The shared unit meshes remember their place as well, as drawers and doors without a model are made of them.
  /// </summary>
  [Fact]
  public void Of_UnitMesh_IsWhereSpawned()
  {
    // Arrange
    var bounds = BoundingBox.Empty;
    var box = new LevelBox(new Vector3(1, 2, 3), Quaternion.Identity, new Vector3(0.5f));
    Entity entity = LevelEntities.SpawnMesh(new Entity("Level"), "Box", new Model(), LevelEntities.UnitHalfExtent, box, new Material(), ref bounds);

    // Act
    entity.Transform.Position = new Vector3(7, 8, 9);

    // Assert
    Assert.Equal(box.Center, RestPlaceFeature.Of(entity, InLevel(entity)));
  }

  /// <summary>
  /// What remembers no place rests where it is.
  /// </summary>
  [Fact]
  public void Of_NothingRemembered_IsCurrentPlace()
  {
    // Act + Assert
    Assert.Equal(new Vector3(7, 8, 9), RestPlaceFeature.Of(new Entity("Other"), new Vector3(7, 8, 9)));
    Assert.Equal(new Vector3(7, 8, 9), RestPlaceFeature.Of(null, new Vector3(7, 8, 9)));
  }

  /// <summary>
  /// It is added to what draws models, only once, and a compositor that draws none is left alone.
  /// </summary>
  [Fact]
  public void AddTo_Models_IsAddedOnce()
  {
    // Arrange
    var meshes = new MeshRenderFeature { RenderFeatures = { new TransformRenderFeature() } };
    GraphicsCompositor compositor = new() { RenderFeatures = { meshes } }, empty = new();

    // Act + Assert
    Assert.True(RestPlaceFeature.AddTo(compositor));
    Assert.False(RestPlaceFeature.AddTo(compositor));
    Assert.Equal([typeof(TransformRenderFeature), typeof(RestPlaceFeature)], meshes.RenderFeatures.Select(feature => feature.GetType()));
    Assert.False(RestPlaceFeature.AddTo(empty));
    Assert.Throws<ArgumentNullException>(() => RestPlaceFeature.AddTo(null!));
  }

  /// <summary>Spawns an empty model into a level of its own.</summary>
  private static Entity Spawn(Vector3 position, Quaternion rotation)
  {
    var bounds = BoundingBox.Empty;
    return LevelEntities.SpawnModel(new Entity("Level"), "Thing", new Model(), position, rotation, Vector3.One, [], castsShadow: false, ref bounds);
  }

  /// <summary>Where an entity is now, in the level.</summary>
  private static Vector3 InLevel(Entity entity)
  {
    entity.Transform.UpdateWorldMatrix();
    return entity.Transform.WorldMatrix.TranslationVector;
  }
}
