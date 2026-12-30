using LostInLimbo.LevelEditor.Services.Lighting;
using Stride.Rendering;
using Stride.Rendering.Compositing;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting;

/// <summary>
/// Headless tests for <see cref="SeeThroughShadowFeature"/>, which never draws here.
/// </summary>
public sealed class SeeThroughShadowFeatureTests
{
  /// <summary>
  /// It is added to what draws models, after what is there already, and only once.
  /// </summary>
  [Fact]
  public void AddTo_Models_IsAddedOnce()
  {
    // Arrange
    var transform = new TransformRenderFeature();
    var meshes = new MeshRenderFeature { RenderFeatures = { transform } };
    var compositor = new GraphicsCompositor { RenderFeatures = { meshes } };

    // Act
    bool first = SeeThroughShadowFeature.AddTo(compositor);
    bool second = SeeThroughShadowFeature.AddTo(compositor);

    // Assert
    Assert.True(first);
    Assert.False(second);
    Assert.Equal([typeof(TransformRenderFeature), typeof(SeeThroughShadowFeature)], meshes.RenderFeatures.Select(feature => feature.GetType()));
  }

  /// <summary>
  /// A compositor that draws no models is left alone, and null is refused.
  /// </summary>
  [Fact]
  public void AddTo_NoModels_ReturnsFalse()
  {
    // Arrange
    var compositor = new GraphicsCompositor();

    // Act + Assert
    Assert.False(SeeThroughShadowFeature.AddTo(compositor));
    Assert.Empty(compositor.RenderFeatures);
    Assert.Throws<ArgumentNullException>(() => SeeThroughShadowFeature.AddTo(null!));
  }
}
