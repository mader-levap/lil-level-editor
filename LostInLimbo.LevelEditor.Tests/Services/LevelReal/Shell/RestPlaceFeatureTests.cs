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
  /// A part of something that slides and turns has the very same rest place all the time: where it is while closed. Anything else rests where it is.
  /// </summary>
  [Fact]
  public void Of_MovingPart_StaysTheSame()
  {
    // Arrange: A part beside the pivot, of an entity turned by 90 degrees.
    var leaf = new Leaf(EnPieceSource.Entity, 1, 1, new LeafMotion(EnDimension.Z, 60, new NumVector3(0.35f, 0, 0)));
    Entity owner = LeafComponent.Create("Leaf", leaf, new Vector3(1, 2, 3), Quaternion.RotationY(MathF.PI / 2)), part = new("Part", new Vector3(0.2f, 0.1f, 0));
    owner.AddChild(part);
    var places = new List<Vector3> { InLevel() };

    // Act
    leaf.MoveTo(1.0f);
    for (int i = 0; i < 5; i++)
    {
      places.Add(RestPlaceFeature.Of(part, InLevel()));
      owner.Get<LeafComponent>().Advance(Leaf.SecondsToOpen / 4);
    }

    // Assert
    Assert.True(Vector3.Distance(places[0], places[1]) < 1e-5f, $"It rests at {places[1]}, not at {places[0]}.");
    Assert.Single(places.Skip(1).Distinct());
    Assert.True(Vector3.Distance(places[0], InLevel()) > 0.3f, "It didn't move.");
    Assert.Equal(new Vector3(7, 8, 9), RestPlaceFeature.Of(owner, new Vector3(7, 8, 9)));
    Assert.Equal(new Vector3(7, 8, 9), RestPlaceFeature.Of(null, new Vector3(7, 8, 9)));

    Vector3 InLevel()
    {
      part.Transform.UpdateWorldMatrix();
      return part.Transform.WorldMatrix.TranslationVector;
    }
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
}
