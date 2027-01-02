using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Glb;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Checks;

/// <summary>
/// Tests of <see cref="TextureChecks"/> and <see cref="ColorImage"/>.
/// </summary>
public class TextureChecksTests
{
  /// <summary>
  /// A model of upright squares and rectangles. Each has the whole image on it once.
  /// </summary>
  /// <param name="faces">Material, width and height in meters.</param>
  /// <returns>Model.</returns>
  private static GlbModel Model(params (string Material, float Width, float Height)[] faces)
  {
    var glb = new TestGlb();
    foreach ((string material, float width, float height) in faces)
      glb.Add([Vector3.Zero, new(width, 0f, 0f), new(width, 0f, height), new(0f, 0f, height)], null,
        [Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY], [0, 1, 2, 0, 2, 3], material);
    return GlbReader.Parse(glb.ToBytes());
  }

  /// <summary>
  /// Checks a model against 128 pixels per meter, or against a size.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="images">Images of the slot <c>body</c>.</param>
  /// <param name="stretch">Axes along which it is stretched.</param>
  /// <param name="wanted">Pixels per meter; null for none.</param>
  /// <param name="size">Width and height that the images should have; null for none.</param>
  /// <returns>Findings.</returns>
  private static IReadOnlyList<Finding> Check(GlbModel model, ColorImage[] images, string stretch = "None", int? wanted = 128, (int Width, int Height)? size = null) =>
    [.. TextureChecks.Check("chair.glb", model, Brief(stretch) with
    {
      TextureSize = size is { } sides ? Size(sides.Width, sides.Height) : null,
      TextureResolution = wanted is { } number ? new ModelLimit(number, "default of the catalog") : null,
    }, Mapped(images))];

  /// <summary>
  /// A size that an asset gives.
  /// </summary>
  /// <param name="width">Width.</param>
  /// <param name="height">Height.</param>
  /// <returns>Limit.</returns>
  private static SizeLimit Size(int width, int height) => new(new ThmPixelSize(width, height), "set for this asset");

  /// <summary>
  /// What the catalog says about a chair with the slots <c>body</c> and <c>legs</c>.
  /// </summary>
  /// <param name="stretch">Axes along which it is stretched.</param>
  /// <returns>Brief.</returns>
  private static AssetBrief Brief(string stretch = "None") =>
    TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body", "legs"))).Brief(TestCatalogs.Chair) with { Stretch = stretch };

  /// <summary>
  /// Images of the slot <c>body</c>.
  /// </summary>
  /// <param name="images">Images.</param>
  /// <returns>Slots.</returns>
  private static MappedSlots Mapped(ColorImage[] images)
  {
    var slots = new HashSet<string> { "body" };
    return new MappedSlots(slots, slots) { ColorImages = new Dictionary<string, IReadOnlyList<ColorImage>> { ["body"] = images } };
  }

  /// <summary>
  /// Images that cover less than 1 m are finer than others on purpose. The resolution of the catalog says nothing about them, so the asset has to say how
  /// large they are.
  /// </summary>
  [Fact]
  public void Check_WithRepeat_NeedsSizeOfItsOwn()
  {
    // Arrange: 1 m of the model shows the image once, or four times if it covers 0.25 m.
    GlbModel model = Model(("body", 1f, 1f));
    var image = new ColorImage("fine.png", 128, 128);
    AssetBrief brief = Brief() with { TextureResolution = new ModelLimit(128, "default of the catalog") };
    AssetBrief fine = brief with { Slots = [.. brief.Slots.Select(slot => slot with { Numbers = slot.Numbers with { Repeat = 0.25f } })] };
    AssetBrief sized = fine with { TextureResolution = null, TextureSize = Size(128, 128) };

    // Act, Assert
    Finding finding = Assert.Single(TextureChecks.Check("chair.glb", model, fine, Mapped([image])));
    Assert.False(finding.IsError, "only a warning");
    Assert.Equal("On \"body\", fine.png covers 0.25 m (\"repeat\"), so nothing in the catalog says how many pixels it should have. Give the asset a \"textureSize\".", finding.Message);
    Assert.Empty(TextureChecks.Check("chair.glb", model, sized, Mapped([image])));
    Assert.Empty(TextureChecks.Check("chair.glb", model, fine with { TextureResolution = null }, Mapped([image])));
    Assert.Contains(", 128 pixels per meter", Assert.Single(TextureChecks.Describe(model, brief, Mapped([image]))));
    Assert.Contains(", 512 pixels per meter", Assert.Single(TextureChecks.Describe(model, fine, Mapped([image]))));
  }

