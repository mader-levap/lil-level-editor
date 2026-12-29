using System.Reflection;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="GlassWearFeature"/>.
/// </summary>
public sealed class GlassWearFeatureTests
{
  /// <summary>
  /// Materials in the assets name the class by this alias. With another one, Stride couldn't read them.
  /// </summary>
  [Fact]
  public void Alias_IsThatOfTheAssets()
  {
    // Act
    string? alias = typeof(GlassWearFeature).GetCustomAttribute<DataContractAttribute>()?.Alias;

    // Assert
    Assert.Equal("GlassWearFeature", alias);
  }

  /// <summary>
  /// Its shader runs after the opacity is set, which it changes, and before the lighting. Frost runs after the lighting, and is still found.
  /// Stride decides that by the place in the material, so this would tell if another version of it did so differently.
  /// </summary>
  [Fact]
  public void Generate_FrostedGlass_RunsBetweenOpacityAndLighting()
  {
    // Arrange: Frosted glass that can wear out.
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(Color.White)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        Emissive = new FrostFeature(),
        Transparency = new MaterialTransparencyBlendFeature { Alpha = new ComputeFloat(0.7f) },
        ClearCoat = new GlassWearFeature(),
      },
    };

    // Act
    MaterialShaderResult result = MaterialGenerator.Generate(descriptor, new MaterialGeneratorContext(), "glass");

    // Assert
    Assert.False(result.HasErrors);
    MaterialPass pass = Assert.Single(result.Material.Passes);
    string shaders = pass.Parameters.Get(MaterialKeys.PixelStageSurfaceShaders).ToString()!;
    int[] places = [.. new[] { "matDiffuseSpecularAlphaBlend", "WearGlass", "MaterialSurfaceLightingAndShading", "FrostedGlass" }
      .Select(name => shaders.IndexOf(name, StringComparison.Ordinal))];
    Assert.DoesNotContain(-1, places);
    Assert.Equal(places.Order(), places);
    Assert.True(FrostFeature.IsIn(pass));
  }
}
