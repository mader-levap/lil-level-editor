using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.StrideAssets;

/// <summary>
/// Tests of <see cref="AssetPlanner"/> on files.
/// </summary>
public class AssetPlannerTests
{
  /// <summary>Names of environment reflections in material files: the editor's own for metal, and that of Stride.</summary>
  private const string TintedEnvironmentTag = "TintedEnvironment", StrideEnvironmentTag = "MaterialSpecularMicrofacetEnvironmentGGXLUT";

  /// <summary>Line of a material file that lets the editor damage it.</summary>
  private const string WearLine = "Emissive: !WearFeature {}";

  /// <summary>What a shared transparent material needs so that the editor can damage it.</summary>
  private const string GlassWearLine = "ClearCoat: !GlassWearFeature {}";

  /// <summary>A shared material, with a texture if there is an image.</summary>
  /// <param name="repo">Repository.</param>
  private static void CreateWood(TestRepo repo) => AssetPlanner.Apply(new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood, repo.Catalog().NumbersOf(TestRepo.Wood)));

  /// <summary>Replaces the slots of the chair in the catalog.</summary>
  /// <param name="repo">Repository.</param>
  /// <param name="slots">Slots.</param>
  private static void SetSlots(TestRepo repo, params string[] slots) =>
    repo.SetCatalog(TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset(slots))));

  /// <summary>
  /// Reads a file without its line breaks and indentation.
  /// </summary>
  /// <param name="path">Path.</param>
  /// <returns>Its words, with one space between them.</returns>
  private static string Squeezed(string path) => string.Join(' ', File.ReadAllText(path).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

  /// <summary>
  /// The lines about slots in a model asset, each slot as one text with its id.
  /// </summary>
  /// <param name="repo">Repository.</param>
  /// <returns>Slots by name.</returns>
  private static Dictionary<string, string> SlotTexts(TestRepo repo)
  {
    string text = File.ReadAllText(repo.Paths.AssetFile(TestRepo.Chair)).ReplaceLineEndings("\n");
    string slots = text[(text.IndexOf("Materials:\n", StringComparison.Ordinal) + "Materials:\n".Length)..text.IndexOf("Modifiers", StringComparison.Ordinal)];
    const int linesPerSlot = 4;
    return slots.TrimEnd('\n').Split('\n').Chunk(linesPerSlot)
      .ToDictionary(lines => lines[1].Split("Name: ")[1], lines => string.Join('\n', lines));
  }

  /// <summary>A new model gets an asset with the slots of the catalog, and a line in RootAssets; the rest of the package file stays.</summary>
  [Fact]
  public void Plan_NewModel_CreatesAsset()
  {
    // Arrange
    using var repo = new TestRepo(TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("seat", "legs"))));
    repo.ExportChair("legs", "seat");

    // Act
    repo.UpdateAssets();

    // Assert
    ModelAssetInfo asset = AssetReader.ReadModel(repo.Paths.AssetFile(TestRepo.Chair));
    Assert.Equal(["seat", "legs"], asset.Slots);
    Assert.Equal(repo.Paths.GlbFile(TestRepo.Chair), asset.Source);
    Assert.True(asset.KeepsSize);
    Assert.Contains(new RootAssetInfo(asset.Id, TestRepo.Chair.Url), AssetReader.ReadRootAssets(repo.Paths.PackageFile));
    string package = File.ReadAllText(repo.Paths.PackageFile);
    Assert.Equal(TestRepo.Package.ReplaceLineEndings("\r\n") + $"    - {asset.Id}:{TestRepo.Chair.Url}\r\n", package);
  }

  /// <summary>Without an exported file nothing is created.</summary>
  [Fact]
  public void Plan_WithoutModelFile_ChangesNothing()
  {
    // Arrange
    using var repo = new TestRepo();

    // Act, Assert
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>Planning writes nothing, and a second run finds nothing to do.</summary>
  [Fact]
  public void Plan_SecondTime_ChangesNothing()
  {
    // Arrange
    using var repo = new TestRepo();
    repo.ExportChair("body");
    IReadOnlyDictionary<string, string> before = repo.Snapshot();

    // Act, Assert: Planning only.
    Assert.Equal(2, repo.PlanAssets().Count);
    Assert.Equal(before, repo.Snapshot());

    // Act, Assert: Written once.
    repo.UpdateAssets();
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>Slots refer to their shared material as soon as it exists, new ones and empty ones alike.</summary>
  [Fact]
  public void Plan_NewAndEmptySlots_ReferToSharedMaterial()
  {
    // Arrange
    using var repo = new TestRepo();
    SetSlots(repo, "seat");
    repo.ExportChair("seat");
    repo.UpdateAssets();
    Assert.EndsWith("Material: null", SlotTexts(repo)["seat"]);
    CreateWood(repo);
    SetSlots(repo, "seat", "legs");

    // Act
    repo.UpdateAssets();

    // Assert
    Dictionary<string, string> slots = SlotTexts(repo);
    string id = AssetReader.ReadMaterial(repo.Paths.AssetFile(TestRepo.Wood)).Id;
    Assert.EndsWith($"Material: {id}:{TestRepo.Wood.Url}", slots["seat"]);
    Assert.EndsWith($"Material: {id}:{TestRepo.Wood.Url}", slots["legs"]);
    Assert.Contains(new RootAssetInfo(id, TestRepo.Wood.Url), AssetReader.ReadRootAssets(repo.Paths.PackageFile));
  }

  /// <summary>
  /// An image named after model and slot becomes a material that belongs to the model, also when the model is there already.
  /// Only the model is in RootAssets, because the rest is compiled along with it.
  /// </summary>
  /// <param name="isNewModel">Whether the image is there before the model's asset.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_ImageOfModel_CreatesItsOwnMaterial(bool isNewModel)
  {
    // Arrange
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    if (!isNewModel) repo.UpdateAssets();
    TestRepo.Write(own.Color.File, [0]);

    // Act
    repo.UpdateAssets();

    // Assert
    MaterialAssetInfo material = AssetReader.ReadMaterial(own.AssetFile);
    Assert.True(material.IsTextured);
    Assert.EndsWith($"Material: {material.Id}:{TestRepo.Chair.UrlOf("chair_body")}", SlotTexts(repo)["body"]);
    TextureAssetInfo texture = AssetReader.ReadTexture(own.Color.TextureFile);
    Assert.Equal(own.Color.File, texture.Source);
    Assert.Contains($"{texture.Id}:{TestRepo.Chair.UrlOf("chair_body_color")}", File.ReadAllText(own.AssetFile));
    Assert.DoesNotContain(AssetReader.ReadRootAssets(repo.Paths.PackageFile), root => root.Id == material.Id);
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>
  /// A normal map gets into the material, also when that exists already, whether it is the model's own or shared. It is imported in the
  /// way that <see cref="NormalMaps"/> explains.
  /// </summary>
  /// <param name="isShared">Whether the material is shared.</param>
  /// <param name="isNewMaterial">Whether the normal map is there before the material.</param>
  [Theory]
  [InlineData(false, true)]
  [InlineData(false, false)]
  [InlineData(true, true)]
  [InlineData(true, false)]
  public void Plan_NormalMap_GetsIntoMaterial(bool isShared, bool isNewMaterial)
  {
    // Arrange
    using var repo = new TestRepo();
    if (isShared) SetSlots(repo, "body");
    MaterialPlace place = isShared ? repo.Paths.SharedMaterial(TestRepo.Wood) : repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    TestRepo.Write(place.Color.File, [0]);
    if (isNewMaterial) TestRepo.Write(place.Normal.File, [0]);
    if (isShared) CreateWood(repo);
    repo.UpdateAssets();
    string id = AssetReader.ReadMaterial(place.AssetFile).Id;

    // Act
    TestRepo.Write(place.Normal.File, [0]);
    repo.UpdateAssets();

    // Assert
    MaterialAssetInfo material = AssetReader.ReadMaterial(place.AssetFile);
    Assert.Equal(id, material.Id);
    Assert.True(material.HasNormalMap);
    Assert.True(material.IsTintable);
    TextureAssetInfo texture = AssetReader.ReadTexture(place.Normal.TextureFile);
    Assert.True(texture.IsRightNormalMap);
    Assert.False(AssetReader.ReadTexture(place.Color.TextureFile).IsRightNormalMap);
    Assert.Contains($"{texture.Id}:{place.Normal.Url}", File.ReadAllText(place.AssetFile));
    Assert.Contains("InvertY: false", File.ReadAllText(place.Normal.TextureFile));
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>
  /// Specular, metal, roughness and occlusion maps get into the material as plain numbers, also when it exists already.
  /// </summary>
  /// <param name="isMetal">Whether the reflection comes from a metal map instead of a specular map.</param>
  /// <param name="isNewMaterial">Whether the maps are there before the material.</param>
  [Theory]
  [InlineData(false, true)]
  [InlineData(false, false)]
  [InlineData(true, true)]
  [InlineData(true, false)]
  public void Plan_SurfaceMaps_GetIntoMaterial(bool isMetal, bool isNewMaterial)
  {
    // Arrange
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    ImagePlace reflection = isMetal ? own.Metal : own.Specular;
    repo.ExportChair("body");
    TestRepo.Write(own.Color.File, [0]);
    if (!isNewMaterial) repo.UpdateAssets();
    string? id = isNewMaterial ? null : AssetReader.ReadMaterial(own.AssetFile).Id;

    // Act
    ImagePlace[] images = [reflection, own.Roughness, own.Occlusion];
    foreach (ImagePlace image in images) TestRepo.Write(image.File, [0]);
    repo.UpdateAssets();

    // Assert
    MaterialAssetInfo material = AssetReader.ReadMaterial(own.AssetFile);
    if (id != null) Assert.Equal(id, material.Id);
    Assert.Equal((!isMetal, isMetal, true, true), (material.HasSpecularMap, material.HasMetalMap, material.HasRoughnessMap, material.HasOcclusionMap));
    Assert.True(material.IsTintable);
    string text = File.ReadAllText(own.AssetFile);
    foreach (ImagePlace image in images)
    {
      TextureAssetInfo texture = AssetReader.ReadTexture(image.TextureFile);
      Assert.True(texture.HasPlainNumbers);
      Assert.Contains($"{texture.Id}:{image.Url}", text);
    }
    Assert.False(AssetReader.ReadTexture(own.Color.TextureFile).HasPlainNumbers);
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>A shared material can be damaged, whether it is new or lacked that. It is added once, and changes nothing else.</summary>
  [Fact]
  public void Plan_SharedMaterial_CanBeDamaged()
  {
    // Arrange, Act: A new one.
    using var repo = new TestRepo();
    SetSlots(repo, "body");
    MaterialPlace place = repo.Paths.SharedMaterial(TestRepo.Wood);
    repo.ExportChair("body");
    TestRepo.Write(place.Color.File, [0]);
    CreateWood(repo);
    repo.UpdateAssets();

    // Assert
    string expected = File.ReadAllText(place.AssetFile);
    Assert.Contains(WearLine, expected);
    Assert.False(AssetReader.ReadMaterial(place.AssetFile).LacksWear);
    Assert.Empty(repo.PlanAssets());

    // Arrange: An older one without it.
    TestRepo.Replace(place.AssetFile, WearLine, string.Empty);
    Assert.True(AssetReader.ReadMaterial(place.AssetFile).LacksWear);

    // Act
    AssetChange change = Assert.Single(repo.UpdateAssets());

    // Assert
    Assert.Equal((place.AssetFile, "gets wear and corruption"), (change.File, change.What));
    Assert.Equal(expected, File.ReadAllText(place.AssetFile));
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>
  /// A material with an opacity in the catalog is transparent, with the numbers of the catalog. It gets the setting for wear on
  /// glass instead of the one for opaque surfaces. The slots that get it cast no shadow, others do.
  /// </summary>
  /// <param name="isNewModel">Whether the model gets its asset after the material.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_MaterialWithOpacity_IsGlass(bool isNewModel)
  {
    // Arrange
    ThmAsset chair = TestCatalogs.ChairAsset("frame", "glass");
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, chair with { MaterialSlots = [chair.MaterialSlots[0] with { Material = "test.metal" }, chair.MaterialSlots[1]] }))
      .With((MaterialNumbers.OpacityParameter, "0.85"), (MaterialNumbers.RoughnessParameter, "0.6"));
    data = data with { Materials = new Dictionary<string, ThmMaterial>(data.Materials) { ["test.metal"] = new() } };
    using var repo = new TestRepo(data);
    MaterialPlace place = repo.Paths.SharedMaterial(TestRepo.Wood);
    repo.ExportChair("frame", "glass");
    if (!isNewModel) repo.UpdateAssets();

    // Act
    CreateWood(repo);
    repo.UpdateAssets();

    // Assert: The material.
    string text = Squeezed(place.AssetFile);
    Assert.Contains("Transparency: !MaterialTransparencyBlendFeature Alpha: !ComputeFloat Value: 0.85 Tint: !ComputeColor Value: {R: 1.0, G: 1.0, B: 1.0, A: 1.0}", text);
    Assert.Contains("GlossinessMap: !ComputeFloat Value: 0.4 ", text);
    Assert.Contains(GlassWearLine, text);
    Assert.DoesNotContain(WearLine, text);
    MaterialAssetInfo info = AssetReader.ReadMaterial(place.AssetFile);
    Assert.Equal((true, 0.85f, false, true, false), (info.IsTransparent, info.Opacity, info.IsFrosted, info.IsTintable, info.LacksWear));

    // Assert: The slots.
    string[] slots = Squeezed(repo.Paths.AssetFile(TestRepo.Chair)).Split("Name: ")[1..];
    Assert.Equal(["frame", "glass"], slots.Select(slot => slot.Split(' ')[0]));
    Assert.Equal([false, true], slots.Select(slot => slot.Contains("IsShadowCaster: false")));
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>
  /// Glass that was made before it could wear out gets the setting for it, once, frosted or not, and nothing else changes. Without it, the
  /// material counts as one that can't be damaged.
  /// </summary>
  /// <param name="isFrosted">Whether it blurs what is behind it.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_OlderGlass_CanWearOut(bool isFrosted)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("glass"))).With((MaterialNumbers.OpacityParameter, "0.7"));
    if (isFrosted) data = data.With((MaterialNumbers.FrostParameter, "0.4"));
    using var repo = new TestRepo(data);
    string file = repo.Paths.SharedMaterial(TestRepo.Wood).AssetFile;
    CreateWood(repo);
    repo.UpdateAssets();
    string expected = File.ReadAllText(file);
    TestRepo.Replace(file, GlassWearLine, string.Empty);
    Assert.True(AssetReader.ReadMaterial(file).LacksWear);

    // Act
    AssetChange change = Assert.Single(repo.UpdateAssets());

    // Assert
    Assert.Equal((file, "gets wear"), (change.File, change.What));
    Assert.Equal(expected, File.ReadAllText(file));
    Assert.False(AssetReader.ReadMaterial(file).LacksWear);
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>
  /// Frosted glass blurs with the number of the catalog, also when the catalog says so only after the material was made. A number that
  /// was set in Game Studio stays.
  /// </summary>
  /// <param name="isNewMaterial">Whether the catalog says so before the material is made.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_MaterialWithFrost_Blurs(bool isNewMaterial)
  {
    // Arrange
    ThmAssets clear = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("glass"))).With((MaterialNumbers.OpacityParameter, "0.7"));
    ThmAssets frosted = clear.With((MaterialNumbers.FrostParameter, "0.4"));
    using var repo = new TestRepo(isNewMaterial ? frosted : clear);
    string file = repo.Paths.SharedMaterial(TestRepo.Wood).AssetFile;
    CreateWood(repo);
    MaterialAssetInfo before = AssetReader.ReadMaterial(file);

    // Act
    repo.SetCatalog(frosted);
    repo.UpdateAssets();

    // Assert: It blurs, and is the same material otherwise.
    Assert.Equal(isNewMaterial, before.IsFrosted);
    Assert.Equal(before with { IsFrosted = true, Frost = 0.4f }, AssetReader.ReadMaterial(file));
    Assert.Contains("Emissive: !FrostFeature Frost: !ComputeFloat Value: 0.4 ", Squeezed(file));

    // Act, Assert: Another number stays.
    TestRepo.Replace(file, "Value: 0.4", "Value: 0.6");
    Assert.Empty(repo.PlanAssets());
    Assert.Equal(0.6f, AssetReader.ReadMaterial(file).Frost);
  }

  /// <summary>
  /// A material with glow in the catalog glows in its own color, also when the catalog says so only after the material was made. Its glow
  /// has the picture of its color map. A shared one can be damaged, that of a single model can't. A number set in Game Studio stays.
  /// </summary>
  /// <param name="isNewMaterial">Whether the catalog says so before the material is made.</param>
  /// <param name="isShared">Whether the material is shared.</param>
  /// <param name="hasColorMap">Whether it has a color map. The own material of a model always has one here, or it would not be made.</param>
  [Theory]
  [InlineData(true, true, true)]
  [InlineData(true, true, false)]
  [InlineData(false, true, true)]
  [InlineData(false, true, false)]
  [InlineData(true, false, true)]
  [InlineData(false, false, true)]
  public void Plan_MaterialWithGlow_GlowsInItsColor(bool isNewMaterial, bool isShared, bool hasColorMap)
  {
    // Arrange
    ThmAssets dark = TestCatalogs.Data(isShared ? TestCatalogs.Wood : null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    ThmAssets glowing = dark.With((MaterialNumbers.GlowParameter, "0.6"));
    using var repo = new TestRepo(isNewMaterial ? glowing : dark);
    MaterialPlace place = isShared ? repo.Paths.SharedMaterial(TestRepo.Wood) : repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    if (hasColorMap) TestRepo.Write(place.Color.File, [0]);
    if (isShared) CreateWood(repo);
    repo.UpdateAssets();
    MaterialAssetInfo before = AssetReader.ReadMaterial(place.AssetFile);

    // Act
    repo.SetCatalog(glowing);
    repo.UpdateAssets();

    // Assert: It glows, and is the same material otherwise.
    MaterialAssetInfo after = AssetReader.ReadMaterial(place.AssetFile);
    Assert.Equal(isNewMaterial, before.Glow != null);
    Assert.Equal(before with { Glow = 0.6f, LacksWear = false }, after);
    Assert.False(after.HasEmissiveMap);
    string text = Squeezed(place.AssetFile);
    string feature = isShared ? "!GlowingWearFeature" : "!MaterialEmissiveMapFeature";
    Assert.Contains($"Emissive: {feature} EmissiveMap: {(hasColorMap ? "!ComputeBinaryColor Operator: Multiply" : "!ComputeColor")}", text);
    Assert.Contains("Intensity: !ComputeFloat Value: 24.0", text);
    if (hasColorMap) Assert.Equal(2, text.Split($"{AssetReader.ReadTexture(place.Color.TextureFile).Id}:{place.Color.Url}").Length - 1);
    Assert.DoesNotContain(WearLine, text);
    Assert.Empty(repo.PlanAssets());

    // Act, Assert: Another number stays.
    TestRepo.Replace(place.AssetFile, "Value: 24.0", "Value: 32.0");
    Assert.Empty(repo.PlanAssets());
    Assert.Equal(0.8f, AssetReader.ReadMaterial(place.AssetFile).Glow);
  }

  /// <summary>
  /// A transparent material with glow in the catalog glows, also when the catalog says so only after the material was made. What glows does
  /// the damage as well, so it gets no setting for the wear of glass, or loses the one it has: it would be damaged twice.
  /// </summary>
  /// <param name="isNewMaterial">Whether the catalog says so before the material is made.</param>
  /// <param name="isShared">Whether the material is shared. That of a single model can't be damaged.</param>
  [Theory]
  [InlineData(true, true)]
  [InlineData(false, true)]
  [InlineData(true, false)]
  [InlineData(false, false)]
  public void Plan_TransparentMaterialWithGlow_GlowsAndIsDamagedOnce(bool isNewMaterial, bool isShared)
  {
    // Arrange
    ThmAssets dark = TestCatalogs.Data(isShared ? TestCatalogs.Wood : null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).With((MaterialNumbers.OpacityParameter, "0.85"));
    ThmAssets glowing = dark.With((MaterialNumbers.GlowParameter, "0.6"));
    using var repo = new TestRepo(isNewMaterial ? glowing : dark);
    MaterialPlace place = isShared ? repo.Paths.SharedMaterial(TestRepo.Wood) : repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    TestRepo.Write(place.Color.File, [0]);
    if (isShared) CreateWood(repo);
    repo.UpdateAssets();
    Assert.Equal(isShared && !isNewMaterial, Squeezed(place.AssetFile).Contains(GlassWearLine));

    // Act
    repo.SetCatalog(glowing);
    repo.UpdateAssets();

    // Assert
    MaterialAssetInfo info = AssetReader.ReadMaterial(place.AssetFile);
    Assert.Equal((true, 0.85f, 0.6f, false, !isShared), (info.IsTransparent, info.Opacity, info.Glow, info.IsFrosted, info.LacksWear));
    string text = Squeezed(place.AssetFile);
    Assert.Contains($"Emissive: {(isShared ? "!GlowingWearFeature" : "!MaterialEmissiveMapFeature")} EmissiveMap: !ComputeBinaryColor", text);
    Assert.DoesNotContain(GlassWearLine, text);
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>
  /// The editor couldn't draw a material that can be damaged and has no relief at all, so an even one gets a flat relief, also when it
  /// exists already. That is no normal map, and one that is added later takes its place.
  /// </summary>
  [Fact]
  public void Plan_EvenSharedMaterial_GetsFlatRelief()
  {
    // Arrange, Act: A new one.
    using var repo = new TestRepo();
    SetSlots(repo, "body");
    MaterialPlace place = repo.Paths.SharedMaterial(TestRepo.Wood);
    repo.ExportChair("body");
    CreateWood(repo);
    repo.UpdateAssets();

    // Assert
    const string relief = "Surface: !MaterialNormalMapFeature NormalMap: !ComputeColor Value: {R: 0.0, G: 0.0, B: 1.0, A: 1.0} ScaleAndBias: false";
    Assert.Contains(relief, Squeezed(place.AssetFile));
    MaterialAssetInfo even = AssetReader.ReadMaterial(place.AssetFile);
    Assert.Equal((false, false), (even.HasNormalMap, even.LacksWear));

    // Act, Assert: An older one without it can't be damaged, until it gets it.
    string text = File.ReadAllText(place.AssetFile);
    int start = text.IndexOf("    Surface:", StringComparison.Ordinal), end = text.IndexOf("    MicroSurface:", StringComparison.Ordinal);
    File.WriteAllText(place.AssetFile, text.Remove(start, end - start));
    Assert.True(AssetReader.ReadMaterial(place.AssetFile).LacksWear);
    repo.UpdateAssets();
    Assert.Equal(text, File.ReadAllText(place.AssetFile));
    Assert.Empty(repo.PlanAssets());

    // Act, Assert: A normal map is added.
    TestRepo.Write(place.Normal.File, [0]);
    repo.UpdateAssets();
    Assert.True(AssetReader.ReadMaterial(place.AssetFile).HasNormalMap);
    Assert.DoesNotContain(relief, Squeezed(place.AssetFile));
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>A material that is metal by a number reflects its surroundings in its own color, like one with an image for that.</summary>
  /// <param name="metal">Metalness; null for none.</param>
  /// <param name="isTinted">Whether its reflection has its own color.</param>
  [Theory]
  [InlineData("1", true)]
  [InlineData("0", false)]
  [InlineData(null, false)]
  public void Plan_MaterialWithMetalNumber_IsMetal(string? metal, bool isTinted)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    using var repo = new TestRepo(metal == null ? data : data.With((MaterialNumbers.MetalParameter, metal)));
    string file = repo.Paths.SharedMaterial(TestRepo.Wood).AssetFile;

    // Act
    CreateWood(repo);

    // Assert
    MaterialAssetInfo info = AssetReader.ReadMaterial(file);
    Assert.Equal((float.Parse(metal ?? "0"), false), (info.Metal, info.HasMetalMap));
    Assert.Equal(isTinted, File.ReadAllText(file).Contains("!TintedEnvironment"));
  }

  /// <summary>Images that cover less than 1 m are scaled in every place of the material, so that texture coordinates stay meters. An older material gets it, too.</summary>
  /// <param name="isNewMaterial">Whether the catalog says so before the material is made.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_MaterialWithRepeat_ScalesAllImages(bool isNewMaterial)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    ThmAssets fine = data.With((MaterialNumbers.RepeatParameter, "0.25"));
    using var repo = new TestRepo(isNewMaterial ? fine : data);
    MaterialPlace place = repo.Paths.SharedMaterial(TestRepo.Wood);
    ImagePlace[] images = [place.Color, place.Normal, place.Metal, place.Roughness, place.Occlusion];
    foreach (ImagePlace image in images) TestRepo.Write(image.File, [0]);

    // Act
    CreateWood(repo);
    if (!isNewMaterial)
    {
      Assert.Equal(1f, AssetReader.ReadMaterial(place.AssetFile).Repeat);
      repo.SetCatalog(fine);
      repo.UpdateAssets();
    }

    // Assert
    Assert.Equal(0.25f, AssetReader.ReadMaterial(place.AssetFile).Repeat);
    Assert.Equal(images.Length, File.ReadAllText(place.AssetFile).Split("Scale: {X: 4.0, Y: 4.0}").Length - 1);
  }

  /// <summary>A print lies over the color of its material, and its colors aren't multiplied by the opacity. Any other image is tinted.</summary>
  /// <param name="isPrinted">Whether the catalog says that it is printed.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void PlanMaterial_OfAPrint_LiesOverTheColor(bool isPrinted)
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body")));
    using var repo = new TestRepo(data.With((MaterialNumbers.PrintedParameter, isPrinted ? "true" : "false")));
    MaterialPlace place = repo.Paths.SharedMaterial(TestRepo.Wood);
    TestRepo.Write(place.Color.File, [0]);

    // Act
    CreateWood(repo);

    // Assert: The editor can set the color of both, and damage both.
    MaterialAssetInfo info = AssetReader.ReadMaterial(place.AssetFile);
    Assert.Equal((isPrinted, true, true, false), (info.IsPrinted, info.IsTintable, info.IsTextured, info.LacksWear));
    Assert.Equal(isPrinted, AssetReader.ReadTexture(place.Color.TextureFile).IsRightForPrint);
    Assert.Contains($"DiffuseMap: !ComputeBinaryColor Operator: {(isPrinted ? "Over LeftChild: !ComputeColor" : "Multiply LeftChild: !ComputeTextureColor")}", Squeezed(place.AssetFile));
  }

  /// <summary>Glow and damage take the same place in a material. An image for glow wins, also when it is added later.</summary>
  /// <param name="isNewMaterial">Whether the image is there before the material.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_SharedMaterialThatGlows_CannotBeDamaged(bool isNewMaterial)
  {
    // Arrange
    using var repo = new TestRepo();
    SetSlots(repo, "body");
    MaterialPlace place = repo.Paths.SharedMaterial(TestRepo.Wood);
    repo.ExportChair("body");
    if (!isNewMaterial) CreateWood(repo);

    // Act
    TestRepo.Write(place.Emissive.File, [0]);
    if (isNewMaterial) CreateWood(repo);
    repo.UpdateAssets();

    // Assert
    MaterialAssetInfo material = AssetReader.ReadMaterial(place.AssetFile);
    Assert.Equal((true, false), (material.HasEmissiveMap, material.LacksWear));
    Assert.DoesNotContain(WearLine, File.ReadAllText(place.AssetFile));
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>The material of a single model can't be damaged: its images aren't laid out in meters.</summary>
  [Fact]
  public void Plan_OwnMaterial_CannotBeDamaged()
  {
    // Arrange
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    TestRepo.Write(own.Color.File, [0]);

    // Act
    repo.UpdateAssets();

    // Assert
    Assert.DoesNotContain(WearLine, File.ReadAllText(own.AssetFile));
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>An emissive map gets into the material as a color image, also when the material exists already. Without one nothing glows.</summary>
  /// <param name="isNewMaterial">Whether the map is there before the material.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_EmissiveMap_GetsIntoMaterial(bool isNewMaterial)
  {
    // Arrange
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    TestRepo.Write(own.Color.File, [0]);
    if (!isNewMaterial)
    {
      repo.UpdateAssets();
      Assert.False(AssetReader.ReadMaterial(own.AssetFile).HasEmissiveMap);
    }

    // Act
    TestRepo.Write(own.Emissive.File, [0]);
    repo.UpdateAssets();

    // Assert
    Assert.True(AssetReader.ReadMaterial(own.AssetFile).HasEmissiveMap);
    TextureAssetInfo texture = AssetReader.ReadTexture(own.Emissive.TextureFile);
    Assert.False(texture.HasPlainNumbers);
    string text = File.ReadAllText(own.AssetFile).ReplaceLineEndings("\n");
    Assert.Contains($"{texture.Id}:{own.Emissive.Url}", text);
    Assert.Contains("Intensity: !ComputeFloat\n            Value: 5.0", text);
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>A glow that was set in Game Studio stays.</summary>
  [Fact]
  public void Plan_GlowSetInGameStudio_Stays()
  {
    // Arrange: A finished glowing material, made weaker by hand.
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    foreach (ImagePlace image in new[] { own.Color, own.Emissive }) TestRepo.Write(image.File, [0]);
    repo.UpdateAssets();
    TestRepo.Replace(own.AssetFile, "Value: 5.0", "Value: 1.25");

    // Act: The material is written again.
    TestRepo.Write(own.Normal.File, [0]);
    repo.UpdateAssets();

    // Assert
    MaterialAssetInfo material = AssetReader.ReadMaterial(own.AssetFile);
    Assert.True(material.HasNormalMap);
    Assert.True(material.HasEmissiveMap);
    Assert.Contains("Value: 1.25", File.ReadAllText(own.AssetFile));
  }

  /// <summary>Without maps, metalness and roughness are numbers: not metal and rather rough.</summary>
  [Fact]
  public void PlanMaterial_WithoutMaps_HasNumbers()
  {
    // Arrange
    using var repo = new TestRepo();

    // Act
    CreateWood(repo);

    // Assert
    string text = File.ReadAllText(repo.Paths.AssetFile(TestRepo.Wood)).ReplaceLineEndings("\n");
    Assert.Contains("MetalnessMap: !ComputeFloat\n            Value: 0.0", text);
    Assert.Contains("GlossinessMap: !ComputeFloat\n            Value: 0.3", text);
    MaterialAssetInfo material = AssetReader.ReadMaterial(repo.Paths.AssetFile(TestRepo.Wood));
    Assert.Equal((false, false, false, false), (material.HasSpecularMap, material.HasMetalMap, material.HasRoughnessMap, material.HasOcclusionMap));
    Assert.False(material.IsTextured);
  }

  /// <summary>A material without any reflection, as earlier versions of the tool made it, gets all that a specular or roughness map needs.</summary>
  /// <param name="isRoughness">Whether the roughness map is added, otherwise the specular map.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Plan_MapForMattMaterial_AddsWhatItNeeds(bool isRoughness)
  {
    // Arrange: Everything from the roughness to the end of the reflection removed.
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    TestRepo.Write(own.Color.File, [0]);
    repo.UpdateAssets();
    string text = File.ReadAllText(own.AssetFile);
    int start = text.IndexOf("    MicroSurface:", StringComparison.Ordinal), diffuse = text.IndexOf("    Diffuse:", StringComparison.Ordinal);
    int specular = text.IndexOf("    Specular:", StringComparison.Ordinal), end = text.IndexOf("    Overrides:", StringComparison.Ordinal);
    Assert.True(start < diffuse && diffuse < specular && specular < end);
    File.WriteAllText(own.AssetFile, text[..start] + text[diffuse..specular] + text[end..]);
    Assert.DoesNotContain("Specular", File.ReadAllText(own.AssetFile));

    // Act
    TestRepo.Write((isRoughness ? own.Roughness : own.Specular).File, [0]);
    repo.UpdateAssets();

    // Assert
    string completed = File.ReadAllText(own.AssetFile);
    Assert.Contains("MicroSurface: !MaterialGlossinessMapFeature", completed);
    Assert.Contains("SpecularModel: !MaterialSpecularMicrofacetModelFeature", completed);
    Assert.Contains(isRoughness ? "Specular: !MaterialMetalnessMapFeature" : "Specular: !MaterialSpecularMapFeature", completed);
    MaterialAssetInfo material = AssetReader.ReadMaterial(own.AssetFile);
    Assert.Equal((!isRoughness, isRoughness), (material.HasSpecularMap, material.HasRoughnessMap));
  }

  /// <summary>Reflection and occlusion that were set in Game Studio stay.</summary>
  [Fact]
  public void Plan_MapsSetInGameStudio_Stay()
  {
    // Arrange: Settings of a finished material, changed by hand.
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    foreach (ImagePlace image in new[] { own.Color, own.Specular, own.Occlusion }) TestRepo.Write(image.File, [0]);
    repo.UpdateAssets();
    TestRepo.Replace(own.AssetFile, "CavityMap: null", "CavityMap: !ComputeFloat\r\n            Value: 0.5");
    TestRepo.Replace(own.AssetFile, "R: 0.31330416, G: 0.31330416, B: 0.31330416", "R: 0.5, G: 0.5, B: 0.5");
    string before = File.ReadAllText(own.AssetFile);

    // Act
    TestRepo.Write(own.Normal.File, [0]);
    repo.UpdateAssets();

    // Assert: Only the normal map is new.
    string after = File.ReadAllText(own.AssetFile);
    Assert.NotEqual(before, after);
    int specular = before.IndexOf("    Specular:", StringComparison.Ordinal);
    Assert.EndsWith(before[specular..], after);
  }

  /// <summary>A new material with a metal map gets the editor's own reflection for metal (<c>TintedEnvironment</c>), any other one that of Stride.</summary>
  /// <param name="isMetal">Whether the reflection comes from a metal map instead of a specular map.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Plan_NewMaterial_TintsReflectionOfMetal(bool isMetal)
  {
    // Arrange
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    foreach (ImagePlace image in new[] { own.Color, isMetal ? own.Metal : own.Specular }) TestRepo.Write(image.File, [0]);

    // Act
    repo.UpdateAssets();

    // Assert
    Assert.Contains($"Environment: !{(isMetal ? TintedEnvironmentTag : StrideEnvironmentTag)} {{}}", File.ReadAllText(own.AssetFile));
    Assert.Empty(repo.PlanAssets());
  }

  /// <summary>The reflection of metal is known and stays when the material is saved again, also when another one was set in Game Studio.</summary>
  /// <param name="environment">What the material has.</param>
  [Theory]
  [InlineData(TintedEnvironmentTag)]
  [InlineData(StrideEnvironmentTag)]
  public void Plan_EnvironmentOfMetal_Stays(string environment)
  {
    // Arrange: A metal material, with what the tool chose or with something else.
    using var repo = new TestRepo();
    MaterialPlace own = repo.Paths.OwnMaterial(TestRepo.Chair, "body")!;
    repo.ExportChair("body");
    foreach (ImagePlace image in new[] { own.Color, own.Metal }) TestRepo.Write(image.File, [0]);
    repo.UpdateAssets();
    if (environment != TintedEnvironmentTag) TestRepo.Replace(own.AssetFile, $"Environment: !{TintedEnvironmentTag} {{}}", $"Environment: !{environment} {{}}");
    Assert.Empty(repo.PlanAssets());
    string before = File.ReadAllText(own.AssetFile);

    // Act: The tool has to save it.
    TestRepo.Write(own.Normal.File, [0]);
    repo.UpdateAssets();

    // Assert: Only the normal map is new.
    string after = File.ReadAllText(own.AssetFile);
    Assert.NotEqual(before, after);
    int specular = before.IndexOf("    Specular:", StringComparison.Ordinal);
    Assert.Contains($"Environment: !{environment} {{}}", before[specular..]);
    Assert.EndsWith(before[specular..], after);
  }

  /// <summary>A slot that has a material keeps it, because it may have been set in Game Studio.</summary>
  [Fact]
  public void Plan_SlotWithMaterial_KeepsIt()
  {
    // Arrange
    using var repo = new TestRepo();
    repo.ExportChair("body");
    repo.UpdateAssets();
    const string other = "Material: 3bf069a5-538f-5198-b003-f0b50e3cbc16:Other/thing";
    TestRepo.Replace(repo.Paths.AssetFile(TestRepo.Chair), "Material: null", other);
    TestRepo.Write(repo.Paths.OwnMaterial(TestRepo.Chair, "body")!.Color.File, [0]);

    // Act
    repo.UpdateAssets();

    // Assert
    Assert.EndsWith(other, SlotTexts(repo)["body"]);
  }

  /// <summary>Changed slots leave the ids and everything set in Game Studio alone, and the line endings too.</summary>
  [Fact]
  public void Plan_ChangedSlots_KeepsTheRest()
  {
    // Arrange: Settings as made in Game Studio, in a file with other line endings.
    using var repo = new TestRepo();
    CreateWood(repo);
    SetSlots(repo, "seat", "legs");
    repo.ExportChair("seat", "legs");
    repo.UpdateAssets();
    string file = repo.Paths.AssetFile(TestRepo.Chair);
    File.WriteAllText(file, File.ReadAllText(file).ReplaceLineEndings("\n"));
    TestRepo.Replace(file, "PivotPosition: {X: 0.0, Y: 0.0, Z: 0.0}", "PivotPosition: {X: 0.0, Y: 1.5, Z: 0.0}");
    TestRepo.Replace(file, "Tags: []", "Tags:\n    - mine");
    Dictionary<string, string> before = SlotTexts(repo);
    string id = AssetReader.ReadModel(file).Id;

    // Act: One renamed, another order.
    SetSlots(repo, "feet", "seat");
    AssetChange change = Assert.Single(repo.UpdateAssets());

    // Assert
    Assert.Contains("\"legs\" renamed to \"feet\"", change.What);
    ModelAssetInfo asset = AssetReader.ReadModel(file);
    Assert.Equal(["feet", "seat"], asset.Slots);
    Assert.Equal(id, asset.Id);
    string text = File.ReadAllText(file);
    Assert.DoesNotContain("\r", text);
    Assert.Contains("Y: 1.5", text);
    Assert.Contains("- mine", text);
    Dictionary<string, string> after = SlotTexts(repo);
    Assert.Equal(before["seat"], after["seat"]);
    Assert.Equal(before["legs"].Replace("legs", "feet"), after["feet"]);

    // Act, Assert: One removed.
    SetSlots(repo, "seat");
    Assert.Equal("slot \"feet\" removed", Assert.Single(repo.UpdateAssets()).What);
    Assert.Equal(before["seat"], Assert.Single(SlotTexts(repo)).Value);
  }

  /// <summary>A material can be tinted, with and without a texture.</summary>
  /// <param name="hasImage">Whether there is an image.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void PlanMaterial_IsTintable(bool hasImage)
  {
    // Arrange
    using var repo = new TestRepo();
    if (hasImage) TestRepo.Write(repo.Paths.SharedMaterial(TestRepo.Wood).Color.File, [0]);

    // Act
    CreateWood(repo);

    // Assert
    MaterialAssetInfo material = AssetReader.ReadMaterial(repo.Paths.AssetFile(TestRepo.Wood));
    Assert.True(material.IsTintable);
    Assert.Equal(hasImage, material.IsTextured);
    Assert.Equal(hasImage, File.Exists(repo.Paths.SharedMaterial(TestRepo.Wood).Color.TextureFile));
    if (!hasImage) return;
    TextureAssetInfo texture = AssetReader.ReadTexture(repo.Paths.SharedMaterial(TestRepo.Wood).Color.TextureFile);
    Assert.Equal(repo.Paths.SharedMaterial(TestRepo.Wood).Color.File, texture.Source);
    Assert.Contains($"{texture.Id}:{TestRepo.Wood.UrlOf("plain_color")}", File.ReadAllText(repo.Paths.AssetFile(TestRepo.Wood)));
  }

  /// <summary>An existing material belongs to the user.</summary>
  [Fact]
  public void PlanMaterial_Existing_IsRefused()
  {
    // Arrange
    using var repo = new TestRepo();
    CreateWood(repo);

    // Act, Assert
    Assert.Throws<AssetGenException>(() => new AssetPlanner(repo.Paths).PlanMaterial(TestRepo.Wood, MaterialNumbers.None));
  }

  /// <summary>
  /// A file that can't be read completely stops the plan with its path. Stride reads it without an error and leaves something out,
  /// which would be lost after saving.
  /// </summary>
  /// <param name="old">Text of the file.</param>
  /// <param name="replacement">Text that makes it wrong.</param>
  [Theory]
  [InlineData("Id: ", "Id: x")]
  [InlineData("ScaleImport: 0.5", "ScaleImport: half")]
  [InlineData("Tags: []", "<<<<<<< HEAD")]
  public void Plan_BrokenAsset_IsRefused(string old, string replacement)
  {
    // Arrange
    using var repo = new TestRepo();
    repo.ExportChair("body");
    repo.UpdateAssets();
    string file = repo.Paths.AssetFile(TestRepo.Chair);
    TestRepo.Replace(file, "Skeleton: null", "ScaleImport: 0.5\r\nSkeleton: null");
    Assert.Empty(repo.PlanAssets());

    // Act
    TestRepo.Replace(file, old, replacement);

    // Assert
    Assert.Contains("chair.sdm3d", Assert.Throws<AssetGenException>(repo.PlanAssets).Message);
  }
}