  /// <summary>
  /// With a size, an image of a shared material still has to lie on the model in meters. One that belongs to the model may lie on it in any way.
  /// </summary>
  /// <param name="side">Width and height of the model, which shows the image once, meters.</param>
  /// <param name="repeat">How many meters the image covers; null for the usual size.</param>
  /// <param name="isFine">Whether nothing is said about a shared material.</param>
  [Theory]
  [InlineData(1f, null, true)]
  [InlineData(1.4f, null, true)]
  [InlineData(2f, null, false)]
  [InlineData(0.5f, null, false)]
  [InlineData(1f, 0.25f, true)]
  [InlineData(2f, 0.25f, false)]
  public void Check_WithSize_SharedImagesLieInMeters(float side, float? repeat, bool isFine)
  {
    // Arrange: Texture coordinates go from 0 to 1, which stands for 1 m.
    GlbModel model = Model(("body", side, side));
    MappedSlots mapped = Mapped([new ColorImage("fine.png", 128, 128)]);
    AssetBrief own = Brief() with { TextureSize = Size(128, 128), TextureResolution = null };
    AssetBrief shared = own with { Slots = [.. own.Slots.Select(slot => slot with { Shared = "metal/fine", Numbers = slot.Numbers with { Repeat = repeat } })] };

    // Act
    Finding[] findings = [.. TextureChecks.Check("chair.glb", model, shared, mapped)];

    // Assert
    Assert.Empty(TextureChecks.Check("chair.glb", model, own, mapped));
    if (isFine) Assert.Empty(findings);
    else
    {
      Assert.False(Assert.Single(findings).IsError, "only a warning");
      Assert.Contains("Are the texture coordinates in meters?", findings[0].Message, StringComparison.Ordinal);
    }
  }

  /// <summary>
  /// A model whose slot <c>body</c> shows a picture of a texture set, which is 0.5 x 0.25 m.
  /// </summary>
  /// <param name="low">Lower left corner in the texture coordinates of Blender, meters.</param>
  /// <param name="high">Upper right corner.</param>
  /// <returns>Model.</returns>
  private static GlbModel Labelled(Vector2 low, Vector2 high)
  {
    var glb = new TestGlb();
    glb.Add([Vector3.Zero, new(0.5f, 0f, 0f), new(0.5f, 0f, 0.25f), new(0f, 0f, 0.25f)], null,
      [low, new(high.X, low.Y), high, new(low.X, high.Y)], [0, 1, 2, 0, 2, 3], "body");
    return GlbReader.Parse(glb.ToBytes());
  }

