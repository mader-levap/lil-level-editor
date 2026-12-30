using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="ModelShadows"/>.
/// </summary>
public sealed class ModelShadowsTests
{
  /// <summary>
  /// The copy has the same meshes, materials and bounds. A slot casts a shadow as the request says, and as before where that says nothing.
  /// </summary>
  [Fact]
  public void Copy_ChangesOnlyShadows()
  {
    // Arrange
    var model = new Model { BoundingBox = new BoundingBox(Vector3.Zero, Vector3.One), BoundingSphere = new BoundingSphere(Vector3.One, 2.0f) };
    foreach (bool castsShadow in new[] { true, true, false })
    {
      model.Meshes.Add(new Mesh { MaterialIndex = model.Materials.Count });
      model.Materials.Add(new MaterialInstance(new Material()) { IsShadowCaster = castsShadow });
    }

    // Act
    Model copy = ModelShadows.Copy(model, [false, null, true]);

    // Assert
    Assert.Equal([false, true, true], copy.Materials.Select(slot => slot.IsShadowCaster));
    Assert.Equal(model.Materials.Select(slot => slot.Material), copy.Materials.Select(slot => slot.Material));
    Assert.Equal(model.Meshes, copy.Meshes);
    Assert.Equal((model.BoundingBox, model.BoundingSphere), (copy.BoundingBox, copy.BoundingSphere));
    Assert.Equal([true, true, false], model.Materials.Select(slot => slot.IsShadowCaster));
  }

  /// <summary>
  /// Another number of slots is refused.
  /// </summary>
  [Fact]
  public void Copy_OtherNumberOfSlots_Throws()
  {
    // Act + Assert
    Assert.Throws<ArgumentException>(() => ModelShadows.Copy(new Model(), [true]));
  }
}
