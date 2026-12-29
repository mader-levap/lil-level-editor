using System.Reflection;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Rendering;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Tests for <see cref="GlowingWearFeature"/>.
/// </summary>
public sealed class GlowingWearFeatureTests
{
  /// <summary>
  /// Materials in the assets name the class by this alias. With another one, Stride couldn't read them.
  /// </summary>
  [Fact]
  public void Alias_IsThatOfTheAssets()
  {
    // Act
    string? alias = typeof(GlowingWearFeature).GetCustomAttribute<DataContractAttribute>()?.Alias;

    // Assert
    Assert.Equal("GlowingWearFeature", alias);
  }

  /// <summary>
  /// Its shader runs after the glow is set, which it dims, and before the glow is added to the light. The color of the glow has the
  /// key by which the editor tints it.
  /// </summary>
  [Fact]
  public void Generate_GlowingMaterial_IsDamagedBetweenGlowAndLighting()
  {
    // Arrange: Milk glass of a lamp.
    var descriptor = new MaterialDescriptor
    {
      Attributes = new MaterialAttributes
      {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(Color.White)),
        DiffuseModel = new MaterialDiffuseLambertModelFeature(),
        Emissive = new GlowingWearFeature { EmissiveMap = new ComputeColor(Color.White), Intensity = new ComputeFloat(3.0f) },
      },
    };

    // Act
    MaterialShaderResult result = MaterialGenerator.Generate(descriptor, new MaterialGeneratorContext(), "milk glass");

    // Assert
    Assert.False(result.HasErrors);
    MaterialPass pass = Assert.Single(result.Material.Passes);
    string shaders = pass.Parameters.Get(MaterialKeys.PixelStageSurfaceShaders).ToString()!;
    int[] places = [.. new[] { "matEmissiveIntensity", "WearGlow", "MaterialSurfaceLightingAndShading", "MaterialSurfaceEmissiveShading" }
      .Select(name => shaders.IndexOf(name, StringComparison.Ordinal))];
    Assert.DoesNotContain(-1, places);
    Assert.Equal(places.Order(), places);
    Assert.True(pass.Parameters.ContainsKey(MaterialKeys.EmissiveValue));
    Assert.Equal(3.0f, pass.Parameters.Get(MaterialKeys.EmissiveIntensity));
  }
}