  /// <summary>What the catalog says about a chair whose slots have a texture set with 200 pixels per meter.</summary>
  private static AssetBrief LabelledBrief => new AssetCatalog(TestCatalogs.Theme,
    TestCatalogs.Data("paper/label", (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).WithTextureSet("test.wood")).Brief(TestCatalogs.Chair);

  /// <summary>A slot with a texture set needs an image of the right size, and texture coordinates within the picture.</summary>
  /// <param name="left">Left end of the texture coordinates, meters.</param>
  /// <param name="top">Upper end of the texture coordinates, meters.</param>
  /// <param name="width">Width of the image, pixels.</param>
  /// <param name="problem">Part of the error; null for none.</param>
  [Theory]
  [InlineData(0f, 0.25f, 256, null)]
  [InlineData(0.1f, 0.2f, 256, null)] // not all of the picture is shown
  [InlineData(-0.01f, 0.25f, 256, "-0.01, 0")]
  [InlineData(0f, 0.3f, 256, "0.5, 0.3")]
  [InlineData(0f, 0.25f, 512, "512 x 128 pixels, but the texture set test.label is for an image of 256 x 128")]
  public void Check_TextureSet_FitsImageAndModel(float left, float top, int width, string? problem)
  {
    // Act
    Finding[] findings = [.. TextureChecks.Check("chair.glb", Labelled(new Vector2(left, 0f), new Vector2(0.5f, top)), LabelledBrief, Mapped([new ColorImage("label.png", width, 128)]))];

    // Assert
    if (problem == null) Assert.Empty(findings);
    else
    {
      Assert.True(Assert.Single(findings).IsError);
      Assert.Contains(problem, findings[0].Message, StringComparison.OrdinalIgnoreCase);
    }
  }

  /// <summary>The resolution of a texture set is that of its pictures, not of the whole image. They may be finer than usual, but not coarser.</summary>
  /// <param name="wanted">Pixels per meter that the catalog wants.</param>
  /// <param name="isFine">Whether nothing is said.</param>
  [Theory]
  [InlineData(50, true)]
  [InlineData(300, true)]
  [InlineData(301, false)]
  public void Check_TextureSet_IsNotTooCoarse(int wanted, bool isFine)
  {
    // Arrange
    GlbModel model = Labelled(Vector2.Zero, new Vector2(0.5f, 0.25f));
    MappedSlots mapped = Mapped([new ColorImage("label.png", 256, 128)]);

    // Act
    Finding[] findings = [.. TextureChecks.Check("chair.glb", model, LabelledBrief with { TextureResolution = new ModelLimit(wanted, "default of the catalog") }, mapped)];

    // Assert
    Assert.Equal(isFine ? 0 : 1, findings.Length);
    Assert.All(findings, finding => Assert.False(finding.IsError, "only a warning"));
    Assert.Equal(["  body: label.png, 256 x 128, 200 pixels per meter"], TextureChecks.Describe(model, LabelledBrief, mapped));
  }

  /// <summary>With a size, width and height of the image count, exactly, and no resolution.</summary>
  /// <param name="width">Width of the image.</param>
  /// <param name="height">Height of the image.</param>
  /// <param name="wantedWidth">Width it should have.</param>
  /// <param name="wantedHeight">Height it should have.</param>
  /// <param name="isFine">Whether nothing is said.</param>
  [Theory]
  [InlineData(512, 512, 512, 512, true)]
  [InlineData(512, 64, 512, 512, false)]
  [InlineData(64, 512, 512, 512, false)]
  [InlineData(513, 512, 512, 512, false)]
  [InlineData(128, 128, 512, 512, false)]
  [InlineData(1024, 512, 1024, 512, true)]
  [InlineData(512, 1024, 1024, 512, false)]
  [InlineData(1024, 1024, 1024, 512, false)]
  [InlineData(1024, 256, 1024, 512, false)]
  public void Check_WithSize_ComparesBothSides(int width, int height, int wantedWidth, int wantedHeight, bool isFine)
  {
    // Act: On 1 square meter, 128 pixels would be the right resolution. Stretching makes no difference.
    IReadOnlyList<Finding> findings = Check(Model(("body", 1f, 1f)), [new ColorImage("a_color.png", width, height)], size: (wantedWidth, wantedHeight));
    IReadOnlyList<Finding> stretched = Check(Model(("body", 1f, 1f)), [new ColorImage("a_color.png", width, height)], stretch: "X, Z", size: (wantedWidth, wantedHeight));

    // Assert
    Assert.Equal(findings, stretched);
    if (isFine) Assert.Empty(findings);
    else
    {
      Finding finding = Assert.Single(findings);
      Assert.False(finding.IsError, "only a warning");
      Assert.Equal($"On \"body\", a_color.png has {width} x {height} pixels, but should have {wantedWidth} x {wantedHeight} (set for this asset).", finding.Message);
    }
  }

  /// <summary>A narrow image of a shared material that lies on the model in meters is fine, however much its sides differ.</summary>
  [Fact]
  public void Check_NarrowSharedImage_IsFineInMeters()
  {
    // Arrange: The image covers 1 m along each side, so 1 square meter shows it once.
    AssetBrief brief = Brief() with { TextureSize = Size(1024, 128), TextureResolution = null };
    brief = brief with { Slots = [.. brief.Slots.Select(slot => slot with { Shared = "metal/fine" })] };
    MappedSlots mapped = Mapped([new ColorImage("fine.png", 1024, 128)]);

    // Act, Assert: Twice as large, it isn't in meters.
    Assert.Empty(TextureChecks.Check("chair.glb", Model(("body", 1f, 1f)), brief, mapped));
    Assert.Contains("should be 362.", Assert.Single(TextureChecks.Check("chair.glb", Model(("body", 2f, 2f)), brief, mapped)).Message, StringComparison.Ordinal);
  }

  /// <summary>Size and resolution of each image are told, without the resolution when it can't be measured.</summary>
  [Fact]
  public void Describe_ListsImages()
  {
    // Arrange
    ColorImage[] images = [new("plain.png", 128, 128), new("worn.png", 512, 128)];

    // Act, Assert
    Assert.Equal(["  body: plain.png, 128 x 128, 128 pixels per meter", "  body: worn.png, 512 x 128, 256 pixels per meter"],
      TextureChecks.Describe(Model(("body", 1f, 1f)), Brief(), Mapped(images)));
    Assert.Equal(["  body: plain.png, 128 x 128"], TextureChecks.Describe(Model(("body", 1f, 1f)), Brief("X, Z"), Mapped(images[..1])));
    Assert.Equal(["  body: plain.png, 128 x 128"], TextureChecks.Describe(Model(("legs", 1f, 1f)), Brief(), Mapped(images[..1])));
    Assert.Empty(TextureChecks.Describe(Model(("body", 1f, 1f)), Brief(), Mapped([])));
  }

  /// <summary>Up to 1.5 times too fine or too coarse is fine.</summary>
  /// <param name="pixels">Width and height of the image, which is on 1 square meter.</param>
  /// <param name="isFine">Whether nothing is said.</param>
  [Theory]
  [InlineData(128, true)]
  [InlineData(192, true)]
  [InlineData(193, false)]
  [InlineData(86, true)]
  [InlineData(85, false)]
  public void Check_WarnsBeyondTolerance(int pixels, bool isFine)
  {
    // Act
    IReadOnlyList<Finding> findings = Check(Model(("body", 1f, 1f)), [new ColorImage("wood_color.png", pixels, pixels)]);

    // Assert
    if (isFine) Assert.Empty(findings);
    else
    {
      Finding finding = Assert.Single(findings);
      Assert.False(finding.IsError, "only a warning");
      Assert.Equal($"On \"body\", wood_color.png has {pixels} pixels per meter, but 128 are wanted (default of the catalog).", finding.Message);
    }
  }

  /// <summary>Width and height of an image that isn't square both count.</summary>
  [Fact]
  public void Measure_ImageNotSquare_UsesBothSides()
  {
    // Act, Assert: 256 x 64 pixels on 2 x 0.5 m are 128 each way.
    Assert.Equal(128.0, TextureChecks.Measure(Model(("body", 2f, 0.5f)), "body", new ColorImage("a.png", 256, 64))!.Value, 3);
    Assert.Equal(64.0, TextureChecks.Measure(Model(("body", 2f, 0.5f)), "body", new ColorImage("a.png", 128, 32))!.Value, 3);
  }

  /// <summary>All pixels are compared with the whole area, so large surfaces count more than small ones, and those of other slots not at all.</summary>
  [Fact]
  public void Measure_SeveralSurfaces_ComparesTotals()
  {
    // Arrange: The 100 x 100 pixels are on 1 square meter, and once more on a quarter of one.
    GlbModel model = Model(("body", 1f, 1f), ("body", 0.5f, 0.5f), ("legs", 0.1f, 0.1f));

    // Act, Assert
    Assert.Equal(Math.Sqrt(2 * 100.0 * 100.0 / 1.25), TextureChecks.Measure(model, "body", new ColorImage("a.png", 100, 100))!.Value, 3);
  }

  /// <summary>Each of several images is checked.</summary>
  [Fact]
  public void Check_SeveralImages_AreAllChecked()
  {
    // Act
    IReadOnlyList<Finding> findings = Check(Model(("body", 1f, 1f)), [new("plain.png", 128, 128), new("worn.png", 512, 512), new("old.png", 32, 32)]);

    // Assert
    Assert.Equal(2, findings.Count);
    Assert.Contains("worn.png", findings[0].Message);
    Assert.Contains("old.png", findings[1].Message);
    Assert.Equal(2, Check(Model(("body", 1f, 1f)), [new("plain.png", 512, 512), new("worn.png", 256, 256), new("old.png", 32, 32)], size: (512, 512)).Count);
  }

  /// <summary>Nothing is said without a wanted resolution, for stretched models, without images, and without surfaces or texture coordinates.</summary>
  [Fact]
  public void Check_WhatCannotBeCompared_IsLeftOut()
  {
    // Arrange
    GlbModel model = Model(("body", 1f, 1f));
    ColorImage[] images = [new("wood_color.png", 1024, 1024)];
    var bare = new TestGlb();
    bare.AddBox(Vector3.Zero, Vector3.One, "body", hasTexCoords: false);

    // Act, Assert
    Assert.Single(Check(model, images));
    Assert.Empty(Check(model, images, wanted: null));
    Assert.Empty(Check(model, images, stretch: "X, Z"));
    Assert.Empty(Check(model, []));
    Assert.Empty(Check(Model(("legs", 1f, 1f)), images));
    Assert.Empty(Check(GlbReader.Parse(bare.ToBytes()), images));
  }

  /// <summary>The size of a PNG is read; anything else is no image.</summary>
  [Fact]
  public void ColorImage_ReadsOnlyPng()
  {
    // Arrange
    DirectoryInfo folder = Directory.CreateTempSubdirectory("lil-assetgen-test-");
    try
    {
      string file = Path.Combine(folder.FullName, "a_color.png");

      // Act, Assert: No file, too short, a PNG, and another beginning.
      Assert.Null(ColorImage.Read(file));
      File.WriteAllBytes(file, [0]);
      Assert.Null(ColorImage.Read(file));
      byte[] png = TestRepo.Png(300, 20);
      File.WriteAllBytes(file, png);
      Assert.Equal(new ColorImage("a_color.png", 300, 20), ColorImage.Read(file));
      png[0] = 0;
      File.WriteAllBytes(file, png);
      Assert.Null(ColorImage.Read(file));
    }
    finally
    {
      folder.Delete(recursive: true);
    }
  }
}
