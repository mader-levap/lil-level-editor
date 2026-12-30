using System.Buffers.Binary;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Tests for <see cref="ModelUrls"/>.
/// </summary>
public sealed class ModelUrlsTests
{
  /// <summary>File that marks the repository's root folder.</summary>
  private const string SolutionFile = "LostInLimbo.LevelEditor.slnx";

  /// <summary>
  /// An asset is named after the last part of its id.
  /// </summary>
  [Fact]
  public void TryGet_Id_GivesUrl()
  {
    // Act + Assert
    Assert.True(ModelUrls.TryGetModel("AdvPlaceholder", "props/debug/chair", out string? model));
    Assert.Equal("Game/AdvPlaceholder/Models/props/debug/chair/chair", model);
    Assert.True(ModelUrls.TryGetMaterial("Home", "wood", out string? material));
    Assert.Equal("Game/Home/Materials/wood/wood", material);
  }

  /// <summary>
  /// Anything else than parts of small letters, digits and underscores is refused, so that no id leads out of the folder.
  /// </summary>
  /// <param name="id">The wrong id.</param>
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("/chair")]
  [InlineData("chair/")]
  [InlineData("props//chair")]
  [InlineData("../chair")]
  [InlineData("props\\chair")]
  [InlineData("Props/chair")]
  [InlineData("chair.glb")]
  [InlineData("chair\n")]
  public void TryGet_NoId_IsRefused(string? id)
  {
    // Act + Assert
    Assert.False(ModelUrls.TryGetModel("Home", id, out string? model));
    Assert.Null(model);
    Assert.False(ModelUrls.TryGetMaterial("Home", id, out string? material));
    Assert.Null(material);
  }

  /// <summary>
  /// Pictures of a lamp's light are where the asset tool puts them, in the size that the editor needs.
  /// </summary>
  [Fact]
  public void GetLightPicture_RealCatalogs_LeadsToTheAssets()
  {
    // Arrange
    DirectoryInfo? root = new(AppContext.BaseDirectory);
    while (root != null && !File.Exists(Path.Combine(root.FullName, SolutionFile))) root = root.Parent;
    Assert.True(root != null, "The repository was not found.");
    string game = Path.Combine(root.FullName, "LostInLimbo.LevelEditor.Game");
    string[] made = [.. Directory.EnumerateFiles(Path.Combine(game, "Resources", "Game"), "*_light*.png", SearchOption.AllDirectories)
      .Select(file => Path.ChangeExtension(Path.GetRelativePath(Path.Combine(game, "Resources"), file), null).Replace('\\', '/'))];

    // Act
    string[] known = [.. ThemeCatalogs.All.SelectMany(source => CatalogFiles.Load(source).Catalog!.Assets.Assets.Values
      .Where(asset => asset is { Light: not null, Model: not null })
      .SelectMany(asset => Enumerable.Range(0, asset.Variants.Count + 1)
        .Select(look => ModelUrls.TryGetModel(source.Folder, asset.Model, out string? url) ? ModelUrls.GetLightPicture(url, look) : string.Empty)))];

    // Assert
    Assert.NotEmpty(made);
    Assert.All(made, url =>
    {
      Assert.Contains(url, known);
      Assert.True(File.Exists(Path.Combine(game, "Assets", $"{url}.sdtex")), url);
      // Width and height follow 16 bytes after the beginning of a PNG.
      byte[] file = File.ReadAllBytes(Path.Combine(game, "Resources", $"{url}.png"));
      Assert.Equal(LampPicture.Width, BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(16)));
      Assert.Equal(LampPicture.Height, BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(20)));
    });
  }

  /// <summary>
  /// The asset tool writes the models of the real catalog to where the editor looks for them. A model without a file from Blender
  /// is one that nobody has made yet.
  /// </summary>
  [Fact]
  public void TryGetModel_RealCatalog_LeadsToTheAssets()
  {
    // Arrange
    DirectoryInfo? root = new(AppContext.BaseDirectory);
    while (root != null && !File.Exists(Path.Combine(root.FullName, SolutionFile))) root = root.Parent;
    Assert.True(root != null, "The repository was not found.");
    string game = Path.Combine(root.FullName, "LostInLimbo.LevelEditor.Game");
    ThemeCatalogSource source = ThemeCatalogs.Find(ThemeCatalogs.PlaceholderId)!;
    ThmAssets assets = CatalogFiles.Load(source).Catalog!.Assets;
    int found = 0;

    foreach (string id in assets.Assets.Values.Select(asset => asset.Model).OfType<string>())
    {
      // Act
      Assert.True(ModelUrls.TryGetModel(source.Folder, id, out string? url), id);

      // Assert
      if (!File.Exists(Path.Combine(game, "Resources", $"{url}.glb"))) continue;
      Assert.True(File.Exists(Path.Combine(game, "Assets", $"{url}.sdm3d")), url);
      found++;
    }
    Assert.True(found > 0, "No model was found, not even the chair.");
  }
}
